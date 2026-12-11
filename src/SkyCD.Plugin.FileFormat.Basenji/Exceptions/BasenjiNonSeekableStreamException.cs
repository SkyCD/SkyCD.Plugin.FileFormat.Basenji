namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

public sealed class BasenjiNonSeekableStreamException()
    : BasenjiCorruptFileException("The Basenji catalog stream must support seeking.");
