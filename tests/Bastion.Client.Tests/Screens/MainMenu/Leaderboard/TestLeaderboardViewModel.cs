using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Leaderboard;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Leaderboard;

public sealed class TestLeaderboardViewModel
{
    private const string SessionToken = "session-token";
    private const string PreferredLanguage = "es-MX";
    private const string OwnNickname = "luis_quo";
    private const string RivalNickname = "marta_muros";
    private const string ThirdNickname = "pedro_peon";
    private const string FourthNickname = "sofia_salto";
    private const string SearchText = "mar";
    private const string PaddedSearchText = "  mar  ";
    private const string BlankText = "   ";
    private const int FirstPosition = 1;
    private const int SecondPosition = 2;
    private const int ThirdPosition = 3;
    private const int FourthPosition = 4;
    private const int FortiethPosition = 40;
    private const int FirstPageIndex = 0;
    private const int SecondPageIndex = 1;
    private const int LastPageIndex = 2;
    private const int SecondPageNumber = 2;
    private const int ThreePages = 3;
    private const int OnePage = 1;
    private const int TwoMatchesPlayed = 2;
    private const int TwoRequests = 2;
    private const int ThreeRequests = 3;
    private const int OneExpiry = 1;
    private const int OnePhotoRequest = 1;

    private static readonly RankingSelection _classicGlobalFirstPage = new(
        RankingGameMode.Classic,
        RankingScope.Global,
        FirstPageIndex);

    private static readonly RankingSelection _classicFriendsFirstPage = new(
        RankingGameMode.Classic,
        RankingScope.Friends,
        FirstPageIndex);

    private static readonly byte[] _photo = [0x89, 0x50, 0x4E, 0x47];
    private static readonly PlayerAvatar _avatarWithPhoto = new(ProfilePolicy.FirstIconId, FakeProfileClient.DefaultPhotoId);

    private static readonly string[] _ownRivalAndThirdNicknames = [OwnNickname, RivalNickname, ThirdNickname];
    private static readonly bool[] _expectedTopThreeFlags = [true, true, true, false];

    private readonly FakeLeaderboardClient _leaderboardClient = new();
    private readonly FakeProfileClient _profileClient = new();
    private readonly LeaderboardViewModel _viewModel;
    private int _sessionExpiryCount;

    public TestLeaderboardViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        var photos = new ProfilePhotoCache(session, _profileClient);
        _viewModel = new LeaderboardViewModel(session, _leaderboardClient, photos);
    }

    [Fact]
    public async Task Open_AnyTime_RequestsClassicGlobalFirstPage()
    {
        await _viewModel.Open();

        RankingSelection requestedSelection = _leaderboardClient.Selections[0];
        Assert.Equal(_classicGlobalFirstPage, requestedSelection);
    }

    [Fact]
    public async Task Open_RivalWithPhoto_ShowsThePhotoInTheRow()
    {
        GiveRivalWithPhoto();

        await _viewModel.Open();

        LeaderboardRowViewModel rivalRow = _viewModel.Rows.Single(row => row.Nickname == RivalNickname);
        Assert.Equal(_photo, rivalRow.PhotoBytes);
    }

    [Fact]
    public async Task Open_OwnRowWithoutPhoto_KeepsTheIcon()
    {
        GiveRivalWithPhoto();

        await _viewModel.Open();

        Assert.Empty(_viewModel.OwnRow.PhotoBytes);
    }

    [Fact]
    public async Task Open_OwnPhotoInPageAndOwnRow_AsksForThePhotoOnce()
    {
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateQualified(OwnNickname, _avatarWithPhoto, FirstPosition);
        GivePage([ownEntry], ownEntry, OnePage);
        _profileClient.StoredPhoto = _photo;

        await _viewModel.Open();

        Assert.Equal(OnePhotoRequest, _profileClient.PhotoRequestCount);
        Assert.Equal(_photo, _viewModel.OwnRow.PhotoBytes);
    }

    [Fact]
    public async Task Open_AfterFriendsAndQuick_RequestsClassicGlobalFirstPage()
    {
        await _viewModel.SelectScope(RankingScope.Friends);
        await _viewModel.SelectGameMode(RankingGameMode.Quick);

        await _viewModel.Open();

        RankingSelection lastSelection = _leaderboardClient.Selections[^1];
        Assert.Equal(_classicGlobalFirstPage, lastSelection);
    }

    [Fact]
    public async Task Open_AnyTime_IsOpen()
    {
        await _viewModel.Open();

        Assert.True(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Close_AfterOpen_IsNotOpen()
    {
        await _viewModel.Open();

        _viewModel.Close();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Open_QualifiedPlayers_ListsNicknamesInOrder()
    {
        GiveFirstOfThreePages();

        await _viewModel.Open();

        IEnumerable<string> nicknames = _viewModel.Rows.Select(row => row.Nickname);
        Assert.Equal(_ownRivalAndThirdNicknames, nicknames);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task Open_EnglishOrSpanishNickname_ShowsSameNickname(string nickname)
    {
        RankingEntry entry = RankingEntrySampleFactory.CreateQualified(nickname, FirstPosition);
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateUnqualified(OwnNickname, TwoMatchesPlayed);
        RankingEntry[] entries = [entry];
        GivePage(entries, ownEntry, OnePage);

        await _viewModel.Open();

        LeaderboardRowViewModel first = _viewModel.Rows[0];
        Assert.Equal(nickname, first.Nickname);
    }

    [Fact]
    public async Task Open_FourQualifiedPlayers_HighlightsTopThree()
    {
        RankingEntry first = RankingEntrySampleFactory.CreateQualified(OwnNickname, FirstPosition);
        RankingEntry second = RankingEntrySampleFactory.CreateQualified(RivalNickname, SecondPosition);
        RankingEntry third = RankingEntrySampleFactory.CreateQualified(ThirdNickname, ThirdPosition);
        RankingEntry fourth = RankingEntrySampleFactory.CreateQualified(FourthNickname, FourthPosition);
        RankingEntry[] entries = [first, second, third, fourth];
        GivePage(entries, first, OnePage);

        await _viewModel.Open();

        IEnumerable<bool> topThreeFlags = _viewModel.Rows.Select(row => row.IsTopThree);
        Assert.Equal(_expectedTopThreeFlags, topThreeFlags);
    }

    [Fact]
    public async Task Open_OwnEntryOutsidePage_ShowsOwnPosition()
    {
        RankingEntry rivalEntry = RankingEntrySampleFactory.CreateQualified(RivalNickname, FirstPosition);
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateQualified(OwnNickname, FortiethPosition);
        RankingEntry[] entries = [rivalEntry];
        GivePage(entries, ownEntry, OnePage);
        string expectedPosition = FortiethPosition.ToString(CultureInfo.CurrentCulture);

        await _viewModel.Open();

        Assert.Equal(expectedPosition, _viewModel.OwnRow.PositionText);
    }

    [Fact]
    public async Task Open_SecondOfThreePages_ShowsPageText()
    {
        GiveOwnRowPage(SecondPageIndex, ThreePages);
        string expectedPageText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.LeaderboardPageFormat,
            SecondPageNumber,
            ThreePages);

        await _viewModel.Open();

        Assert.Equal(expectedPageText, _viewModel.PageText);
    }

    [Fact]
    public async Task Open_FirstOfThreePages_CannotGoToPreviousPage()
    {
        GiveFirstOfThreePages();

        await _viewModel.Open();

        Assert.False(_viewModel.CanGoToPreviousPage);
    }

    [Fact]
    public async Task Open_FirstOfThreePages_CanGoToNextPage()
    {
        GiveFirstOfThreePages();

        await _viewModel.Open();

        Assert.True(_viewModel.CanGoToNextPage);
    }

    [Fact]
    public async Task Open_LastPage_CannotGoToNextPage()
    {
        GiveOwnRowPage(LastPageIndex, ThreePages);

        await _viewModel.Open();

        Assert.False(_viewModel.CanGoToNextPage);
    }

    [Fact]
    public async Task GoToNextPage_FirstPage_RequestsSecondPage()
    {
        await OpenFirstOfThreePages();
        var expectedSelection = new RankingSelection(RankingGameMode.Classic, RankingScope.Global, SecondPageIndex);

        await _viewModel.GoToNextPage();

        RankingSelection requestedSelection = _leaderboardClient.Selections[1];
        Assert.Equal(expectedSelection, requestedSelection);
    }

    [Fact]
    public async Task GoToNextPage_LastPage_SendsNoRequest()
    {
        GiveOwnRowPage(LastPageIndex, ThreePages);
        await _viewModel.Open();

        await _viewModel.GoToNextPage();

        Assert.Single(_leaderboardClient.Selections);
    }

    [Fact]
    public async Task GoToPreviousPage_SecondPage_RequestsFirstPage()
    {
        GiveOwnRowPage(SecondPageIndex, ThreePages);
        await _viewModel.Open();

        await _viewModel.GoToPreviousPage();

        RankingSelection requestedSelection = _leaderboardClient.Selections[1];
        Assert.Equal(_classicGlobalFirstPage, requestedSelection);
    }

    [Fact]
    public async Task SelectScope_Friends_RequestsFriendsFirstPage()
    {
        await _viewModel.SelectScope(RankingScope.Friends);

        RankingSelection requestedSelection = _leaderboardClient.Selections[0];
        Assert.Equal(_classicFriendsFirstPage, requestedSelection);
    }

    [Fact]
    public async Task SelectScope_FriendsWithOnlyOwnRow_HasNoQualifiedFriends()
    {
        GiveOwnRowPage(FirstPageIndex, OnePage);

        await _viewModel.SelectScope(RankingScope.Friends);

        Assert.True(_viewModel.HasNoQualifiedFriends);
    }

    [Fact]
    public async Task SelectScope_FriendsWithRival_HasQualifiedFriends()
    {
        GiveFirstOfThreePages();

        await _viewModel.SelectScope(RankingScope.Friends);

        Assert.False(_viewModel.HasNoQualifiedFriends);
    }

    [Fact]
    public async Task SelectScope_AfterSearch_HidesSearch()
    {
        await SearchForRival();

        await _viewModel.SelectScope(RankingScope.Friends);

        Assert.False(_viewModel.IsSearchShown);
    }

    [Fact]
    public async Task SelectGameMode_ServerErrorAfterNoQualifiedFriends_HidesNoQualifiedFriends()
    {
        GiveOwnRowPage(FirstPageIndex, OnePage);
        await _viewModel.SelectScope(RankingScope.Friends);
        _leaderboardClient.PageFailure = new ServerErrorException();

        await _viewModel.SelectGameMode(RankingGameMode.Quick);

        Assert.False(_viewModel.HasNoQualifiedFriends);
    }

    [Fact]
    public async Task SelectScope_ConnectionLost_KeepsShownScope()
    {
        await OpenFirstOfThreePages();
        _leaderboardClient.PageFailure = new ConnectionLostException();

        await _viewModel.SelectScope(RankingScope.Friends);

        Assert.True(_viewModel.IsGlobalScope);
    }

    [Fact]
    public async Task SelectScope_WhileLoading_SendsOneRequest()
    {
        _leaderboardClient.DuringPageRequest = SelectFriendsScope;

        await _viewModel.Open();

        Assert.Single(_leaderboardClient.Selections);
    }

    [Fact]
    public async Task SelectGameMode_Quick_RequestsQuickFirstPage()
    {
        var expectedSelection = new RankingSelection(RankingGameMode.Quick, RankingScope.Global, FirstPageIndex);

        await _viewModel.SelectGameMode(RankingGameMode.Quick);

        RankingSelection requestedSelection = _leaderboardClient.Selections[0];
        Assert.Equal(expectedSelection, requestedSelection);
    }

    [Fact]
    public async Task SelectGameMode_AfterSearch_HidesSearch()
    {
        await SearchForRival();

        await _viewModel.SelectGameMode(RankingGameMode.Quick);

        Assert.False(_viewModel.IsSearchShown);
    }

    [Fact]
    public async Task Open_ServerError_ShowsLoadFailure()
    {
        _leaderboardClient.PageFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_ServerError_IsIdleAgain()
    {
        _leaderboardClient.PageFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.True(_viewModel.IsIdle);
    }

    [Fact]
    public async Task Open_GameModeUnavailable_ShowsLoadFailure()
    {
        var cause = new InvalidOperationException();
        _leaderboardClient.PageFailure = new RankingRejectedException(RankingRejection.GameModeUnavailable, cause);

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Open_ConnectionLostWithoutPage_ShowsLoadFailure()
    {
        _leaderboardClient.PageFailure = new ConnectionLostException();

        await _viewModel.Open();

        Assert.True(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Reload_AfterLoadFailure_HidesLoadFailure()
    {
        _leaderboardClient.PageFailure = new ServerErrorException();
        await _viewModel.Open();
        _leaderboardClient.PageFailure = null;

        await _viewModel.Reload();

        Assert.False(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Reload_AfterFailedFirstScopeChange_RetriesRequestedScope()
    {
        _leaderboardClient.PageFailure = new ServerErrorException();
        await _viewModel.SelectScope(RankingScope.Friends);
        _leaderboardClient.PageFailure = null;

        await _viewModel.Reload();

        RankingSelection lastSelection = _leaderboardClient.Selections[^1];
        Assert.Equal(_classicFriendsFirstPage, lastSelection);
    }

    [Fact]
    public async Task Reload_ConnectionLostWithPage_ShowsConnectionLoss()
    {
        await OpenFirstOfThreePages();
        _leaderboardClient.PageFailure = new ConnectionLostException();

        await _viewModel.Reload();

        Assert.True(_viewModel.IsConnectionLost);
    }

    [Fact]
    public async Task Reload_ServerUnreachableWithPage_KeepsRows()
    {
        await OpenFirstOfThreePages();
        _leaderboardClient.PageFailure = new ServerUnreachableException();

        await _viewModel.Reload();

        IEnumerable<string> nicknames = _viewModel.Rows.Select(row => row.Nickname);
        Assert.Equal(_ownRivalAndThirdNicknames, nicknames);
    }

    [Fact]
    public async Task ReloadAfterReconnection_ConnectionLost_RequestsPageAgain()
    {
        await LoseConnectionAfterFirstPage();

        await _viewModel.ReloadAfterReconnection();

        Assert.Equal(ThreeRequests, _leaderboardClient.Selections.Count);
    }

    [Fact]
    public async Task ReloadAfterReconnection_ConnectionLost_HidesConnectionLoss()
    {
        await LoseConnectionAfterFirstPage();

        await _viewModel.ReloadAfterReconnection();

        Assert.False(_viewModel.IsConnectionLost);
    }

    [Fact]
    public async Task ReloadAfterReconnection_AfterFailedScopeChange_ReloadsShownSelection()
    {
        await OpenFirstOfThreePages();
        _leaderboardClient.PageFailure = new ConnectionLostException();
        await _viewModel.SelectScope(RankingScope.Friends);
        _leaderboardClient.PageFailure = null;

        await _viewModel.ReloadAfterReconnection();

        RankingSelection lastSelection = _leaderboardClient.Selections[^1];
        Assert.Equal(_classicGlobalFirstPage, lastSelection);
    }

    [Fact]
    public async Task ReloadAfterReconnection_NoConnectionLoss_DoesNotRequestAgain()
    {
        await _viewModel.Open();

        await _viewModel.ReloadAfterReconnection();

        Assert.Single(_leaderboardClient.Selections);
    }

    [Fact]
    public async Task ReloadAfterReconnection_Closed_DoesNotRequestAgain()
    {
        await LoseConnectionAfterFirstPage();
        _viewModel.Close();

        await _viewModel.ReloadAfterReconnection();

        Assert.Equal(TwoRequests, _leaderboardClient.Selections.Count);
    }

    [Fact]
    public async Task Open_InvalidSession_RaisesSessionExpired()
    {
        _viewModel.SessionExpired += HandleSessionExpired;
        _leaderboardClient.PageFailure = new InvalidSessionException();

        await _viewModel.Open();

        Assert.Equal(OneExpiry, _sessionExpiryCount);
    }

    [Fact]
    public async Task Search_PaddedText_SendsTrimmedText()
    {
        _viewModel.SearchText = PaddedSearchText;
        var expectedSearchTerm = new RankingSearchTerm(RankingGameMode.Classic, SearchText);

        await _viewModel.Search();

        RankingSearchTerm sentSearchTerm = _leaderboardClient.SearchTerms[0];
        Assert.Equal(expectedSearchTerm, sentSearchTerm);
    }

    [Fact]
    public async Task Search_QuickModeShown_SendsQuickMode()
    {
        await _viewModel.SelectGameMode(RankingGameMode.Quick);
        _viewModel.SearchText = SearchText;
        var expectedSearchTerm = new RankingSearchTerm(RankingGameMode.Quick, SearchText);

        await _viewModel.Search();

        RankingSearchTerm sentSearchTerm = _leaderboardClient.SearchTerms[0];
        Assert.Equal(expectedSearchTerm, sentSearchTerm);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public async Task Search_EnglishOrSpanishText_SendsSameText(string text)
    {
        _viewModel.SearchText = text;

        await _viewModel.Search();

        RankingSearchTerm sentSearchTerm = _leaderboardClient.SearchTerms[0];
        Assert.Equal(text, sentSearchTerm.Text);
    }

    [Fact]
    public async Task Search_FoundPlayer_ShowsFoundNickname()
    {
        GiveFoundRival();

        await _viewModel.Search();

        LeaderboardRowViewModel first = _viewModel.SearchResults[0];
        Assert.Equal(RivalNickname, first.Nickname);
    }

    [Fact]
    public async Task Search_FoundPlayer_HasSearchResults()
    {
        GiveFoundRival();

        await _viewModel.Search();

        Assert.False(_viewModel.HasNoSearchResults);
    }

    [Fact]
    public async Task Search_NoPlayerFound_ShowsNoResultsText()
    {
        _viewModel.SearchText = SearchText;
        string expectedText = string.Format(CultureInfo.CurrentCulture, Strings.LeaderboardNoResultsFormat, SearchText);

        await _viewModel.Search();

        Assert.Equal(expectedText, _viewModel.NoSearchResultsText);
    }

    [Fact]
    public async Task Search_BlankText_SendsNothing()
    {
        _viewModel.SearchText = BlankText;

        await _viewModel.Search();

        Assert.Empty(_leaderboardClient.SearchTerms);
    }

    [Fact]
    public async Task Search_ServerError_ShowsSearchFailure()
    {
        _viewModel.SearchText = SearchText;
        _leaderboardClient.SearchFailure = new ServerErrorException();

        await _viewModel.Search();

        Assert.True(_viewModel.HasSearchFailed);
    }

    [Fact]
    public async Task Search_ServerErrorWithPage_HasNoLoadFailure()
    {
        await OpenFirstOfThreePages();
        _viewModel.SearchText = SearchText;
        _leaderboardClient.SearchFailure = new ServerErrorException();

        await _viewModel.Search();

        Assert.False(_viewModel.HasLoadFailed);
    }

    [Fact]
    public async Task Search_FoundPlayer_HidesRanking()
    {
        GiveFoundRival();

        await _viewModel.Search();

        Assert.False(_viewModel.IsRankingShown);
    }

    [Fact]
    public async Task ClearSearch_AfterResults_ShowsRanking()
    {
        await SearchForRival();

        _viewModel.ClearSearch();

        Assert.True(_viewModel.IsRankingShown);
    }

    [Fact]
    public async Task ClearSearch_AfterResults_HidesSearch()
    {
        await SearchForRival();

        _viewModel.ClearSearch();

        Assert.False(_viewModel.IsSearchShown);
    }

    private void GiveFirstOfThreePages()
    {
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateQualified(OwnNickname, FirstPosition);
        RankingEntry rivalEntry = RankingEntrySampleFactory.CreateQualified(RivalNickname, SecondPosition);
        RankingEntry thirdEntry = RankingEntrySampleFactory.CreateQualified(ThirdNickname, ThirdPosition);
        RankingEntry[] entries = [ownEntry, rivalEntry, thirdEntry];
        var paging = new RankingPaging(FirstPageIndex, ThreePages);
        _leaderboardClient.ReturnedPage = new RankingPage(entries, paging, ownEntry);
    }

    private void GiveRivalWithPhoto()
    {
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateQualified(OwnNickname, FirstPosition);
        RankingEntry rivalEntry = RankingEntrySampleFactory.CreateQualified(RivalNickname, _avatarWithPhoto, SecondPosition);
        GivePage([ownEntry, rivalEntry], ownEntry, OnePage);
        _profileClient.StoredPhoto = _photo;
    }

    private void GivePage(RankingEntry[] entries, RankingEntry ownEntry, int pageCount)
    {
        var paging = new RankingPaging(FirstPageIndex, pageCount);
        _leaderboardClient.ReturnedPage = new RankingPage(entries, paging, ownEntry);
    }

    private void GiveOwnRowPage(int pageIndex, int pageCount)
    {
        RankingEntry ownEntry = RankingEntrySampleFactory.CreateQualified(OwnNickname, FirstPosition);
        RankingEntry[] entries = [ownEntry];
        var paging = new RankingPaging(pageIndex, pageCount);
        _leaderboardClient.ReturnedPage = new RankingPage(entries, paging, ownEntry);
    }

    private async Task OpenFirstOfThreePages()
    {
        GiveFirstOfThreePages();
        await _viewModel.Open();
    }

    private Task SelectFriendsScope()
    {
        return _viewModel.SelectScope(RankingScope.Friends);
    }

    private async Task SearchForRival()
    {
        GiveFoundRival();
        await _viewModel.Search();
    }

    private void GiveFoundRival()
    {
        RankingEntry rivalEntry = RankingEntrySampleFactory.CreateUnqualified(RivalNickname, TwoMatchesPlayed);
        _leaderboardClient.FoundEntries = [rivalEntry];
        _viewModel.SearchText = SearchText;
    }

    private async Task LoseConnectionAfterFirstPage()
    {
        await OpenFirstOfThreePages();
        _leaderboardClient.PageFailure = new ConnectionLostException();
        await _viewModel.Reload();
        _leaderboardClient.PageFailure = null;
    }

    private void HandleSessionExpired(object? sender, EventArgs e)
    {
        _sessionExpiryCount++;
    }
}
