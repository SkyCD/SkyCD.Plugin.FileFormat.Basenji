namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiTruncatedFileException()
    : BasenjiCorruptFileException("The Basenji catalog is empty or truncated.");
