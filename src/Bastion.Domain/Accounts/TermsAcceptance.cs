using System;

namespace Bastion.Domain.Accounts;

public sealed record TermsAcceptance
{
    public TermsAcceptance(string version, string language)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(language);

        Version = version;
        Language = language;
    }

    public string Version { get; }

    public string Language { get; }
}
