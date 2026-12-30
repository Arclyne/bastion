using System;
using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Domain.Common;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeLanguageService : ILanguageService
{
    public FakeLanguageService()
    {
        Languages = LanguageCatalog.Languages;
        CurrentLanguage = LanguageCatalog.Default;
    }

    public IReadOnlyList<SupportedLanguage> Languages { get; }

    public SupportedLanguage CurrentLanguage { get; private set; }

    public bool HasSavedLanguage { get; private set; }

    public event EventHandler? LanguageChanged
    {
        add
        {
        }

        remove
        {
        }
    }

    public void LoadInitialLanguage()
    {
    }

    public void ChangeLanguage(SupportedLanguage language)
    {
        CurrentLanguage = language;
        HasSavedLanguage = true;
    }

    public void ShowAccountLanguage(string preferredLanguage)
    {
        Lookup<SupportedLanguage> foundLanguage = LanguageCatalog.FindPreferred(preferredLanguage);
        if (foundLanguage.IsFound)
        {
            CurrentLanguage = foundLanguage.GetValue();
        }
    }

    public void RestoreDeviceLanguage()
    {
    }
}
