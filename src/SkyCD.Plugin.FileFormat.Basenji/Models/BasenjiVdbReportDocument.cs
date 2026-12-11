using System.Collections;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Catalog;

namespace SkyCD.Plugin.FileFormat.Basenji.Models;

/// <summary>
/// Structured document representing a Basenji .vdb catalog import, containing
/// both reconstructed catalog nodes and the execution summary.
/// </summary>
public sealed class BasenjiVdbReportDocument : IReadOnlyList<CatalogRecord>
{
    private readonly IReadOnlyList<CatalogRecord> rows;

    public BasenjiVdbReportDocument(
        IReadOnlyList<CatalogRecord> rows,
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
    public IReadOnlyList<CatalogRecord> Rows => rows;

    public int Count => rows.Count;

    public CatalogRecord this[int index] => rows[index];

    public IEnumerator<CatalogRecord> GetEnumerator() => rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => rows.GetEnumerator();
}
