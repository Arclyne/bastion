using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Accounts.TwoFactor;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Security;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class SettingsViewModel : ViewModel, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SettingsViewModel));

    private readonly LoggedInSession _session;
    private readonly IAccountSettingsClient _accountSettings;

    public SettingsViewModel(
        LoggedInSession session,
        IAccountSettingsClient accountSettings,
        ITwoFactorClient twoFactor,
        IProfileClient profiles,
        IPhotoDropSource photoDrops,
        IPhotoPreparer photoPreparer,
        ILanguageService languages,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(accountSettings);
        ArgumentNullException.ThrowIfNull(twoFactor);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(photoDrops);
        ArgumentNullException.ThrowIfNull(photoPreparer);
        ArgumentNullException.ThrowIfNull(languages);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _accountSettings = accountSettings;
        TwoFactor = new TwoFactorSettingsViewModel(session, twoFactor, timeProvider);
        TwoFactor.SessionEnded += HandleSessionEnded;
        TwoFactor.AccountLocked += HandleAccountLocked;
        PasswordChange = new PasswordChangeViewModel(session, accountSettings);
        PasswordChange.PasswordChanged += HandlePasswordChanged;
        PasswordChange.OutcomeLost += HandlePasswordOutcomeLost;
        PasswordChange.SessionEnded += HandleSessionEnded;
        PasswordChange.AccountLocked += HandleAccountLocked;
        ProfileEdit = new ProfileEditViewModel(session, profiles, photoDrops, photoPreparer, timeProvider);
        ProfileEdit.ProfileSaved += HandleProfileSaved;
        ProfileEdit.SessionEnded += HandleSessionEnded;
        Language = new LanguageSettingsViewModel(session, accountSettings, languages);
        Language.SessionEnded += HandleSessionEnded;
        NoticeMessage = string.Empty;
    }

    public event EventHandler? LogoutStarted;

    public event EventHandler? LoggedOut;

    public event EventHandler? SessionEnded;

    public event EventHandler? AccountLocked;

    public TwoFactorSettingsViewModel TwoFactor { get; }

    public PasswordChangeViewModel PasswordChange { get; }

    public ProfileEditViewModel ProfileEdit { get; }

    public LanguageSettingsViewModel Language { get; }

    public string Nickname => _session.Nickname;

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public SettingsSection SelectedSection
    {
        get => Get<SettingsSection>();
        private set => Set(value);
    }

    [DependsOn(nameof(SelectedSection))]
    public bool IsAccountSectionSelected => SelectedSection == SettingsSection.Account;

    [DependsOn(nameof(SelectedSection))]
    public bool IsLanguageSectionSelected => SelectedSection == SettingsSection.Language;

    public bool IsLogoutDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    private bool IsLoggingOut
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsLoggingOut))]
    public bool IsIdle => !IsLoggingOut;

    public bool HasOpenDialog =>
        IsLogoutDialogOpen || PasswordChange.IsOpen || TwoFactor.IsDialogOpen || ProfileEdit.IsOpen;

    public NoticeTone NoticeTone
    {
        get => Get<NoticeTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeTone))]
    public bool HasNotice => NoticeTone != NoticeTone.None;

    public string NoticeMessage
    {
        get => Get<string>();
        private set => Set(value);
    }

    public async Task Open()
    {
        if (IsOpen)
        {
            return;
        }

        ClearNotice();
        SelectedSection = SettingsSection.Account;
        Language.Refresh();
        IsOpen = true;
        await TwoFactor.Open();
    }

    public void SelectSection(SettingsSection section)
    {
        if (IsLoggingOut)
        {
            return;
        }

        ClearNotice();
        SelectedSection = section;
    }

    public void OpenPasswordChange()
    {
        ClearNotice();
        PasswordChange.Open();
    }

    public async Task OpenProfileEdit()
    {
        ClearNotice();
        await ProfileEdit.Open();
    }

    public async Task BeginTwoFactorChange()
    {
        ClearNotice();
        if (!TwoFactor.IsStatusKnown)
        {
            await TwoFactor.RetryStatus();
            return;
        }

        TwoFactor.BeginChange();
    }

    public void AskToLogOut()
    {
        if (IsLoggingOut)
        {
            return;
        }

        ClearNotice();
        IsLogoutDialogOpen = true;
    }

    public void CancelLogOut()
    {
        if (IsLoggingOut)
        {
            return;
        }

        IsLogoutDialogOpen = false;
    }

    public async Task ConfirmLogOut()
    {
        if (IsLoggingOut || !IsLogoutDialogOpen)
        {
            return;
        }

        IsLoggingOut = true;
        LogoutStarted?.Invoke(this, EventArgs.Empty);
        try
        {
            string sessionToken = _session.Token;
            await Task.Run(() => _accountSettings.LogOut(sessionToken));
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The session was already closed when the player logged out.", ex);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Warn("The server could not be reached to close the session; the client forgets it anyway.", ex);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Warn("The connection was lost while the session was closing; the client forgets it anyway.", ex);
        }
        catch (ServerErrorException ex)
        {
            _logger.Error("The server could not close the session; the client forgets it anyway.", ex);
        }
        finally
        {
            IsLoggingOut = false;
        }

        CloseSettings();
        LoggedOut?.Invoke(this, EventArgs.Empty);
    }

    public void CloseOpenDialog()
    {
        if (IsLogoutDialogOpen)
        {
            CancelLogOut();
            return;
        }

        if (PasswordChange.IsOpen)
        {
            PasswordChange.Cancel();
            return;
        }

        if (ProfileEdit.IsDiscardDialogOpen)
        {
            ProfileEdit.KeepEditing();
            return;
        }

        if (ProfileEdit.IsOpen)
        {
            ProfileEdit.Cancel();
            return;
        }

        if (!TwoFactor.IsDialogOpen)
        {
            throw new InvalidOperationException("Settings has no open dialog to close.");
        }

        TwoFactor.Cancel();
    }

    public void Close()
    {
        if (IsLoggingOut)
        {
            return;
        }

        CloseSettings();
    }

    public void Dispose()
    {
        PasswordChange.PasswordChanged -= HandlePasswordChanged;
        PasswordChange.OutcomeLost -= HandlePasswordOutcomeLost;
        PasswordChange.SessionEnded -= HandleSessionEnded;
        PasswordChange.AccountLocked -= HandleAccountLocked;
        ProfileEdit.ProfileSaved -= HandleProfileSaved;
        ProfileEdit.SessionEnded -= HandleSessionEnded;
        Language.SessionEnded -= HandleSessionEnded;
        TwoFactor.SessionEnded -= HandleSessionEnded;
        TwoFactor.AccountLocked -= HandleAccountLocked;
        ProfileEdit.Dispose();
        TwoFactor.Dispose();
    }

    private void CloseSettings()
    {
        IsLogoutDialogOpen = false;
        PasswordChange.Close();
        ProfileEdit.Close();
        TwoFactor.Close();
        ClearNotice();
        IsOpen = false;
    }

    private void HandlePasswordChanged(object? sender, PasswordChangedEventArgs e)
    {
        bool hasClosedSessions = e.ClosedSessionCount > 0;
        NoticeMessage = hasClosedSessions ? Strings.PasswordChangeSucceeded : Strings.PasswordChangeSucceededAlone;
        NoticeTone = NoticeTone.Success;
    }

    private void HandlePasswordOutcomeLost(object? sender, EventArgs e)
    {
        NoticeMessage = Strings.PasswordChangeOutcomeUnknown;
        NoticeTone = NoticeTone.Error;
    }

    private void HandleProfileSaved(object? sender, EventArgs e)
    {
        NoticeMessage = Strings.ProfileEditSaved;
        NoticeTone = NoticeTone.Success;
    }

    private void HandleSessionEnded(object? sender, EventArgs e)
    {
        CloseSettings();
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void HandleAccountLocked(object? sender, EventArgs e)
    {
        CloseSettings();
        AccountLocked?.Invoke(this, EventArgs.Empty);
    }

    private void ClearNotice()
    {
        TwoFactor.ClearNotice();
        NoticeMessage = string.Empty;
        NoticeTone = NoticeTone.None;
    }
}
