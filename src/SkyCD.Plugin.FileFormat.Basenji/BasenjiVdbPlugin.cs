using SkyCD.SDK.Services;
using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using SkyCD.Plugin.FileFormat.Basenji.Parsing;

namespace SkyCD.Plugin.FileFormat.Basenji;

/// <summary>
/// File format capability plugin for importing Basenji .vdb (Volume Database) catalogs.
/// </summary>
public sealed class BasenjiVdbPlugin(IPluginTemporaryFileService temporaryFiles) : IFileReader, IContentAwareFileFormatCapability
{
    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "basenji-vdb",
            DisplayName: "Basenji Catalog (*.vdb)",
            Extensions: [".vdb"],
            MimeTypes: ["application/x-basenji", "application/vnd.sqlite3", "application/x-sqlite3"],
            CanRead: true,
            CanWrite: false);

    /// <summary>
    /// Inspects the stream content to verify if it represents a Basenji .vdb catalog.
    /// Preserves the stream position.
    /// </summary>
    public bool CanHandleContent(Stream stream, string? fileName = null)
    {
        if (!stream.CanRead)
        {
            return false;
        }

        var initialPosition = stream.CanSeek ? stream.Position : -1;
        try
        {
            var header = new byte[16];
            var bytesRead = stream.Read(header, 0, 16);
            if (bytesRead < 16)
            {
                return false;
            }

            for (var i = 0; i < SqliteHeader.Length; i++)
            {
                if (header[i] != SqliteHeader[i])
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(fileName) && fileName.EndsWith(".vdb", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Inspect the first 64KB for Basenji schema table names
            var peekBuffer = new byte[65536];
            var totalPeeked = stream.Read(peekBuffer, 0, peekBuffer.Length);
            var contentString = Encoding.ASCII.GetString(peekBuffer, 0, totalPeeked);

            return contentString.Contains("DatabaseProperties", StringComparison.OrdinalIgnoreCase) &&
                   contentString.Contains("Volumes", StringComparison.OrdinalIgnoreCase) &&
                   contentString.Contains("Items", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
        finally
        {
            if (initialPosition >= 0 && stream.CanSeek)
            {
                stream.Position = initialPosition;
            }
        }
    }

    public FileReadResult ReadAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        var metadata = new Dictionary<string, object?>(StringComparer.Ordinal);
        return new FileReadResult(ReadRecordsAsync(sourcePath, metadata, cancellationToken), metadata);
    }

    private async IAsyncEnumerable<CatalogRecord> ReadRecordsAsync(string path,
        Dictionary<string, object?> metadata, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var source = File.OpenRead(path);
        var document = await Task.Run(() => BasenjiVdbParser.Parse(temporaryFiles, source,
            cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);
        foreach (var row in document.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new CatalogRecord((string)row["nodeId"]!, (string)row["name"]!,
                Enum.Parse<CatalogRecordKind>((string)row["kind"]!, ignoreCase: true))
            {
                ParentId = row["parentId"] as string,
                Size = long.Parse((string)row["sizeBytes"]!, CultureInfo.InvariantCulture),
                Properties = (Dictionary<string, object?>)row["properties"]!
            };
        }

        metadata["importSummary"] = document.Summary;
    }
}
