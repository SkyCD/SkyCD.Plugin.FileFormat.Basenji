using SkyCD.SDK.Services;
using System;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.Basenji;

public sealed class BasenjiTranslations : IPluginCapability
{
    public BasenjiTranslations(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(BasenjiTranslations).Assembly,
            "SkyCD.Plugin.FileFormat.Basenji.Translations."));
    }
}
