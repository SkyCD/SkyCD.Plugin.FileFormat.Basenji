using SkyCD.SDK.Plugins;
using SkyCD.SDK.FileSystem.Temporary;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Basenji.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var assembly = System.Reflection.Assembly.Load("SkyCD.Plugin.FileFormat.Basenji");

        Assert.Contains(assembly.GetExportedTypes(), type =>
            !type.IsAbstract && type.IsAssignableTo(typeof(IPluginCapability)) &&
            type.GetConstructor([typeof(ITemporaryFileService)]) is not null);
    }
}
