using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Profiles;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestPlayerCardViewModel : IDisposable
{
    private const string SessionToken = "session-token";
    private const string Nickname = "luis_quo";
    private const string PreferredLanguage = "es-MX";
    private const string YouTubeLink = "https://www.youtube.com/@luisquo";
    private const string TwitchLink = "https://twitch.tv/luisquo";
    private const string YouTubeHandle = "@luisquo";
    private const string YouTubeProfileAddress = "https://youtube.com/@luisquo";
    private const string UnlistedLink = "https://www.luisquo.example.com/canal";
    private const string UnlistedHost = "luisquo.example.com";
    private const string LongNameLink = "https://www.twitch.tv/el_canal_con_un_nombre_larguisimo";
    private const string CutLongName = "el_canal_con_un_nombr...";
    private const string LongestNameThatFitsLink = "https://www.twitch.tv/un_canal_de_24_letras_ok";
    private const string LongestNameThatFits = "un_canal_de_24_letras_ok";
    private const string EndDateFormat = "d MMM yyyy";
    private const byte ChosenIconId = 19;
    private const short ClassicElo = 1016;
    private const short QuickElo = 1000;
    private const int PlayedMatches = 3;
    private const int WonMatches = 2;
    private const int RoundedWinPercentage = 67;
    private const int NoMatches = 0;
    private const int ClassicTile = 0;
    private const int FourPlayersTile = 1;
    private const int QuickTile = 2;
    private const int FirstChip = 0;
    private const int SecondChip = 1;
    private const string OtherNickname = "pedro_peon";
    private const string OtherFriendCode = "PDR7WX";
    private const string UnrelatedNickname = "luis_quo";
    private const byte EditedIconId = 5;
    private const int OneRequest = 1;
    private const int TwoRequests = 2;
    private const int ViewerWins = 3;
    private const int ShownPlayerWins = 1;
    private const int Draws = 2;
    private const int FirstRow = 0;
    private const int SecondRow = 1;

    private static readonly DateTime _endedAt = new(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAfterMidnight = new(2026, 11, 28, 1, 0, 0, DateTimeKind.Utc);
    private static readonly byte[] _photo = [1, 2, 3];
    private static readonly byte[] _anotherPhoto = [4, 5];
    private static readonly TimeSpan _reloadTimeout = TimeSpan.FromSeconds(10);

    private readonly FakeProfileClient _profiles = new();
    private readonly IWebBrowser _webBrowser = Substitute.For<IWebBrowser>();
    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly ProfileEditViewModel _profileEdit;
    private readonly PlayerCardViewModel _viewModel;
    private readonly List<string?> _changedProperties = [];

    public TestPlayerCardViewModel()
    {
        var session = new LoggedInSession(SessionToken, Nickname, PreferredLanguage);
        _profileEdit = new ProfileEditViewModel(
            session,
            _profiles,
            new FakePhotoDropSource(),
            new FakePhotoPreparer(),
            TimeProvider.System);
        var actions = new PlayerCardActionsViewModel(
            session,
            _friends,
            new FakeFriendDirectory(),
            TimeProvider.System);
        var linkDialog = new OpenLinkDialogViewModel(_webBrowser);
        _viewModel = new PlayerCardViewModel(session, _profiles, _profileEdit, actions, linkDialog);
    }

    public void Dispose()
    {
        _profileEdit.Dispose();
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
    public async Task Open_ListedLink_ShowsTheAccountName()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(YouTubeHandle, _viewModel.LinkChips[FirstChip].Text);
    }

    [Fact]
    public async Task Open_ListedLink_ShowsTheNetwork()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.Equal(SocialNetwork.YouTube, _viewModel.LinkChips[FirstChip].Network);
    }

    [Fact]
    public async Task Open_LongestAccountNameThatFits_ShowsItWhole()
    {
        GiveProfileWithLink(LongestNameThatFitsLink);

        await _viewModel.Open();

        Assert.Equal(LongestNameThatFits, _viewModel.LinkChips[FirstChip].Text);
    }

    [Fact]
    public async Task Open_LongAccountName_CutsItToTheChip()
    {
        GiveProfileWithLink(LongNameLink);

        await _viewModel.Open();

        Assert.Equal(CutLongName, _viewModel.LinkChips[FirstChip].Text);
    }

    [Fact]
    public async Task Open_UnlistedLink_ShowsTheHostWithoutWww()
    {
        GiveProfileWithLink(UnlistedLink);

        await _viewModel.Open();

        Assert.Equal(UnlistedHost, _viewModel.LinkChips[FirstChip].Text);
    }

    [Fact]
    public async Task Open_UnlistedLink_CannotBeOpened()
    {
        GiveProfileWithLink(UnlistedLink);

        await _viewModel.Open();

        Assert.False(_viewModel.LinkChips[FirstChip].CanOpen);
    }

    [Fact]
    public async Task AskToOpenLink_ListedLink_ShowsTheProfileAddress()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();

        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        Assert.Equal(YouTubeProfileAddress, _viewModel.LinkDialog.Address);
    }

    [Fact]
    public async Task AskToOpenLink_ListedLink_DoesNotOpenTheBrowserYet()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();

        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        _webBrowser.DidNotReceiveWithAnyArgs().Open(default!);
    }

    [Fact]
    public async Task AskToOpenLink_UnlistedLink_DoesNotOpenTheDialog()
    {
        GiveProfileWithLink(UnlistedLink);
        await _viewModel.Open();

        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        Assert.False(_viewModel.LinkDialog.IsOpen);
    }

    [Fact]
    public async Task ConfirmLink_Confirmed_OpensTheAddressInTheBrowser()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        _viewModel.LinkDialog.Confirm();

        _webBrowser.Received(1).Open(Arg.Is<SocialProfileLink>(link => link.Address == YouTubeProfileAddress));
    }

    [Fact]
    public async Task ConfirmLink_Confirmed_ClosesTheDialog()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        _viewModel.LinkDialog.Confirm();

        Assert.False(_viewModel.LinkDialog.IsOpen);
    }

    [Fact]
    public async Task ConfirmLink_BrowserFails_SaysItCouldNotOpen()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);
        _webBrowser.WhenForAnyArgs(browser => browser.Open(default!)).Throw(new Win32Exception());

        _viewModel.LinkDialog.Confirm();

        Assert.Equal(Strings.PlayerCardOpenLinkFailed, _viewModel.LinkDialog.ErrorText);
    }

    [Fact]
    public async Task AskToOpenLink_AfterTheBrowserFailed_RemovesTheEarlierError()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _webBrowser.WhenForAnyArgs(browser => browser.Open(default!)).Throw(new Win32Exception());
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);
        _viewModel.LinkDialog.Confirm();

        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        Assert.Empty(_viewModel.LinkDialog.ErrorText);
    }

    [Fact]
    public async Task Close_LinkDialogOpen_ClosesTheDialog()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);

        _viewModel.Close();

        Assert.False(_viewModel.LinkDialog.IsOpen);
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
    public async Task EditProfile_SavedFromTheOwnCard_SaysSo()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        await _viewModel.EditProfile();
        _profileEdit.SelectIcon(EditedIconId);

        await _profileEdit.Save();

        Assert.Equal(Strings.ProfileEditSaved, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task ProfileSaved_ClosedCard_ShowsNoNotice()
    {
        await _profileEdit.Open();
        _profileEdit.SelectIcon(EditedIconId);

        await _profileEdit.Save();

        Assert.False(_viewModel.HasNotice);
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
        _viewModel.SessionEnded += (_, _) => isSessionEnded = true;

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

    [Theory]
    [InlineData(RankingGameMode.Classic)]
    [InlineData(RankingGameMode.Quick)]
    public async Task OpenFor_ViewerWonBetweenTwo_SaysTheyWon(RankingGameMode gameMode)
    {
        GiveOtherProfile([new SharedMatch(gameMode, EndedMatchReason.Goal, _endedAt, SharedMatchResult.ViewerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchViewerWon, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task Reload_SharedMatchesGoneMeanwhile_HidesTheEarlierRows()
    {
        GiveOtherProfile([CreateSharedMatch(SharedMatchResult.ViewerWon)]);
        await _viewModel.OpenFor(OtherNickname);
        GiveOtherProfile([]);

        await _viewModel.Reload();

        Assert.False(_viewModel.SharedMatchRows[FirstRow].IsShown);
    }

    [Fact]
    public async Task Reload_LinkRemovedMeanwhile_HidesItsChip()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        GiveProfileWithLink(YouTubeLink);

        await _viewModel.Reload();

        Assert.False(_viewModel.LinkChips[SecondChip].IsShown);
    }

    [Fact]
    public async Task Reload_ProfileWithoutModes_HidesTheEarlierTiles()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        GiveOtherProfile([]);

        await _viewModel.Reload();

        Assert.False(_viewModel.ModeTiles[ClassicTile].IsShown);
    }

    [Fact]
    public async Task OpenFor_MatchEndedNearMidnight_ShowsTheLocalDate()
    {
        var match = new SharedMatch(
            RankingGameMode.Classic,
            EndedMatchReason.Goal,
            _endedAfterMidnight,
            SharedMatchResult.ViewerWon);
        GiveOtherProfile([match]);

        await _viewModel.OpenFor(OtherNickname);

        DateTime localEndedAt = _endedAfterMidnight.ToLocalTime();
        string expectedDate = localEndedAt.ToString(EndDateFormat, CultureInfo.CurrentCulture);
        Assert.Contains(expectedDate, _viewModel.SharedMatchRows[FirstRow].DetailText);
    }

    [Fact]
    public async Task OpenFor_DrawBetweenTwo_SaysItWasADraw()
    {
        GiveOtherProfile([CreateSharedMatch(SharedMatchResult.Draw)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchDraw, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task OpenFor_DrawAmongFour_SaysItWasADraw()
    {
        GiveOtherProfile([CreateFourPlayerMatch(SharedMatchResult.Draw)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchDraw, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task OpenFor_ShownPlayerWon_SaysTheViewerLost()
    {
        GiveOtherProfile([CreateSharedMatch(SharedMatchResult.ShownPlayerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchViewerLost, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task OpenFor_ViewerPlacedHigherAmongFour_DoesNotSayTheyWon()
    {
        GiveOtherProfile([CreateFourPlayerMatch(SharedMatchResult.ViewerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchPlacedHigher, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Fact]
    public async Task OpenFor_ViewerPlacedLowerAmongFour_SaysSo()
    {
        GiveOtherProfile([CreateFourPlayerMatch(SharedMatchResult.ShownPlayerWon)]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardSharedMatchPlacedLower, _viewModel.SharedMatchRows[FirstRow].ResultText);
    }

    [Theory]
    [InlineData("Capitan_Bastion_01", false)]
    [InlineData("Capitan_Bastion_2026", false)]
    [InlineData("Capitan_Bastion_20261", true)]
    public async Task OpenFor_NicknameLength_DecidesTheSmallerLetter(string nickname, bool isLong)
    {
        GiveProfileWithPhoto(nickname);

        await _viewModel.OpenFor(nickname);

        Assert.Equal(isLong, _viewModel.IsNicknameLong);
    }

    [Theory]
    [InlineData("Capitan_Bastion_2026", true)]
    [InlineData("Capitan_Bastion_20261", false)]
    public async Task OpenFor_NicknameLength_DecidesTheUsualLetter(string nickname, bool isShort)
    {
        GiveProfileWithPhoto(nickname);

        await _viewModel.OpenFor(nickname);

        Assert.Equal(isShort, _viewModel.IsNicknameShort);
    }

    [Theory]
    [InlineData(nameof(PlayerCardViewModel.IsNicknameLong))]
    [InlineData(nameof(PlayerCardViewModel.IsNicknameShort))]
    public async Task OpenFor_AnotherNickname_AnnouncesItsLetter(string expectedProperty)
    {
        GiveProfileWithPhoto(OtherNickname);
        _viewModel.PropertyChanged += RecordChange;

        await _viewModel.OpenFor(OtherNickname);

        Assert.Contains(expectedProperty, _changedProperties);
    }

    [Fact]
    public async Task OpenFor_OtherPlayer_ShowsTheActions()
    {
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.True(_viewModel.Actions.AreShown);
    }

    [Fact]
    public async Task RequestChallenge_ShownFriend_ClosesTheCard()
    {
        GiveOtherProfile([], FriendRelationship.AlreadyFriends);
        await _viewModel.OpenFor(OtherNickname);

        _viewModel.Actions.RequestChallenge();

        Assert.False(_viewModel.IsOpen);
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
    public async Task OpenFor_NextPlayerFailsToLoad_HidesTheLinksOfThePreviousOne()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.Close();
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.AreLinksShown);
    }

    [Fact]
    public async Task OpenFor_LoadFails_OffersToRetry()
    {
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(OtherNickname);

        Assert.True(_viewModel.CanRetry);
    }

    [Fact]
    public async Task OpenFor_PlayerNotFound_SaysTheProfileIsNotAvailable()
    {
        GivePlayerNotFound();

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(Strings.PlayerCardPlayerNotFound, _viewModel.NoticeMessage);
    }

    [Fact]
    public async Task OpenFor_PlayerNotFound_DoesNotOfferToRetry()
    {
        GivePlayerNotFound();

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.CanRetry);
    }

    [Fact]
    public async Task Reload_AfterAFailure_ShowsTheProfile()
    {
        _profiles.ProfileFailure = new ServerErrorException();
        await _viewModel.OpenFor(OtherNickname);
        _profiles.ProfileFailure = null;

        await _viewModel.Reload();

        Assert.True(_viewModel.IsLoaded);
    }

    [Fact]
    public async Task Reload_AfterAFailure_StopsOfferingToRetry()
    {
        _profiles.ProfileFailure = new ServerErrorException();
        await _viewModel.OpenFor(OtherNickname);
        _profiles.ProfileFailure = null;

        await _viewModel.Reload();

        Assert.False(_viewModel.CanRetry);
    }

    [Fact]
    public async Task Reload_LoadFails_KeepsTheLoadedProfile()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.Reload();

        Assert.True(_viewModel.IsLoaded);
    }

    [Fact]
    public async Task Reload_PlayerNoLongerAvailable_HidesTheLoadedProfile()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);
        GivePlayerNotFound();

        await _viewModel.Reload();

        Assert.False(_viewModel.IsLoaded);
    }

    [Fact]
    public async Task Reload_PlayerNoLongerAvailable_HidesTheActions()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);
        GivePlayerNotFound();

        await _viewModel.Reload();

        Assert.False(_viewModel.Actions.AreShown);
    }

    [Fact]
    public async Task Reload_PlayerNoLongerAvailable_ClosesTheLinkDialog()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);
        GivePlayerNotFound();

        await _viewModel.Reload();

        Assert.False(_viewModel.LinkDialog.IsOpen);
    }

    [Fact]
    public async Task AcceptRequest_RequestGone_AsksForTheProfileAgain()
    {
        var rejected = new FriendshipRejectedException(
            FriendshipRejection.RequestNotFound,
            new InvalidOperationException());
        _friends.WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!)).Throw(rejected);
        GiveOtherProfile([], FriendRelationship.RequestReceived);
        await _viewModel.OpenFor(OtherNickname);
        _profiles.HeldNickname = OtherNickname;

        await _viewModel.Actions.AcceptRequest();
        bool hasReloaded = await _profiles.HeldCallStarted.WaitAsync(
            _reloadTimeout,
            TestContext.Current.CancellationToken);
        _profiles.HeldCallRelease.Release();

        Assert.True(hasReloaded);
    }

    [Fact]
    public async Task OpenFor_EarlierLoadFailsLate_ShowsNoFailure()
    {
        GiveOtherProfile([]);
        _profiles.HeldNickname = OtherNickname;
        Task firstOpening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        await _viewModel.OpenFor(Nickname);
        _profiles.LateProfileFailure = new ServerErrorException();

        _profiles.HeldCallRelease.Release();
        await firstOpening;

        Assert.False(_viewModel.HasNotice);
    }

    [Fact]
    public async Task OpenFor_EarlierPlayerTurnsOutUnavailable_KeepsTheLoadedProfile()
    {
        GiveOtherProfile([]);
        _profiles.HeldNickname = OtherNickname;
        Task firstOpening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        await _viewModel.OpenFor(Nickname);
        _profiles.LateProfileFailure = CreateNotFound();

        _profiles.HeldCallRelease.Release();
        await firstOpening;

        Assert.True(_viewModel.IsLoaded);
    }

    [Fact]
    public async Task OpenFor_WhileLoading_SaysItIsLoading()
    {
        _profiles.HeldNickname = OtherNickname;

        Task opening = _viewModel.OpenFor(OtherNickname);
        bool isWaiting = _viewModel.IsWaitingForProfile;
        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.True(isWaiting);
    }

    [Fact]
    public async Task OpenFor_NextPlayerFailsToLoad_HidesTheIconOfThePreviousOne()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(OtherNickname);

        Assert.Equal(ProfilePolicy.FirstIconId, _viewModel.IconId);
    }

    [Fact]
    public async Task OpenFor_NextPlayerFailsToLoad_HidesThePhotoOfThePreviousOne()
    {
        _profiles.StoredPhoto = _photo;
        GiveProfileWithPhoto(OtherNickname);
        await _viewModel.OpenFor(OtherNickname);
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(Nickname);

        Assert.Empty(_viewModel.PhotoBytes);
    }

    [Fact]
    public async Task OpenFor_PreviousPhotoArrivesLate_KeepsTheShownPhoto()
    {
        _profiles.StoredPhoto = _photo;
        GiveProfileWithPhoto(OtherNickname);
        _profiles.IsPhotoHeld = true;
        Task firstOpening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        _profiles.IsPhotoHeld = false;
        _profiles.StoredPhoto = _anotherPhoto;
        await _viewModel.OpenFor(Nickname);

        _profiles.HeldCallRelease.Release();
        await firstOpening;

        Assert.Equal(_anotherPhoto, _viewModel.PhotoBytes);
    }

    [Fact]
    public async Task OpenFor_WhileLoading_ShowsTheNicknameAskedFor()
    {
        _profiles.HeldNickname = OtherNickname;

        Task opening = _viewModel.OpenFor(OtherNickname);
        string shownNickname = _viewModel.Nickname;
        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.Equal(OtherNickname, shownNickname);
    }

    [Fact]
    public async Task AddFriend_SessionEnded_ClosesTheCard()
    {
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);

        await _viewModel.Actions.AddFriend();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task Open_PlayerWithLinks_ShowsTheLinks()
    {
        GiveRegisteredProfile();

        await _viewModel.Open();

        Assert.True(_viewModel.AreLinksShown);
    }

    [Fact]
    public async Task OpenFor_PlayerWithoutLinks_HidesTheEarlierLinks()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        GiveOtherProfile([]);

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.AreLinksShown);
    }

    [Fact]
    public async Task OpenFor_LoadFails_StopsSayingItIsLoading()
    {
        _profiles.ProfileFailure = new ServerErrorException();

        await _viewModel.OpenFor(OtherNickname);

        Assert.False(_viewModel.IsWaitingForProfile);
    }

    [Fact]
    public async Task Reload_SessionEnded_ClosesTheCard()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _profiles.ProfileFailure = new InvalidSessionException();

        await _viewModel.Reload();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public async Task ProfileSaved_ClosedCard_AsksForNothing()
    {
        _profiles.HeldNickname = Nickname;
        await _profileEdit.Open();
        _profileEdit.SelectIcon(EditedIconId);

        await _profileEdit.Save();

        Assert.False(_viewModel.IsWaitingForProfile);
    }

    [Fact]
    public async Task Reload_SessionEnded_ClosesTheLinkDialog()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        _viewModel.LinkDialog.Ask(_viewModel.LinkChips[FirstChip]);
        _profiles.ProfileFailure = new InvalidSessionException();

        await _viewModel.Reload();

        Assert.False(_viewModel.LinkDialog.IsOpen);
    }

    [Fact]
    public async Task EditProfile_CardOfAnotherPlayer_DoesNotOpenTheEditor()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);

        await _viewModel.EditProfile();

        Assert.False(_profileEdit.IsOpen);
    }

    [Fact]
    public async Task EditProfile_Saved_LoadsTheOwnCardAgain()
    {
        GiveRegisteredProfile();
        await _viewModel.Open();
        await _viewModel.EditProfile();
        _profileEdit.SelectIcon(EditedIconId);
        _profiles.HeldNickname = Nickname;

        await _profileEdit.Save();
        bool hasReloaded = await _profiles.HeldCallStarted.WaitAsync(
            _reloadTimeout,
            TestContext.Current.CancellationToken);
        _profiles.HeldCallRelease.Release();

        Assert.True(hasReloaded);
    }

    [Fact]
    public async Task ReloadIfShowing_ShownPlayer_AsksForTheProfileAgain()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);

        await _viewModel.ReloadIfShowing(OtherNickname);

        Assert.Equal(TwoRequests, _profiles.ProfileRequestCount);
    }

    [Fact]
    public async Task ReloadIfShowing_AnotherPlayer_AsksForNothing()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);

        await _viewModel.ReloadIfShowing(UnrelatedNickname);

        Assert.Equal(OneRequest, _profiles.ProfileRequestCount);
    }

    [Fact]
    public async Task ReloadIfShowing_ClosedCard_AsksForNothing()
    {
        GiveOtherProfile([]);
        await _viewModel.OpenFor(OtherNickname);
        _viewModel.Close();

        await _viewModel.ReloadIfShowing(OtherNickname);

        Assert.Equal(OneRequest, _profiles.ProfileRequestCount);
    }

    [Fact]
    public async Task ReloadIfShowing_FirstLoadPending_ShowsTheNewerRelationship()
    {
        GiveOtherProfile([], FriendRelationship.None);
        _profiles.HeldNickname = OtherNickname;
        Task opening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        _profiles.HeldNickname = string.Empty;
        GiveOtherProfile([], FriendRelationship.RequestReceived);

        await _viewModel.ReloadIfShowing(OtherNickname);
        _profiles.HeldCallRelease.Release();
        await opening;

        Assert.True(_viewModel.Actions.IsAcceptShown);
    }

    [Fact]
    public async Task Reload_RequestSentMeanwhile_KeepsTheRequestAsSent()
    {
        Task reloading = await StartHeldReload();
        _friends.SendFriendRequest(default!, default!).ReturnsForAnyArgs(FriendRequestOutcome.RequestSent);

        await _viewModel.Actions.AddFriend();
        _profiles.HeldCallRelease.Release();
        await reloading;

        Assert.True(_viewModel.Actions.IsRequestSent);
    }

    [Fact]
    public async Task Reload_RequestRejectedMeanwhile_KeepsTheReason()
    {
        Task reloading = await StartHeldReload();
        var rejected = new FriendshipRejectedException(
            FriendshipRejection.FriendLimitReached,
            new InvalidOperationException());
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(rejected);

        await _viewModel.Actions.AddFriend();
        _profiles.HeldCallRelease.Release();
        await reloading;

        Assert.True(_viewModel.Actions.HasError);
    }

    [Fact]
    public async Task OpenFor_PreviousPhotoFailsLate_KeepsTheShownPhoto()
    {
        _profiles.StoredPhoto = _photo;
        GiveProfileWithPhoto(OtherNickname);
        _profiles.IsPhotoHeld = true;
        Task firstOpening = _viewModel.OpenFor(OtherNickname);
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        _profiles.IsPhotoHeld = false;
        GiveProfileWithPhoto(Nickname);
        await _viewModel.OpenFor(Nickname);
        _profiles.PhotoFailure = new ServerErrorException();

        _profiles.HeldCallRelease.Release();
        await firstOpening;

        Assert.Equal(_photo, _viewModel.PhotoBytes);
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

    private async Task<Task> StartHeldReload()
    {
        GiveOtherProfile([], FriendRelationship.None);
        await _viewModel.OpenFor(OtherNickname);
        _profiles.HeldNickname = OtherNickname;
        Task reloading = _viewModel.Reload();
        await _profiles.HeldCallStarted.WaitAsync(TestContext.Current.CancellationToken);
        return reloading;
    }

    private void RecordChange(object? sender, PropertyChangedEventArgs e)
    {
        _changedProperties.Add(e.PropertyName);
    }

    private static SharedMatch CreateFourPlayerMatch(SharedMatchResult result)
    {
        return new SharedMatch(RankingGameMode.FourPlayers, EndedMatchReason.Goal, _endedAt, result);
    }

    private static SharedMatch CreateSharedMatch(SharedMatchResult result)
    {
        return new SharedMatch(RankingGameMode.Classic, EndedMatchReason.Goal, _endedAt, result);
    }

    private static ProfileRejectedException CreateNotFound()
    {
        var cause = new InvalidOperationException();
        return new ProfileRejectedException(ProfileRejection.PlayerNotFound, [], cause);
    }

    private void GivePlayerNotFound()
    {
        _profiles.ProfileFailure = CreateNotFound();
    }

    private void GiveProfileWithPhoto(string nickname)
    {
        var owner = new ProfileOwner(nickname, ChosenIconId, isGuest: false)
        {
            PhotoId = FakeProfileClient.DefaultPhotoId,
        };
        var showcase = new ProfileShowcase([], []);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.None);
    }

    private void GiveOtherProfile(SharedMatch[] sharedMatches)
    {
        GiveOtherProfile(sharedMatches, FriendRelationship.None);
    }

    private void GiveOtherProfile(SharedMatch[] sharedMatches, FriendRelationship relationship)
    {
        var owner = new ProfileOwner(OtherNickname, ChosenIconId, isGuest: false)
        {
            FriendCode = OtherFriendCode,
        };
        var showcase = new ProfileShowcase([], []);
        var score = new HeadToHead(ViewerWins, ShownPlayerWins, Draws);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, relationship)
        {
            SharedRecord = new SharedRecord(score, sharedMatches),
        };
    }

    private void GiveRegisteredProfile()
    {
        GiveProfileWithLinks([YouTubeLink, TwitchLink]);
    }

    private void GiveProfileWithLink(string link)
    {
        GiveProfileWithLinks([link]);
    }

    private void GiveProfileWithLinks(string[] links)
    {
        var owner = new ProfileOwner(Nickname, ChosenIconId, isGuest: false);
        var classicMatches = new MatchTally(PlayedMatches, WonMatches);
        var quickMatches = new MatchTally(NoMatches, NoMatches);
        ModeRecord[] modeRecords =
        [
            new(RankingGameMode.Classic, ClassicElo, classicMatches),
            new(RankingGameMode.Quick, QuickElo, quickMatches),
        ];
        var showcase = new ProfileShowcase(links, modeRecords);
        _profiles.ShownProfile = new PlayerProfile(owner, showcase, FriendRelationship.OwnAccount);
    }
}
