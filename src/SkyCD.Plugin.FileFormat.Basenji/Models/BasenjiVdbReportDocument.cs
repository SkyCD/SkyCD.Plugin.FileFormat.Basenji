using System.Collections;
using SkyCD.SDK.Models;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.Basenji.Models;

/// <summary>
/// Structured document representing a Basenji .vdb catalog import, containing
/// both reconstructed catalog nodes and the execution summary.
/// </summary>
public sealed class BasenjiVdbReportDocument : IReadOnlyList<CatalogItem>
{
    private readonly IReadOnlyList<CatalogItem> rows;

    public BasenjiVdbReportDocument(
        IReadOnlyList<CatalogItem> rows,
        BasenjiVdbImportSummary summary)
    {
        this.rows = rows;
        Summary = summary;
    }

    /// <summary>
    /// Gets the import execution summary.
    /// </summary>
    public BasenjiVdbImportSummary Summary { get; }

    /// <summary>
    /// Gets the reconstructed catalog records.
    /// </summary>
    public IReadOnlyList<CatalogItem> Rows => rows;

    public int Count => rows.Count;

    public CatalogItem this[int index] => rows[index];

    public IEnumerator<CatalogItem> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
