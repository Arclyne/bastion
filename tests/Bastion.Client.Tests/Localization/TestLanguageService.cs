using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Gum.Localization;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Localization;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestLanguageService : IDisposable
{
    private const string SavedCultureName = "es-MX";

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;

    public void Dispose()
    {
        Strings.Culture = null;
        CultureInfo.DefaultThreadCurrentCulture = null;
        CultureInfo.DefaultThreadCurrentUICulture = null;
        CultureInfo.CurrentUICulture = _originalUiCulture;
    }

    [Fact]
    public void LoadInitialLanguage_SavedLanguage_UsesSavedLanguage()
    {
        UseEnglishAsSystemLanguage();
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);

        languages.LoadInitialLanguage();

        Assert.Equal(SavedCultureName, languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public void LoadInitialLanguage_NoSavedLanguage_UsesSystemLanguage()
    {
        UseEnglishAsSystemLanguage();
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(string.Empty);
        LanguageService languages = CreateLanguageService(preferenceStore);

        languages.LoadInitialLanguage();

        Assert.Equal(LanguageCatalog.English, languages.CurrentLanguage);
    }

    [Fact]
    public void LoadInitialLanguage_UnreadableSavedLanguage_UsesSystemLanguage()
    {
        UseEnglishAsSystemLanguage();
        var readFailure = new IOException();
        ILanguagePreferenceStore preferenceStore = Substitute.For<ILanguagePreferenceStore>();
        preferenceStore.LoadCultureName().Throws(readFailure);
        LanguageService languages = CreateLanguageService(preferenceStore);

        languages.LoadInitialLanguage();

        Assert.Equal(LanguageCatalog.English, languages.CurrentLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_InsideAsyncFlow_KeepsTextsInNewLanguageAfterward()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        var englishCulture = new CultureInfo(LanguageCatalog.English.CultureName);
        string? englishTagline = Strings.ResourceManager.GetString(nameof(Strings.LoginTagline), englishCulture);

        await ChangeLanguageAfterAwait(languages, LanguageCatalog.English);

        Assert.Equal(englishTagline, Strings.LoginTagline);
    }

    [Fact]
    public async Task ChangeLanguage_InsideAsyncFlow_FormatsInNewLanguageAfterward()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();

        await ChangeLanguageAfterAwait(languages, LanguageCatalog.English);

        Assert.Equal(LanguageCatalog.English.CultureName, CultureInfo.CurrentCulture.Name);
    }

    private static void UseEnglishAsSystemLanguage()
    {
        var englishCulture = new CultureInfo(LanguageCatalog.English.CultureName);
        CultureInfo.CurrentUICulture = englishCulture;
    }

    private static ILanguagePreferenceStore CreatePreferenceStore(string savedCultureName)
    {
        ILanguagePreferenceStore preferenceStore = Substitute.For<ILanguagePreferenceStore>();
        preferenceStore.LoadCultureName().Returns(savedCultureName);
        return preferenceStore;
    }

    private static LanguageService CreateLanguageService(ILanguagePreferenceStore preferenceStore)
    {
        var localizationService = new LocalizationService();
        return new LanguageService(preferenceStore, localizationService);
    }

    private static async Task ChangeLanguageAfterAwait(ILanguageService languages, SupportedLanguage language)
    {
        await Task.Yield();
        languages.ChangeLanguage(language);
    }
}
