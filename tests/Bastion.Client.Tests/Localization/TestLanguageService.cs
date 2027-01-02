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
    private const string UnsupportedCultureName = "fr-FR";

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

    [Fact]
    public void ShowAccountLanguage_OtherLanguage_ShowsIt()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(LanguageCatalog.English.CultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();

        languages.ShowAccountLanguage(SavedCultureName);

        Assert.Equal(SavedCultureName, languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public void ShowAccountLanguage_OtherLanguage_DoesNotSaveIt()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(LanguageCatalog.English.CultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();

        languages.ShowAccountLanguage(SavedCultureName);

        preferenceStore.DidNotReceiveWithAnyArgs().SaveCultureName(default!);
    }

    [Theory]
    [InlineData("")]
    [InlineData(UnsupportedCultureName)]
    public void ShowAccountLanguage_NoSupportedLanguage_KeepsTheOneOnScreen(string preferredLanguage)
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();

        languages.ShowAccountLanguage(preferredLanguage);

        Assert.Equal(SavedCultureName, languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public void ShowAccountLanguage_SameLanguageOnScreen_DoesNotTranslateAgain()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        EventHandler languageChanged = Substitute.For<EventHandler>();
        languages.LanguageChanged += languageChanged;

        languages.ShowAccountLanguage(SavedCultureName);

        languageChanged.DidNotReceiveWithAnyArgs().Invoke(default, default!);
    }

    [Fact]
    public void ShowAccountLanguage_Null_Throws()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);

        Action showMissingLanguage = () => languages.ShowAccountLanguage(null!);

        Assert.Throws<ArgumentNullException>(showMissingLanguage);
    }

    [Fact]
    public void RestoreDeviceLanguage_SameLanguageOnScreen_DoesNotTranslateAgain()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        EventHandler languageChanged = Substitute.For<EventHandler>();
        languages.LanguageChanged += languageChanged;

        languages.RestoreDeviceLanguage();

        languageChanged.DidNotReceiveWithAnyArgs().Invoke(default, default!);
    }

    [Fact]
    public void RestoreDeviceLanguage_AccountInOtherLanguage_ShowsTheSavedLanguage()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        languages.ShowAccountLanguage(LanguageCatalog.English.CultureName);

        languages.RestoreDeviceLanguage();

        Assert.Equal(SavedCultureName, languages.CurrentLanguage.CultureName);
    }

    [Fact]
    public void RestoreDeviceLanguage_NoSavedLanguage_ShowsTheSystemLanguage()
    {
        UseEnglishAsSystemLanguage();
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(string.Empty);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        languages.ShowAccountLanguage(SavedCultureName);

        languages.RestoreDeviceLanguage();

        Assert.Equal(LanguageCatalog.English, languages.CurrentLanguage);
    }

    [Fact]
    public void RestoreDeviceLanguage_LanguageChangedByThePlayer_KeepsThatChoice()
    {
        ILanguagePreferenceStore preferenceStore = CreatePreferenceStore(SavedCultureName);
        LanguageService languages = CreateLanguageService(preferenceStore);
        languages.LoadInitialLanguage();
        languages.ChangeLanguage(LanguageCatalog.English);
        languages.ShowAccountLanguage(SavedCultureName);

        languages.RestoreDeviceLanguage();

        Assert.Equal(LanguageCatalog.English, languages.CurrentLanguage);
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
