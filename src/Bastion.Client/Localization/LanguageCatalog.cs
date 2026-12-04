using System;
using System.Collections.Generic;
using System.Globalization;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;

namespace Bastion.Client.Localization;

public static class LanguageCatalog
{
    private static readonly SupportedLanguage _spanish = new(
        "es-MX",
        AccountPolicy.SpanishLanguageCode,
        Strings.LanguageNameSpanish);

    public static SupportedLanguage English { get; } = new(
        "en-US",
        AccountPolicy.EnglishLanguageCode,
        Strings.LanguageNameEnglish);

    public static SupportedLanguage Default { get; } = English;

    public static IReadOnlyList<SupportedLanguage> Languages { get; } = new[] { _spanish, English };

    public static Lookup<SupportedLanguage> FindByCultureName(string cultureName)
    {
        ArgumentNullException.ThrowIfNull(cultureName);

        foreach (SupportedLanguage language in Languages)
        {
            if (string.Equals(language.CultureName, cultureName, StringComparison.OrdinalIgnoreCase))
            {
                return Lookup.Found(language);
            }
        }

        return Lookup.Missing<SupportedLanguage>($"CultureName={cultureName}");
    }

    public static Lookup<SupportedLanguage> FindClosest(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        Lookup<SupportedLanguage> exactMatch = FindByCultureName(culture.Name);
        if (exactMatch.IsFound)
        {
            return exactMatch;
        }

        foreach (SupportedLanguage language in Languages)
        {
            string languageCode = new CultureInfo(language.CultureName).TwoLetterISOLanguageName;
            if (languageCode == culture.TwoLetterISOLanguageName)
            {
                return Lookup.Found(language);
            }
        }

        return Lookup.Missing<SupportedLanguage>($"CultureName={culture.Name}");
    }

    public static Lookup<SupportedLanguage> FindPreferred(string preferredLanguage)
    {
        ArgumentNullException.ThrowIfNull(preferredLanguage);
        if (string.IsNullOrWhiteSpace(preferredLanguage))
        {
            return Lookup.Missing<SupportedLanguage>("PreferredLanguage=blank");
        }

        var preferredCulture = new CultureInfo(preferredLanguage);
        return FindClosest(preferredCulture);
    }
}
