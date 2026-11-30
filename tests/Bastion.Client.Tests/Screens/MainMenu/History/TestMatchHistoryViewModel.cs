using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.History;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.History;

public sealed class TestMatchHistoryViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const int FirstPageIndex = 0;
    private const int SecondPageIndex = 1;
    private const int OnePage = 1;
    private const int TwoPages = 2;

    private readonly FakeMatchHistoryClient _history = new FakeMatchHistoryClient();
    private readonly MatchHistoryViewModel _viewModel;

    public TestMatchHistoryViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new MatchHistoryViewModel(session, _history);
    }

    [Fact]
    public async Task Open_PlayedMatch_ShowsOneRow()
    {
        GivePage(FirstPageIndex, OnePage);

        await _viewModel.Open();

        Assert.Single(_viewModel.Rows);
    }

    [Fact]
    public async Task Open_NoMatches_ShowsTheNoMatchesState()
    {
        await _viewModel.Open();

        Assert.True(_viewModel.HasNoMatches);
    }

    [Fact]
    public async Task SelectGameMode_NoMatchesInMode_ShowsTheFilteredState()
    {
        await _viewModel.Open();

        await _viewModel.SelectGameMode(HistoryModeFilter.Quick);

        Assert.True(_viewModel.HasNoFilteredMatches);
    }

    [Fact]
    public async Task SelectEndReason_Timeout_AsksForTimeoutMatches()
    {
        await _viewModel.Open();

        await _viewModel.SelectEndReason(HistoryEndFilter.Timeout);

        Assert.Equal(HistoryEndFilter.Timeout, _history.LastQuery.EndReason);
    }

    [Fact]
    public async Task ClearFilters_FilteredHistory_AsksForAnyGameMode()
    {
        await _viewModel.Open();
        await _viewModel.SelectGameMode(HistoryModeFilter.Quick);

        await _viewModel.ClearFilters();

        Assert.Equal(HistoryModeFilter.Any, _history.LastQuery.GameMode);
    }

    [Fact]
    public async Task GoToNextPage_TwoPages_AsksForTheSecondPage()
    {
        GivePage(FirstPageIndex, TwoPages);
        await _viewModel.Open();

        await _viewModel.GoToNextPage();

        Assert.Equal(SecondPageIndex, _history.LastQuery.PageIndex);
    }

    [Fact]
    public async Task Open_OnePage_CannotGoToNextPage()
    {
        GivePage(FirstPageIndex, OnePage);

        await _viewModel.Open();

        Assert.False(_viewModel.CanGoToNextPage);
    }

    [Fact]
    public async Task Open_ServerError_ShowsTheLoadFailure()
    {
        _history.LoadFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_InvalidSelection_ShowsTheLoadFailure()
    {
        _history.LoadFailure = CreateRejection(MatchHistoryRejection.InvalidSelection);

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _history.LoadFailure = CreateRejection(MatchHistoryRejection.GuestAccount);

        await _viewModel.Open();

        Assert.True(_viewModel.IsGuestAccount);
    }

    [Fact]
    public async Task Open_SessionEnded_RaisesSessionExpired()
    {
        _history.LoadFailure = new InvalidSessionException();
        bool isSessionExpired = false;
        _viewModel.SessionExpired += (sender, e) => isSessionExpired = true;

        await _viewModel.Open();

        Assert.True(isSessionExpired);
    }

    private void GivePage(int pageIndex, int pageCount)
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreatePrivate(StandingResult.Won, EndedMatchReason.Goal);
        _history.ShownPage = new HistoryPage([match], pageIndex, pageCount);
    }

    private static MatchHistoryRejectedException CreateRejection(MatchHistoryRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new MatchHistoryRejectedException(rejection, cause);
    }
}
