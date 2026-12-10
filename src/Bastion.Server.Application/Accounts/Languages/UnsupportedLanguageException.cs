using System;

namespace Bastion.Server.Application.Accounts.Languages;

public sealed class UnsupportedLanguageException : Exception
{
    public UnsupportedLanguageException(string languageCode)
        : base($"The game does not offer the language. LanguageCode={languageCode}")
    {
        LanguageCode = languageCode;
    }

    public string LanguageCode { get; }
}
