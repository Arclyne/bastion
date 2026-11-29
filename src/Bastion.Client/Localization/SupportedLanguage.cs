using System;

namespace Bastion.Client.Localization;

public sealed record SupportedLanguage
{
    public SupportedLanguage(string cultureName, string accountLanguageCode, string displayName)
    {
        ArgumentNullException.ThrowIfNull(cultureName);
        ArgumentNullException.ThrowIfNull(accountLanguageCode);
        ArgumentNullException.ThrowIfNull(displayName);

        CultureName = cultureName;
        AccountLanguageCode = accountLanguageCode;
        DisplayName = displayName;
    }

    public string CultureName { get; }

    public string AccountLanguageCode { get; }

    public string DisplayName { get; }

    public override string ToString()
    {
        return DisplayName;
    }
}
