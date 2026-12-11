using System;

namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiSqliteReadException(Exception innerException)
    : BasenjiCorruptFileException("SQLite could not read the Basenji catalog.", innerException);
