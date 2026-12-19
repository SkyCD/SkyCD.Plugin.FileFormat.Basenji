using SkyCD.Testing;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Models;
using System.Threading.Tasks;
using SkyCD.SDK.Properties;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkyCD.Plugin.FileFormat.Basenji.Exceptions;
using Xunit;
using SkyCD.Plugin.FileFormat.Basenji.Parsing;

namespace SkyCD.Plugin.FileFormat.Basenji.Tests;

public sealed class BasenjiVdbParserTests
{
    [Fact]
    public async Task ReadRecordsPublishesCanonicalFileMetadata()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(path, BasenjiTestHelper.CreateSampleVdbBytes());
            var plugin = new BasenjiVdbPlugin(TestTemporaryFiles.Instance);
            using var result = new InMemoryCatalogRepository();
            await plugin.ReadAsync(path, result);
            var records = await result.Items.GetAll().ToListAsync();

            var pdf = Assert.Single(records, record => record.Name == "report.pdf");
            Assert.Equal("application/pdf", pdf.Properties[KnownPropertyKeys.MimeType]);
            Assert.Contains(KnownPropertyKeys.LastWriteTime, pdf.Properties.Keys);
            Assert.Contains("importSummary", result.Properties.Keys);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Parse_WithSampleVdb_ReconstructsNodesAndSummary()
    {
        var bytes = BasenjiTestHelper.CreateSampleVdbBytes();
        using var stream = new MemoryStream(bytes);

        var doc = BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream);

        Assert.NotNull(doc);
        Assert.Equal("My Basenji Collection", doc.Summary.DatabaseName);
        Assert.Equal("Main media backup collection", doc.Summary.DatabaseDescription);
        Assert.Equal(4, doc.Summary.DatabaseVersion);
        Assert.Equal(2, doc.Summary.MediaCount);
        Assert.Equal(1, doc.Summary.DirectoryCount);
        Assert.Equal(4, doc.Summary.FileCount);

        // Find media 1
        var media1 = doc.Rows.FirstOrDefault(r => r.Id == "media:1");
        Assert.NotNull(media1);
        Assert.Equal("Backup CD 1", media1.Name);
        Assert.Equal(CatalogItemKind.Media, media1.Kind);
        var media1Props = media1.Properties;
        Assert.NotNull(media1Props);
        Assert.Equal("Alice", media1Props["LoanedTo"]);
        Assert.Equal("Software", media1Props["Category"]);
        Assert.Equal("Software tools and music", media1Props[KnownPropertyKeys.Description]);
        Assert.Equal("Root note", media1Props[KnownPropertyKeys.Comment]);
        Assert.Equal("tools, backup", media1Props[KnownPropertyKeys.Tags]);
        Assert.Equal("2024-05-10 12:00:00", media1Props["date_added"]);
        Assert.DoesNotContain(KnownPropertyKeys.CreationTime, media1Props.Keys);
        Assert.DoesNotContain(KnownPropertyKeys.LastWriteTime, media1Props.Keys);

        // Find docs folder
        var docs = doc.Rows.FirstOrDefault(r => r.Id == "item:1_2");
        Assert.NotNull(docs);
        Assert.Equal("Docs", docs.Name);
        Assert.Equal(CatalogItemKind.Folder, docs.Kind);
        Assert.Equal("media:1", docs.ParentId);

        // Find report.pdf file
        var pdf = doc.Rows.FirstOrDefault(r => r.Id == "item:1_3");
        Assert.NotNull(pdf);
        Assert.Equal("report.pdf", pdf.Name);
        Assert.Equal(CatalogItemKind.File, pdf.Kind);
        Assert.Equal("item:1_2", pdf.ParentId);
        var pdfProps = pdf.Properties;
        Assert.NotNull(pdfProps);
        Assert.Equal("application/pdf", pdfProps[KnownPropertyKeys.MimeType]);
        Assert.Equal("hash-md5-1234", pdfProps["Hash"]);
        Assert.Equal("Docs/report.pdf", pdf.Path);
        Assert.Equal("Annual report", pdfProps[KnownPropertyKeys.Comment]);
        Assert.Equal("pdf, report", pdfProps[KnownPropertyKeys.Tags]);
        Assert.DoesNotContain("Location", pdfProps.Keys);
        Assert.DoesNotContain(KnownPropertyKeys.CreationTime, pdfProps.Keys);

        // Find song.mp3 with metadata
        var song = doc.Rows.FirstOrDefault(r => r.Id == "item:1_4");
        Assert.NotNull(song);
        Assert.Equal("song.mp3", song.Name);
        var songProps = song.Properties;
        Assert.NotNull(songProps);
        Assert.Equal("The Band", songProps["Artist"]);
        Assert.Equal("Best Hits", songProps["Album"]);
        Assert.Equal("Song One", songProps["Title"]);
        Assert.Equal("2024", songProps["Year"]);

        // Find audio CD volume 2
        var media2 = doc.Rows.FirstOrDefault(r => r.Id == "media:2");
        Assert.NotNull(media2);
        Assert.Equal("Greatest Hits CD", media2.Name);
        var media2Props = media2.Properties;
        Assert.NotNull(media2Props);
        Assert.Equal("AudioCd", media2Props["media_type"]);
        Assert.Equal("425", media2Props[KnownPropertyKeys.Duration]);
        Assert.DoesNotContain("Tracks", media2Props.Keys);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_WithAudioCd_StoresTrackDurationsWithoutAddingToByteSizes(bool legacyAudioItemTypes)
    {
        using var stream = new MemoryStream(BasenjiTestHelper.CreateSampleVdbBytes(legacyAudioItemTypes));

        var doc = BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream);

        Assert.Equal(10485760L, doc.Summary.TotalSizeBytes);
        var tracks = doc.Rows.Where(row => Equals(row.ParentId, "media:2"));
        Assert.Collection(tracks, track => AssertAudioTrack(track, "Track 01", "180"),
            track => AssertAudioTrack(track, "Track 02", "245"));
    }

    private static void AssertAudioTrack(CatalogItem track, string name, string duration)
    {
        Assert.Equal(name, track.Name);
        Assert.Equal(CatalogItemKind.File, track.Kind);
        Assert.Equal(0L, track.Size);
        var properties = track.Properties;
        Assert.Equal(duration, properties[KnownPropertyKeys.Duration]);
    }

    [Fact]
    public void Parse_WithUnicodeVdb_PreservesUnicodeCharacters()
    {
        var bytes = BasenjiTestHelper.CreateUnicodeVdbBytes();
        using var stream = new MemoryStream(bytes);

        var doc = BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream);

        Assert.Equal("メディア コレクション (Media Collection)", doc.Summary.DatabaseName);
        Assert.Equal("Описание архива", doc.Summary.DatabaseDescription);

        var media1 = doc.Rows.FirstOrDefault(r => r.Id == "media:1");
        Assert.NotNull(media1);
        Assert.Equal("メディア １ (Media 1)", media1.Name);
        var media1Props = media1.Properties;
        Assert.NotNull(media1Props);
        Assert.Equal("太郎 (Taro)", media1Props["LoanedTo"]);

        var folder = doc.Rows.FirstOrDefault(r => r.Name == "ドキュメント (Documents)");
        Assert.NotNull(folder);

        var file1 = doc.Rows.FirstOrDefault(r => r.Name == "отчёт_финал.txt");
        Assert.NotNull(file1);

        var file2 = doc.Rows.FirstOrDefault(r => r.Name == "café_été.jpg");
        Assert.NotNull(file2);
    }

    [Fact]
    public void Parse_WithEmptyCatalog_ThrowsBasenjiEmptyCatalogException()
    {
        var bytes = BasenjiTestHelper.CreateEmptyCatalogVdbBytes();
        using var stream = new MemoryStream(bytes);

        Assert.Throws<BasenjiEmptyCatalogException>(() => BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream));
    }

    [Fact]
    public void Parse_WithUnsupportedVersion_ThrowsBasenjiUnsupportedVersionException()
    {
        var bytes = BasenjiTestHelper.CreateUnsupportedVersionVdbBytes(5);
        using var stream = new MemoryStream(bytes);

        Assert.Throws<BasenjiUnsupportedVersionException>(() => BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream));
    }

    [Fact]
    public void Parse_WithMissingTables_ThrowsBasenjiMissingTablesException()
    {
        var bytes = BasenjiTestHelper.CreateMissingTablesVdbBytes();
        using var stream = new MemoryStream(bytes);

        Assert.Throws<BasenjiMissingTablesException>(() => BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream));
    }

    [Fact]
    public void Parse_WithShortHeader_ThrowsBasenjiTruncatedFileException()
    {
        using var stream = new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8]);

        Assert.Throws<BasenjiTruncatedFileException>(() => BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream));
    }

    [Fact]
    public void Parse_WithInvalidSqliteHeader_ThrowsBasenjiInvalidSqliteHeaderException()
    {
        using var stream = new MemoryStream(new byte[16]);

        Assert.Throws<BasenjiInvalidSqliteHeaderException>(() => BasenjiVdbParser.Parse(TestTemporaryFiles.Instance, stream));
    }
}
