using SkyCD.SDK.Localization;
using System;
using SkyCD.SDK.Plugins;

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
