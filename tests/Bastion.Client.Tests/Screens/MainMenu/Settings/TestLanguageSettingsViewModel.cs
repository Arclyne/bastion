using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Accounts.Settings;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Settings;

public sealed class TestLanguageSettingsViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "pedro_peon";
    private const string PreferredLanguage = "en";
    private const int LanguageCodeIndex = 1;

    private static readonly SupportedLanguage _spanish = LanguageCatalog.Languages[0];

    private readonly IAccountSettingsClient _accountSettings = Substitute.For<IAccountSettingsClient>();
    private readonly FakeLanguageService _languages = new();
    private readonly List<(bool HasSaveFailed, bool CanRetry)> _statesWhileSaving = [];
    private readonly List<string?> _changedProperties = [];
    private readonly SemaphoreSlim _firstSaveStarted = new(initialCount: 0);
    private readonly SemaphoreSlim _firstSaveRelease = new(initialCount: 0);
    private readonly LanguageSettingsViewModel _viewModel;

    public TestLanguageSettingsViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new LanguageSettingsViewModel(session, _accountSettings, _languages);
    }

    public void Dispose()
    {
        _firstSaveStarted.Dispose();
        _firstSaveRelease.Dispose();
    }

    [Fact]
    public void Constructor_ShowsTheLanguageOnScreen()
    {
        Assert.Equal(LanguageCatalog.English, _viewModel.SelectedLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_ShowsItOnScreen()
    {
        await _viewModel.ChangeLanguage(_spanish);

        Assert.Equal(_spanish, _languages.CurrentLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_SavesItInTheAccount()
    {
        await _viewModel.ChangeLanguage(_spanish);

        _accountSettings.Received(1).ChangePreferredLanguage(SessionToken, _spanish.AccountLanguageCode);
    }

    [Fact]
    public async Task ChangeLanguage_OtherLanguage_RaisesLanguageChanged()
    {
        bool hasLanguageChanged = false;
        _viewModel.LanguageChanged += (_, _) => hasLanguageChanged = true;

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(hasLanguageChanged);
    }

    [Fact]
    public async Task ChangeLanguage_SameLanguage_DoesNotCallTheServer()
    {
        await _viewModel.ChangeLanguage(LanguageCatalog.English);

        _accountSettings.DidNotReceiveWithAnyArgs().ChangePreferredLanguage(default!, default!);
    }

    [Fact]
    public async Task ChangeLanguage_LostConnection_Warns()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(_viewModel.HasSaveFailed);
    }

    [Fact]
    public async Task ChangeLanguage_UnreachableServer_SaysItWasNotSaved()
    {
        ThrowOnSave(new ServerUnreachableException());

        await _viewModel.ChangeLanguage(_spanish);

        Assert.Equal(Strings.SettingsLanguageSaveFailed, _viewModel.SaveFailureMessage);
    }

    [Fact]
    public async Task ChangeLanguage_LostConnection_KeepsTheLanguageOnScreen()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));

        await _viewModel.ChangeLanguage(_spanish);

        Assert.Equal(_spanish, _languages.CurrentLanguage);
    }

    [Fact]
    public async Task ChangeLanguage_ClosedSession_RaisesSessionEnded()
    {
        ThrowOnSave(new InvalidSessionException());
        bool hasSessionEnded = false;
        _viewModel.SessionEnded += (_, _) => hasSessionEnded = true;

        await _viewModel.ChangeLanguage(_spanish);

        Assert.True(hasSessionEnded);
    }

    [Fact]
    public async Task ChangeLanguage_ClosedSession_DoesNotWarnAboutTheLanguage()
    {
        ThrowOnSave(new InvalidSessionException());

        await _viewModel.ChangeLanguage(_spanish);

        Assert.False(_viewModel.HasSaveFailed);
    }

    [Fact]
    public async Task Refresh_AfterFailedSave_KeepsTheWarning()
    {
        ThrowOnSave(new ConnectionLostException(new TimeoutException()));
        await _viewModel.ChangeLanguage(_spanish);

        _viewModel.Refresh();

        Assert.True(_viewModel.HasSaveFailed);
    }

    [Fact]
    public async Task SaveInAccount_AfterFailedSave_ClearsTheWarning()
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Do(Callback.FirstThrow(new ServerErrorException()));
        await _viewModel.ChangeLanguage(_spanish);

        await _viewModel.SaveInAccount();

        Assert.False(_viewModel.HasSaveFailed);
    }

    [Fact]
    public async Task SaveInAccount_AfterFailedSave_KeepsTheWarningWhileItSaves()
    {
        RecordStatesWhileSaving();
        ThrowOnSave(new ServerErrorException());
        await _viewModel.ChangeLanguage(_spanish);

        await _viewModel.SaveInAccount();

        Assert.Equal([(false, false), (true, false)], _statesWhileSaving);
    }

    [Fact]
    public async Task SaveInAccount_FailedAgain_CanRetry()
    {
        ThrowOnSave(new ServerErrorException());
        await _viewModel.ChangeLanguage(_spanish);

        await _viewModel.SaveInAccount();

        Assert.True(_viewModel.CanRetry);
    }

    [Fact]
    public async Task ChangeLanguage_AfterFailedSave_HidesTheWarningWhileItSaves()
    {
        RecordStatesWhileSaving();
        ThrowOnSave(new ServerErrorException());
        await _viewModel.ChangeLanguage(_spanish);

        await _viewModel.ChangeLanguage(LanguageCatalog.English);

        Assert.Equal([(false, false), (false, false)], _statesWhileSaving);
    }

    [Fact]
    public async Task CanRetry_LanguageSaved_IsAnnounced()
    {
        _viewModel.PropertyChanged += RecordChange;

        await _viewModel.SaveInAccount();

        Assert.Contains(nameof(_viewModel.CanRetry), _changedProperties);
    }

    [Fact]
    public async Task ChangeLanguage_BackAndForthWhileSaving_SavesTheLastOneAtTheEnd()
    {
        HoldFirstSave();
        Task firstChange = _viewModel.ChangeLanguage(_spanish);
        await _firstSaveStarted.WaitAsync(TestContext.Current.CancellationToken);

        await _viewModel.ChangeLanguage(LanguageCatalog.English);
        _firstSaveRelease.Release();
        await firstChange;

        IEnumerable<object?> savedLanguageCodes = _accountSettings.ReceivedCalls()
            .Select(call => call.GetArguments()[LanguageCodeIndex]);
        Assert.Equal([_spanish.AccountLanguageCode, LanguageCatalog.English.AccountLanguageCode], savedLanguageCodes);
    }

    [Fact]
    public async Task ChangeLanguage_WhileAnotherOneFails_SavesTheLastOneWithoutWarning()
    {
        RecordStatesWhileSaving();
        HoldFirstSave();
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Do(Callback.FirstThrow(new ServerErrorException()));
        Task firstChange = _viewModel.ChangeLanguage(_spanish);
        await _firstSaveStarted.WaitAsync(TestContext.Current.CancellationToken);

        await _viewModel.ChangeLanguage(LanguageCatalog.English);
        _firstSaveRelease.Release();
        await firstChange;

        Assert.Equal([(false, false), (false, false)], _statesWhileSaving);
    }

    private void HoldFirstSave()
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Do(Callback.First(HoldSave));
    }

    private void HoldSave(CallInfo call)
    {
        _firstSaveStarted.Release();
        _firstSaveRelease.Wait(TestContext.Current.CancellationToken);
    }

    private void RecordChange(object? sender, PropertyChangedEventArgs e)
    {
        _changedProperties.Add(e.PropertyName);
    }

    private void RecordStatesWhileSaving()
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Do(_ => _statesWhileSaving.Add((_viewModel.HasSaveFailed, _viewModel.CanRetry)));
    }

    private void ThrowOnSave(Exception failure)
    {
        _accountSettings.WhenForAnyArgs(client => client.ChangePreferredLanguage(default!, default!))
            .Throw(failure);
    }
}
