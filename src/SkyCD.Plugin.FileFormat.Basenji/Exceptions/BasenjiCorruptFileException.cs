using System;

namespace SkyCD.Plugin.FileFormat.Basenji.Exceptions;

/// <summary>Base class for errors reading a Basenji catalog.</summary>
public abstract class BasenjiCorruptFileException : InvalidOperationException
{
    protected BasenjiCorruptFileException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
