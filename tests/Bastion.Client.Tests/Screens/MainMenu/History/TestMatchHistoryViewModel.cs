using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.MatchHistory;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.History;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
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
    private const int FirstRow = 0;
    private const int TwoPages = 2;

    private readonly IMatchHistoryClient _history = Substitute.For<IMatchHistoryClient>();
    private readonly MatchHistoryViewModel _viewModel;

    public TestMatchHistoryViewModel()
    {
        _history.ListMatchHistory(default!, default!).ReturnsForAnyArgs(new HistoryPage([], FirstPageIndex, OnePage));
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _viewModel = new MatchHistoryViewModel(session, _history, TimeProvider.System);
    }

    [Fact]
    public async Task Open_PlayedMatch_ShowsOneRow()
    {
        GivePage(FirstPageIndex, OnePage);

        await _viewModel.Open();

        Assert.Single(_viewModel.Rows);
    }

    [Fact]
    public async Task Open_PlayedMatch_KnowsTheRivalOfTheRow()
    {
        GivePage(FirstPageIndex, OnePage);

        await _viewModel.Open();

        Assert.Equal([HistoryMatchSampleFactory.RivalNickname], _viewModel.Rows[FirstRow].RivalNicknames);
    }

    [Fact]
    public void Close_RivalPickerOpen_ClosesItToo()
    {
        _viewModel.RivalPicker.Pick([Nickname, HistoryMatchSampleFactory.RivalNickname]);

        _viewModel.Close();

        Assert.False(_viewModel.RivalPicker.IsOpen);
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

        _history.Received(1).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistoryQuery>(query => query.EndReason == HistoryEndFilter.Timeout));
    }

    [Fact]
    public async Task ClearFilters_FilteredHistory_AsksForAnyGameMode()
    {
        await _viewModel.Open();
        await _viewModel.SelectGameMode(HistoryModeFilter.Quick);

        await _viewModel.ClearFilters();

        _history.Received(2).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistoryQuery>(query => query.GameMode == HistoryModeFilter.Any));
    }

    [Fact]
    public async Task GoToNextPage_TwoPages_AsksForTheSecondPage()
    {
        GivePage(FirstPageIndex, TwoPages);
        await _viewModel.Open();

        await _viewModel.GoToNextPage();

        _history.Received(1).ListMatchHistory(
            Arg.Any<string>(),
            Arg.Is<MatchHistoryQuery>(query => query.PageIndex == SecondPageIndex));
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
        _history.ListMatchHistory(default!, default!).ThrowsForAnyArgs(new ServerErrorException());

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_InvalidSelection_ShowsTheLoadFailure()
    {
        _history.ListMatchHistory(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(MatchHistoryRejection.InvalidSelection));

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        _history.ListMatchHistory(default!, default!)
            .ThrowsForAnyArgs(CreateRejection(MatchHistoryRejection.GuestAccount));

        await _viewModel.Open();

        Assert.True(_viewModel.IsGuestAccount);
    }

    [Fact]
    public async Task Open_SessionEnded_RaisesSessionExpired()
    {
        _history.ListMatchHistory(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());
        bool isSessionExpired = false;
        _viewModel.SessionExpired += (_, _) => isSessionExpired = true;

        await _viewModel.Open();

        Assert.True(isSessionExpired);
    }

    private void GivePage(int pageIndex, int pageCount)
    {
        HistoryMatch match = HistoryMatchSampleFactory.CreateWithoutElo(HistoryResult.Won, EndedMatchReason.Goal);
        _history.ListMatchHistory(default!, default!).ReturnsForAnyArgs(new HistoryPage([match], pageIndex, pageCount));
    }

    private static MatchHistoryRejectedException CreateRejection(MatchHistoryRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new MatchHistoryRejectedException(rejection, cause);
    }
}
