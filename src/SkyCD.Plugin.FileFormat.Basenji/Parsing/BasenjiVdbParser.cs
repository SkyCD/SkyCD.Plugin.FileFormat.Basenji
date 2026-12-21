
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Data.Sqlite;
using SkyCD.Plugin.FileFormat.Basenji.Exceptions;
using SkyCD.Plugin.FileFormat.Basenji.Models;

using FsDirectory = SkyCD.IO.FileSystem.Directory;
using FsFile = SkyCD.IO.FileSystem.File;

namespace SkyCD.Plugin.FileFormat.Basenji.Parsing;

/// <summary>
/// Parser for Basenji .vdb (Volume Database) SQLite catalogs.
/// </summary>
public static class BasenjiVdbParser
{
    public const int MaxSupportedVersion = 4;
    private const int AudioCdVolumeType = 1;
    private const int AudioCdRootItemType = 2;
    private const int AudioTrackItemType = 3;
    private const int LegacyAudioTrackItemType = 4;
    private const int LegacySymlinkItemType = 3;
    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public static BasenjiVdbReportDocument Parse(
        Stream stream,
        IProgress<int>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        progress?.Report(5);
        cancellationToken.ThrowIfCancellationRequested();

        ValidateSqliteHeader(stream);

        using var databaseWorkspace = FsDirectory.CreateTempDirectory("skycd-basenji-");
        using var database = FsFile.CopyToTempFileAsync(stream, databaseWorkspace.GetFilePath("catalog.vdb"), cancellationToken).GetAwaiter().GetResult();
        database.Stream.Dispose();

        try
        {
            progress?.Report(20);
            cancellationToken.ThrowIfCancellationRequested();

            var connectionStringBuilder = new SqliteConnectionStringBuilder
            {
                DataSource = database.Path,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false
            };

            using var connection = new SqliteConnection(connectionStringBuilder.ConnectionString);
            connection.Open();

            progress?.Report(30);
            cancellationToken.ThrowIfCancellationRequested();

            ValidateSchema(connection);

            var (dbName, dbDesc, dbCreated, dbVersion, dbGuid) = ReadDatabaseProperties(connection);

            if (dbVersion > MaxSupportedVersion)
            {
                throw new BasenjiUnsupportedVersionException(dbVersion.ToString(CultureInfo.InvariantCulture));
            }

            progress?.Report(40);
            cancellationToken.ThrowIfCancellationRequested();

            var volumes = ReadVolumes(connection);
            if (volumes.Count == 0)
            {
                throw new BasenjiEmptyCatalogException();
            }

            progress?.Report(60);
            cancellationToken.ThrowIfCancellationRequested();

            var items = ReadItems(connection);

            progress?.Report(80);
            cancellationToken.ThrowIfCancellationRequested();

            var (rows, summary) = BuildDocument(dbName, dbDesc, dbVersion, dbGuid, volumes, items);

            progress?.Report(100);
            return new BasenjiVdbReportDocument(rows, summary);
        }
        catch (SqliteException ex)
        {
            throw new BasenjiSqliteReadException(ex);
        }
    }

    private static void ValidateSqliteHeader(Stream stream)
    {
        if (!stream.CanSeek)
        {
            throw new BasenjiNonSeekableStreamException();
        }

        var initialPosition = stream.Position;
        Span<byte> header = stackalloc byte[16];
        if (stream.ReadAtLeast(header, header.Length, false) < header.Length)
        {
            throw new BasenjiTruncatedFileException();
        }

        if (!header.SequenceEqual(SqliteHeader))
        {
            throw new BasenjiInvalidSqliteHeaderException();
        }

        stream.Position = initialPosition;
    }

    private static void ValidateSchema(SqliteConnection connection)
    {
        var requiredTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DatabaseProperties",
            "Volumes",
            "Items"
        };

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type='table';";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var tableName = reader.GetString(0);
            requiredTables.Remove(tableName);
        }

        if (requiredTables.Count > 0)
        {
            throw new BasenjiMissingTablesException(string.Join(", ", requiredTables));
        }
    }

    private static (string Name, string Description, string Created, int Version, string Guid) ReadDatabaseProperties(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Name, Description, Created, Version, GUID FROM DatabaseProperties LIMIT 1;";

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            throw new BasenjiMissingDatabasePropertiesException();
        }

        var name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
        var description = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
        var created = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
        var version = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);
        var guid = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);

        return (name, description, created, version, guid);
    }

    private sealed record VolumeRecord(
        long VolumeId,
        string Title,
        string Added,
        int VolumeType,
        bool IsHashed,
        string ArchiveNr,
        string DriveType,
        string LoanedTo,
        string LoanedDate,
        string ReturnDate,
        string Category,
        string Description,
        string Keywords,
        long Files,
        long Dirs,
        long Size);

    private static List<VolumeRecord> ReadVolumes(SqliteConnection connection)
    {
        var list = new List<VolumeRecord>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT VolumeID, Title, Added, VolumeType, IsHashed, ArchiveNr, DriveType, Loaned_To, Loaned_Date, Return_Date, Category, Description, Keywords, Files, Dirs, Size FROM Volumes ORDER BY VolumeID;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new VolumeRecord(
                reader.GetInt64(0),
                reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                !reader.IsDBNull(4) && reader.GetInt32(4) != 0,
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
                reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
                reader.IsDBNull(10) ? string.Empty : reader.GetString(10),
                reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                reader.IsDBNull(12) ? string.Empty : reader.GetString(12),
                reader.IsDBNull(13) ? 0 : reader.GetInt64(13),
                reader.IsDBNull(14) ? 0 : reader.GetInt64(14),
                reader.IsDBNull(15) ? 0 : reader.GetInt64(15)
            ));
        }

        return list;
    }

    private sealed record ItemRecord(
        long VolumeId,
        long ItemId,
        long ParentId,
        int ItemType,
        string Name,
        string MimeType,
        string MetaData,
        string Note,
        string Keywords,
        string Hash,
        bool IsContainer,
        string Location,
        string LastWriteTime,
        long SymLinkTargetId,
        long Size);

    private static List<ItemRecord> ReadItems(SqliteConnection connection)
    {
        var list = new List<ItemRecord>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT VolumeID, ItemID, ParentID, ItemType, Name, MimeType, MetaData, Note, Keywords, Hash, IsContainer, Location, LastWriteTime, SymLinkTargetID, Size FROM Items ORDER BY VolumeID, ItemID;";

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ItemRecord(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.IsDBNull(2) ? -1 : reader.GetInt64(2),
                reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                reader.IsDBNull(8) ? string.Empty : reader.GetString(8),
                reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
                !reader.IsDBNull(10) && reader.GetInt32(10) != 0,
                reader.IsDBNull(11) ? string.Empty : reader.GetString(11),
                reader.IsDBNull(12) ? string.Empty : reader.GetString(12),
                reader.IsDBNull(13) ? -1 : reader.GetInt64(13),
                reader.IsDBNull(14) ? 0 : reader.GetInt64(14)
            ));
        }

        return list;
    }

    private static (IReadOnlyList<CatalogItem> Rows, BasenjiVdbImportSummary Summary) BuildDocument(
        string dbName,
        string dbDesc,
        int dbVersion,
        string dbGuid,
        List<VolumeRecord> volumes,
        List<ItemRecord> items)
    {
        var rows = new List<CatalogItem>();
        var itemsByVolume = new Dictionary<long, List<ItemRecord>>();
        foreach (var item in items)
        {
            if (!itemsByVolume.TryGetValue(item.VolumeId, out var volumeItems))
            {
                volumeItems = [];
                itemsByVolume[item.VolumeId] = volumeItems;
            }
            volumeItems.Add(item);
        }

        var dirCount = 0;
        var fileCount = 0;
        var totalSizeBytes = 0L;

        foreach (var vol in volumes)
        {
            var isAudioCd = vol.VolumeType == AudioCdVolumeType;
            var volumeNodeId = $"media:{vol.VolumeId}";
            var volumeProps = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection(StringComparer.OrdinalIgnoreCase)
            {
                ["VolumeId"] = vol.VolumeId.ToString(CultureInfo.InvariantCulture),
                ["media_type"] = isAudioCd ? "AudioCd" : "FileSystem",
                [KnownPropertyKeys.DriveType] = MapDriveType(vol.DriveType),
                ["IsHashed"] = vol.IsHashed ? "true" : "false",
                ["FilesCount"] = vol.Files.ToString(CultureInfo.InvariantCulture),
                ["DirsCount"] = vol.Dirs.ToString(CultureInfo.InvariantCulture)
            };

            if (!string.IsNullOrWhiteSpace(vol.ArchiveNr))
            {
                volumeProps["ArchiveNr"] = vol.ArchiveNr;
            }

            if (!string.IsNullOrWhiteSpace(vol.Category))
            {
                volumeProps["Category"] = vol.Category;
            }

            if (!string.IsNullOrWhiteSpace(vol.Description))
            {
                volumeProps[KnownPropertyKeys.Description] = vol.Description;
            }

            if (!string.IsNullOrWhiteSpace(vol.Keywords))
            {
                volumeProps[KnownPropertyKeys.Tags] = vol.Keywords;
            }

            if (!string.IsNullOrWhiteSpace(vol.LoanedTo))
            {
                volumeProps["LoanedTo"] = vol.LoanedTo;
                volumeProps["Borrow"] = vol.LoanedTo;
                volumeProps["Loan"] = vol.LoanedTo;
            }

            if (!string.IsNullOrWhiteSpace(vol.LoanedDate))
            {
                volumeProps["LoanedDate"] = vol.LoanedDate;
            }

            if (!string.IsNullOrWhiteSpace(vol.ReturnDate))
            {
                volumeProps["ReturnDate"] = vol.ReturnDate;
            }

            if (!string.IsNullOrWhiteSpace(vol.Added))
            {
                volumeProps["date_added"] = vol.Added;
            }

            if (isAudioCd)
            {
                volumeProps[KnownPropertyKeys.Duration] = vol.Size.ToString(CultureInfo.InvariantCulture);
            }

            var volSize = isAudioCd ? 0L : vol.Size;

            var volumeName = string.IsNullOrWhiteSpace(vol.Title) ? $"Volume {vol.VolumeId}" : vol.Title;
            rows.Add(new CatalogItem(volumeNodeId, volumeName, CatalogItemKind.Media)
            {
                Size = volSize,
                Properties = volumeProps
            });

            if (!itemsByVolume.TryGetValue(vol.VolumeId, out var volumeItemList))
            {
                continue;
            }

            long rootItemId = -1;
            foreach (var item in volumeItemList)
            {
                if (item.ParentId == -1)
                {
                    rootItemId = item.ItemId;
                    if (!string.IsNullOrWhiteSpace(item.Note))
                    {
                        volumeProps[KnownPropertyKeys.Comment] = item.Note;
                    }
                    if (!string.IsNullOrWhiteSpace(item.Keywords) && !volumeProps.ContainsKey(KnownPropertyKeys.Tags))
                    {
                        volumeProps[KnownPropertyKeys.Tags] = item.Keywords;
                    }
                    if (!string.IsNullOrWhiteSpace(item.MetaData))
                    {
                        BasenjiMetadataExtractor.ExtractMetadata(item.MetaData, volumeProps);
                    }
                    break;
                }
            }

            foreach (var item in volumeItemList)
            {
                if (item.ItemId == rootItemId && item.ParentId == -1)
                {
                    continue; // Skip root item as it maps to the volume media node
                }

                var isAudioTrack = isAudioCd && item.ItemType is AudioTrackItemType or LegacyAudioTrackItemType;
                var isLegacySymlink = !isAudioCd && item.ItemType == LegacySymlinkItemType;
                var isFolder = item.ItemType == 0 || item.ItemType == AudioCdRootItemType || item.IsContainer;
                if (isFolder)
                {
                    dirCount++;
                }
                else
                {
                    fileCount++;
                    totalSizeBytes += isAudioTrack ? 0L : item.Size;
                }

                var itemNodeId = $"item:{vol.VolumeId}_{item.ItemId}";
                var parentNodeId = (item.ParentId == -1 || item.ParentId == rootItemId)
                    ? volumeNodeId
                    : $"item:{vol.VolumeId}_{item.ParentId}";

                var itemProps = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["ItemId"] = item.ItemId.ToString(CultureInfo.InvariantCulture),
                    ["VolumeId"] = vol.VolumeId.ToString(CultureInfo.InvariantCulture)
                };

                if (!string.IsNullOrWhiteSpace(item.MimeType))
                {
                    itemProps[KnownPropertyKeys.MimeType] = item.MimeType;
                }

                if (!string.IsNullOrWhiteSpace(item.Note))
                {
                    itemProps[KnownPropertyKeys.Comment] = item.Note;
                }

                if (!string.IsNullOrWhiteSpace(item.Keywords))
                {
                    itemProps[KnownPropertyKeys.Tags] = item.Keywords;
                }

                if (!string.IsNullOrWhiteSpace(item.Hash))
                {
                    itemProps["Hash"] = item.Hash;
                    itemProps["Checksum"] = item.Hash;
                }

                if (!string.IsNullOrWhiteSpace(item.LastWriteTime))
                {
                    itemProps[KnownPropertyKeys.LastWriteTime] = item.LastWriteTime;
                }

                if (isLegacySymlink && item.SymLinkTargetId >= 0)
                {
                    itemProps["SymLinkTargetId"] = item.SymLinkTargetId.ToString(CultureInfo.InvariantCulture);
                }

                if (!string.IsNullOrWhiteSpace(item.MetaData))
                {
                    BasenjiMetadataExtractor.ExtractMetadata(item.MetaData, itemProps);
                }

                if (isAudioTrack)
                {
                    itemProps[KnownPropertyKeys.Duration] = item.Size.ToString(CultureInfo.InvariantCulture);
                }

                var itemSize = isAudioTrack || isLegacySymlink ? 0L : item.Size;

                var itemName = string.IsNullOrWhiteSpace(item.Name) ? $"Item {item.ItemId}" : item.Name;
                // Basenji stores the containing directory relative to the scanned volume.
                var directory = item.Location.Trim('/');
                var path = directory.Length == 0 ? itemName : $"{directory}/{itemName}";
                rows.Add(new CatalogItem(itemNodeId, itemName,
                    isFolder ? CatalogItemKind.Folder : CatalogItemKind.File)
                {
                    ParentId = parentNodeId,
                    Path = isAudioTrack ? null : path,
                    Size = itemSize,
                    Properties = new SkyCD.SDK.Database.Catalog.Properties.PropertiesCollection(itemProps)
                });
            }
        }

        var summary = new BasenjiVdbImportSummary
        {
            DatabaseName = dbName,
            DatabaseDescription = dbDesc,
            DatabaseVersion = dbVersion,
            DatabaseGuid = dbGuid,
            MediaCount = volumes.Count,
            DirectoryCount = dirCount,
            FileCount = fileCount,
            TotalSizeBytes = totalSizeBytes
        };

        return (rows, summary);
    }

    private static string MapDriveType(string rawType) =>
        rawType.ToLowerInvariant() switch
        {
            "cd" or "cdrom" or "dvd" or "optical" => "CDRom",
            "fixed" or "harddisc" or "harddisk" or "hdd" => "Fixed",
            "network" or "networkplace" or "net" => "Network",
            "floppy" or "flashdrive" or "usb" or "flash" or "removable" or "other" => "Removable",
            _ => "Unknown"
        };
}
