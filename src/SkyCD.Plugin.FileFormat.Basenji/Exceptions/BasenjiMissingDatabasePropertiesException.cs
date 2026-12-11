namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiMissingDatabasePropertiesException()
    : BasenjiCorruptFileException("The Basenji DatabaseProperties table is empty.");
