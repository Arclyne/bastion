using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestPlayerCardViewModel
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://twitch.tv/luisquo";
    private const string YouTubeHost = "youtube.com";
    private const byte ChosenIconId = 19;
    private const short ClassicElo = 1016;
    private const short QuickElo = 1000;
    private const int PlayedMatches = 3;
    private const int WonMatches = 2;
    private const int LostMatches = 1;
    private const int RoundedWinPercentage = 67;
    private const int NoMatches = 0;
    private const int ClassicTile = 0;
    private const int FourPlayersTile = 1;
    private const int QuickTile = 2;
    private const int FirstChip = 0;
    private const string OtherNickname = "pedro_peon";
    private const string OtherFriendCode = "PDR7WX";
    private const int ViewerWins = 3;
    private const int ShownPlayerWins = 1;
    private const int Draws = 2;
    private const int FirstRow = 0;
    private const int SecondRow = 1;

    private static readonly DateTime _endedAt = new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeProfileClient _profiles = new FakeProfileClient();
    private readonly PlayerCardViewModel _viewModel;

    public TestPlayerCardViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        var profileEdit = new ProfileEditViewModel(
            session,
            _profiles,
            new FakePhotoDropSource(),
            new FakePhotoPreparer());
        var actions = new PlayerCardActionsViewModel(session, new FakeFriendClient());
        _viewModel = new PlayerCardViewModel(session, _profiles, profileEdit, actions);
    }

    [Fact]
    public async Task Open_OwnCard_AsksForTheOwnNickname()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(Nickname, _profiles.RequestedNickname);
    }

    [Fact]
    public async Task Open_RegisteredPlayer_ShowsTheIcon()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(ChosenIconId, _viewModel.IconId);
    }

    [Fact]
    public async Task Open_RegisteredPlayer_ShowsTheRatingOfEachMode()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        string expectedEloText = ClassicElo.ToString(CultureInfo.CurrentCulture);
        Assert.Equal(expectedEloText, _viewModel.ModeTiles[ClassicTile].EloText);
    }

    [Fact]
    public async Task Open_ModeWithoutRecord_HidesItsTile()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.False(_viewModel.ModeTiles[FourPlayersTile].IsShown);
    }

    [Fact]
    public async Task Open_PlayedMatches_ShowsTheRoundedWinShare()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        string expectedSummary = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardMatchSummaryFormat,
            PlayedMatches,
            RoundedWinPercentage);
        Assert.Equal(expectedSummary, _viewModel.ModeTiles[ClassicTile].SummaryText);
    }

    [Fact]
    public async Task Open_NoMatchesInMode_SaysThereAreNone()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(Strings.PlayerCardNoMatches, _viewModel.ModeTiles[QuickTile].SummaryText);
    }

    [Fact]
    public async Task Open_SavedLinks_ShowsTheHostWithoutWww()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(YouTubeHost, _viewModel.LinkChips[FirstChip].Text);
    }

    [Fact]
    public async Task Open_RegisteredPlayer_LetsTheProfileBeEdited()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.True(_viewModel.CanEditProfile);
    }

    [Fact]
    public async Task Open_Guest_DoesNotLetTheProfileBeEdited()
    {
        var owner = new ProfileOwner(Nickname, ChosenIconId, isGuest: true);
        var showcase = new ProfileShowcase([], []);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.OwnAccount);

        await _viewModel.Open();

        Assert.False(_viewModel.CanEditProfile);
    }

    [Fact]
    public async Task Open_LoadFails_ShowsTheLoadFailure()
    {
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.Open();

        Assert.Equal(Strings.PlayerCardLoadFailure, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task Open_SessionEnded_RaisesSessionEnded()
    {
        _profiles.ProfileFailure = new InvalidSessionException();
        bool isSessionEnded = false;
        _viewModel.SessionEnded += (sender, e) => isSessionEnded = true;

        await _viewModel.Open();

        Assert.True(isSessionEnded);
    }

    [Fact]
    public async Task Close_OpenCard_ClosesIt()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();

        _viewModel.Close();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task OpenFor_OtherPlayer_AsksForThatNickname()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(OtherNickname, _profiles.RequestedNickname);
    }

    [Fact]
    public async Task OpenFor_OtherPlayer_HidesEditProfile()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.CanEditProfile);
    }

    [Fact]
    public async Task OpenFor_OtherPlayer_ShowsTheScore()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        string expectedScore = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardScoreFormat,
            ViewerWins,
            Draws,
            ShownPlayerWins,
            OtherNickname);
        Assert.Equal(expectedScore, _viewModel.ScoreText);
    }

    [Fact]
    public async Task OpenFor_NoSharedMatches_ShowsTheEmptyState()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.True(_viewModel.IsNoSharedMatchesShown);
    }

    [Fact]
    public async Task OpenFor_OneSharedMatch_HidesTheOtherRows()
    {
        GiveOtherProfile([CreateSharedMatch(SharedMatchResult.ViewerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.SharedMatchRows[SecondRow].IsShown);
    }

    [Fact]
    public async Task OpenFor_ShownPlayerWon_SaysWhoWon()
    {
        GiveOtherProfile([CreateSharedMatch(SharedMatchResult.ShownPlayerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        string expectedResult = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardSharedMatchShownWonFormat,
            OtherNickname);
        Assert.Equal(expectedResult, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task OpenFor_OtherPlayer_ShowsTheActions()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.True(_viewModel.Actions.AreShown);
    }

    [Fact]
    public async Task OpenFor_NextPlayerFailsToLoad_HidesTheActionsOfThePreviousOne()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);
        _viewModel.Close();
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(Nickname);

        Assert.False(_viewModel.Actions.AreShown);
    }

    [Fact]
    public async Task OpenFor_EarlierReplyArrivesLate_KeepsTheLaterPlayer()
    {
        GiveOtherProfile([]);
        _profiles.HeldNickname = OtherNickname;
        Task firstOpening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        GiveRegisteredProfile();
        await _viewModel.OpenFor(Nickname);

        _profiles.HeldCallRelease.Release();
        await firstOpening;

        Assert.Equal(Nickname, _viewModel.Nickname);
    }

    [Fact]
    public async Task Open_OwnCard_HidesTheSharedRecord()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.False(_viewModel.IsSharedRecordShown);
    }

    private static SharedMatch CreateSharedMatch(SharedMatchResult result)
    {
        return new SharedMatch(RankingGameMode.Classic, EndedMatchReason.Goal, _endedAt, result);
    }

    private void GiveOtherProfile(SharedMatch[] sharedMatches)
    {
        var owner = new ProfileOwner(OtherNickname, ChosenIconId, isGuest: false)
        {
            FriendCode = OtherFriendCode,
        };
        var showcase = new ProfileShowcase([], []);
        var score = new HeadToHead(ViewerWins, ShownPlayerWins, Draws);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.None)
        {
            SharedRecord = new SharedRecord(score, sharedMatches),
        };
    }

    private void GiveRegisteredProfile()
    {
        var owner = new ProfileOwner(Nickname, ChosenIconId, isGuest: false);
        var classicMatches = new MatchTally(PlayedMatches, WonMatches, LostMatches);
        var quickMatches = new MatchTally(NoMatches, NoMatches, NoMatches);
        ModeRecord[] modeRecords =
        [
            new ModeRecord(RankingGameMode.Classic, ClassicElo, classicMatches),
            new ModeRecord(RankingGameMode.Quick, QuickElo, quickMatches),
        ];
        var showcase = new ProfileShowcase([YouTubeLink, TwitchLink], modeRecords);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.OwnAccount);
    }
}
