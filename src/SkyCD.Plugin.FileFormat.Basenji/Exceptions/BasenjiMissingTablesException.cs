namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiMissingTablesException(string tableNames)
    : BasenjiCorruptFileException($"The Basenji catalog is missing required tables: {tableNames}.");
