using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class LanguageSettingsViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(LanguageSettingsViewModel));

    private readonly LoggedInSession _session;
    private readonly IAccountSettingsClient _accountSettings;
    private readonly ILanguageService _languages;

    public LanguageSettingsViewModel(
        LoggedInSession session,
        IAccountSettingsClient accountSettings,
        ILanguageService languages)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(accountSettings);
        ArgumentNullException.ThrowIfNull(languages);

        _session = session;
        _accountSettings = accountSettings;
        _languages = languages;
        SaveFailureMessage = string.Empty;
        Set(languages.CurrentLanguage, nameof(SelectedLanguage));
    }

    public event EventHandler? SessionEnded;

    public event EventHandler? LanguageChanged;

    public IReadOnlyList<SupportedLanguage> Languages => _languages.Languages;

    public SupportedLanguage SelectedLanguage
    {
        get => Get<SupportedLanguage>();
        set
        {
            if (value is null)
            {
                return;
            }

            _ = ChangeLanguage(value);
        }
    }

    public bool HasSaveFailed
    {
        get => Get<bool>();
        private set => Set(value);
    }

    private bool IsSaving
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsSaving))]
    public bool CanRetry => !IsSaving;

    public string SaveFailureMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public void Refresh()
    {
        Set(_languages.CurrentLanguage, nameof(SelectedLanguage));
    }

    public async Task ChangeLanguage(SupportedLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (!Set(language, nameof(SelectedLanguage)))
        {
            return;
        }

        _languages.ChangeLanguage(language);
        LanguageChanged?.Invoke(this, EventArgs.Empty);
        HasSaveFailed = false;
        await SaveInAccount();
    }

    public async Task SaveInAccount()
    {
        if (IsSaving)
        {
            return;
        }

        IsSaving = true;
        try
        {
            await SaveUntilUpToDate();
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session was closed when the player changed the language.", ex);
            SessionEnded?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task SaveUntilUpToDate()
    {
        SupportedLanguage savedLanguage;
        do
        {
            savedLanguage = SelectedLanguage;
            await Save(savedLanguage);
        }
        while (savedLanguage != SelectedLanguage);
    }

    private async Task Save(SupportedLanguage language)
    {
        string sessionToken = _session.Token;
        string languageCode = language.AccountLanguageCode;
        try
        {
            await Task.Run(() => _accountSettings.ChangePreferredLanguage(sessionToken, languageCode));
            HasSaveFailed = false;
        }
        catch (ServerUnreachableException ex)
        {
            ReportSaveFailure(language, ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportSaveFailure(language, ex);
        }
        catch (ServerErrorException ex)
        {
            ReportSaveFailure(language, ex);
        }
    }

    private void ReportSaveFailure(SupportedLanguage language, Exception cause)
    {
        _logger.Warn("The language could not be saved in the account; this device keeps it.", cause);
        if (language != SelectedLanguage)
        {
            return;
        }

        SaveFailureMessage = Strings.SettingsLanguageSaveFailed;
        HasSaveFailed = true;
    }
}
