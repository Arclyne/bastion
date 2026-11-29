using System;
using System.Globalization;
using Bastion.Domain.Common;

namespace Bastion.Client.Localization;

public static class PreferredLanguageFinder
{
    public static Lookup<SupportedLanguage> Find(string preferredLanguage)
    {
        ArgumentNullException.ThrowIfNull(preferredLanguage);
        if (string.IsNullOrWhiteSpace(preferredLanguage))
        {
            return Lookup.Missing<SupportedLanguage>("PreferredLanguage=blank");
        }

        var preferredCulture = new CultureInfo(preferredLanguage);
        return LanguageCatalog.FindClosest(preferredCulture);
    }
}
