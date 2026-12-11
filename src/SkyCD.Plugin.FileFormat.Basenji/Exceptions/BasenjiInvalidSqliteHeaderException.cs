namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiInvalidSqliteHeaderException()
    : BasenjiCorruptFileException("The Basenji catalog has an invalid SQLite header.");
