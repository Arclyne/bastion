using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
using NSubstitute.ClearExtensions;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Profile;

public sealed class TestPlayerCardActionsViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string ShownNickname = "pedro_peon";
    private const string ShownFriendCode = "PDR7WX";
    private const string AnotherNickname = "luis_quo";
    private const string AnotherFriendCode = "LSQ4KM";
    private const byte IconId = 1;
    private const int NoChanges = 0;
    private const int OneChange = 1;
    private const int OneCall = 1;

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
    private static readonly PlayerTag _shownPlayer = new(ShownNickname, ShownFriendCode);

    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly FakeFriendDirectory _friendDirectory = new();
    private readonly PlayerCardActionsViewModel _actions;
    private bool _isChallengeRequested;
    private int _friendshipChangeCount;
    private bool _isReloadRequested;

    public TestPlayerCardActionsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _actions = new PlayerCardActionsViewModel(session, _friends, _friendDirectory, _timeProvider);
    }

    [Fact]
    public void Show_UnrelatedPlayer_OffersToAddAsFriend()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Assert.True(_actions.CanAddFriend);
    }

    [Fact]
    public void Show_UnrelatedGuest_DoesNotOfferToAddAsFriend()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: true));

        Assert.False(_actions.CanAddFriend);
    }

    [Fact]
    public void Show_OwnAccount_HidesTheActions()
    {
        _actions.Show(CreateProfile(FriendRelationship.OwnAccount, isGuest: false));

        Assert.False(_actions.AreShown);
    }

    [Fact]
    public async Task AddFriend_RequestSent_SendsItToTheShownPlayer()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        _friends.Received(1).SendFriendRequest(Arg.Any<string>(), ShownFriendCode);
    }

    [Fact]
    public async Task AddFriend_RequestSent_MarksTheRequestAsSent()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.True(_actions.IsRequestSent);
    }

    [Fact]
    public async Task AddFriend_TheyHadAskedFirst_MarksThemAsFriend()
    {
        _friends.SendFriendRequest(default!, default!).ReturnsForAnyArgs(FriendRequestOutcome.FriendshipStarted);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.True(_actions.IsFriend);
    }

    [Fact]
    public async Task AddFriend_RequestOnItsWay_KeepsTheButtonInItsPlace()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        bool isShown = _actions.IsAddFriendShown;
        serverAnswer.Set();
        await sending;

        Assert.True(isShown);
    }

    [Fact]
    public async Task AddFriend_RequestOnItsWay_DisablesTheButton()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        bool isEnabled = _actions.CanAddFriend;
        serverAnswer.Set();
        await sending;

        Assert.False(isEnabled);
    }

    [Fact]
    public async Task AddFriend_TwiceWhileSending_ContactsTheServerOnce()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task firstRequest = _actions.AddFriend();
        Task secondRequest = _actions.AddFriend();
        serverAnswer.Set();
        await Task.WhenAll(firstRequest, secondRequest);

        _friends.ReceivedWithAnyArgs(OneCall).SendFriendRequest(default!, default!);
    }

    [Fact]
    public async Task AddFriend_EarlierRequestEndsFirst_KeepsTheButtonDisabled()
    {
        using var firstAnswer = new ManualResetEventSlim();
        using var secondAnswer = new ManualResetEventSlim();
        _friends.SendFriendRequest(SessionToken, ShownFriendCode).Returns(_ => WaitForAnswer(firstAnswer));
        _friends.SendFriendRequest(SessionToken, AnotherFriendCode).Returns(_ => WaitForAnswer(secondAnswer));
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));
        Task firstRequest = _actions.AddFriend();
        ShowAnotherPlayer();
        Task secondRequest = _actions.AddFriend();

        firstAnswer.Set();
        await firstRequest;
        bool isEnabled = _actions.CanAddFriend;
        secondAnswer.Set();
        await secondRequest;

        Assert.False(isEnabled);
    }

    [Fact]
    public async Task AcceptRequest_TwiceWhileAccepting_ContactsTheServerOnce()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldAcceptanceUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        Task firstAcceptance = _actions.AcceptRequest();
        Task secondAcceptance = _actions.AcceptRequest();
        serverAnswer.Set();
        await Task.WhenAll(firstAcceptance, secondAcceptance);

        _friends.ReceivedWithAnyArgs(OneCall).AcceptFriendRequest(default!, default!);
    }

    [Fact]
    public async Task AcceptRequest_AcceptanceOnItsWay_DisablesTheButton()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldAcceptanceUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        Task accepting = _actions.AcceptRequest();
        bool isEnabled = _actions.CanAcceptRequest;
        serverAnswer.Set();
        await accepting;

        Assert.False(isEnabled);
    }

    [Fact]
    public async Task AddFriend_AnotherPlayerShownMeanwhile_LeavesTheirButtonEnabled()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        ShowAnotherPlayer();
        bool isEnabled = _actions.CanAddFriend;
        serverAnswer.Set();
        await sending;

        Assert.True(isEnabled);
    }

    [Fact]
    public async Task AddFriend_AnotherPlayerShownMeanwhile_DoesNotMarkThem()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        ShowAnotherPlayer();
        serverAnswer.Set();
        await sending;

        Assert.False(_actions.IsRequestSent);
    }

    [Fact]
    public async Task AddFriend_FailsWithAnotherPlayerShown_DoesNotShowThemTheError()
    {
        using var serverAnswer = new ManualResetEventSlim();
        _friends.SendFriendRequest(default!, default!)
            .ReturnsForAnyArgs(_ => throw WaitForFailure(serverAnswer));
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        ShowAnotherPlayer();
        serverAnswer.Set();
        await sending;

        Assert.False(_actions.HasError);
    }

    [Fact]
    public async Task AddFriend_ServerFails_ShowsTheFailure()
    {
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(new ServerErrorException());
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.Equal(Strings.PlayerCardActionFailure, _actions.ErrorText);
    }

    [Fact]
    public async Task AddFriend_SessionEnded_RaisesSessionEnded()
    {
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(new InvalidSessionException());
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));
        bool isRaised = false;
        _actions.SessionEnded += (_, _) => isRaised = true;

        await _actions.AddFriend();

        Assert.True(isRaised);
    }

    [Fact]
    public async Task AcceptRequest_RequestReceived_MarksThemAsFriend()
    {
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        await _actions.AcceptRequest();

        Assert.True(_actions.IsFriend);
    }

    [Fact]
    public void RequestChallenge_Friend_RaisesTheChallengeForThatPlayer()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        PlayerTag? challengedFriend = null;
        _actions.ChallengeRequested += (_, e) => challengedFriend = e.Friend;

        _actions.RequestChallenge();

        Assert.Equal(_shownPlayer, challengedFriend);
    }

    [Fact]
    public void RequestChallenge_DisconnectedFriend_RaisesNothing()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Disconnected);
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        _actions.ChallengeRequested += RecordChallenge;

        _actions.RequestChallenge();

        Assert.False(_isChallengeRequested);
    }

    [Fact]
    public void CanChallenge_FriendConnectsLater_BecomesTrue()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Disconnected);
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Connected);

        Assert.True(_actions.CanChallenge);
    }

    [Fact]
    public void Show_ConnectedFriend_SaysThatTheyAreConnected()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Connected);

        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.Equal(Strings.FriendsStatusInMenu, _actions.PresenceText);
    }

    [Fact]
    public void Show_DisconnectedFriend_SaysThatTheyAreDisconnected()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Disconnected);

        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.Equal(Strings.FriendsStatusOffline, _actions.PresenceText);
    }

    [Fact]
    public void CanChallenge_AnotherFriendDisconnected_StaysTrue()
    {
        _friendDirectory.ChangePresence(AnotherFriendCode, PartnerPresence.Disconnected);

        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.True(_actions.CanChallenge);
    }

    [Fact]
    public void CanChallenge_FriendListCannotBeLoaded_IgnoresTheOldList()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Disconnected);
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _friendDirectory.FailLoad();

        Assert.True(_actions.CanChallenge);
    }

    [Fact]
    public void PresenceText_FriendListCannotBeLoaded_SaysNothing()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Disconnected);
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _friendDirectory.FailLoad();

        Assert.False(_actions.IsPresenceShown);
    }

    [Fact]
    public void EndFriendship_ShownFriend_OffersToAddAsFriend()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _actions.EndFriendship(ShownFriendCode);

        Assert.True(_actions.CanAddFriend);
    }

    [Fact]
    public void EndFriendship_AnotherPlayer_KeepsTheShownFriend()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _actions.EndFriendship(AnotherFriendCode);

        Assert.True(_actions.IsFriend);
    }

    [Fact]
    public void Show_FriendMissingFromTheList_SaysNothingAboutTheConnection()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.False(_actions.IsPresenceShown);
    }

    [Fact]
    public void Show_FriendMissingFromTheList_AllowsTheChallenge()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.True(_actions.CanChallenge);
    }

    [Fact]
    public void Show_PlayerWhoIsNotAFriend_SaysNothingAboutTheConnection()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Connected);

        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Assert.False(_actions.IsPresenceShown);
    }

    [Fact]
    public void CanChallenge_ConnectedPlayerWhoIsNotAFriend_IsFalse()
    {
        _friendDirectory.ChangePresence(ShownFriendCode, PartnerPresence.Connected);

        _actions.Show(CreateProfile(FriendRelationship.RequestSent, isGuest: false));

        Assert.False(_actions.CanChallenge);
    }

    [Fact]
    public async Task RequestChallenge_RightAfterAccepting_RaisesNothing()
    {
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();
        _actions.ChallengeRequested += RecordChallenge;

        _actions.RequestChallenge();

        Assert.False(_isChallengeRequested);
    }

    [Fact]
    public async Task RequestChallenge_PauseAfterAcceptingIsOver_RaisesTheChallenge()
    {
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();
        _timeProvider.Advance(PlayerCardActionsViewModel.PauseBeforeChallenge);
        _actions.ChallengeRequested += RecordChallenge;

        _actions.RequestChallenge();

        Assert.True(_isChallengeRequested);
    }

    [Fact]
    public async Task AddFriend_FriendLimitReached_SaysWhy()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));
        var cause = new InvalidOperationException();
        _friends.SendFriendRequest(default!, default!)
            .ThrowsForAnyArgs(new FriendshipRejectedException(FriendshipRejection.FriendLimitReached, cause));

        await _actions.AddFriend();

        Assert.Equal(FriendRejectionText.Describe(FriendshipRejection.FriendLimitReached), _actions.ErrorText);
    }

    [Fact]
    public async Task AddFriend_AlreadyFriends_ShowsThemAsFriend()
    {
        RejectWith(FriendshipRejection.AlreadyFriends);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.True(_actions.IsFriend);
    }

    [Fact]
    public async Task AddFriend_RequestAlreadySent_MarksTheRequestAsSent()
    {
        RejectWith(FriendshipRejection.RequestAlreadySent);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.True(_actions.IsRequestSent);
    }

    [Theory]
    [InlineData(FriendshipRejection.RequestNotFound)]
    [InlineData(FriendshipRejection.PlayerNotFound)]
    public async Task AcceptRequest_OutdatedCard_AsksToReloadIt(FriendshipRejection rejection)
    {
        RejectWith(rejection);
        _actions.RelationshipOutdated += RecordReloadRequest;
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        await _actions.AcceptRequest();

        Assert.True(_isReloadRequested);
    }

    [Fact]
    public async Task AcceptRequest_AnotherPlayerShownMeanwhile_DoesNotAskToReload()
    {
        using var serverAnswer = new ManualResetEventSlim();
        _friends
            .WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!))
            .Do(_ => RejectAfter(serverAnswer));
        _actions.RelationshipOutdated += RecordReloadRequest;
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        Task accepting = _actions.AcceptRequest();
        ShowAnotherPlayer();

        serverAnswer.Set();
        await accepting;

        Assert.False(_isReloadRequested);
    }

    [Fact]
    public async Task Show_ReloadedAfterRequestGone_KeepsTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();

        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Assert.Equal(FriendRejectionText.Describe(FriendshipRejection.RequestNotFound), _actions.ErrorText);
    }

    [Fact]
    public async Task Show_ReloadedAsFriendAfterRequestGone_RemovesTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();

        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        Assert.False(_actions.HasError);
    }

    [Fact]
    public async Task Show_SecondReloadAfterRequestGone_RemovesTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Assert.False(_actions.HasError);
    }

    [Fact]
    public async Task Show_ServerFailedAfterRequestGone_RemovesTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();
        _friends.ClearSubstitute(ClearOptions.CallActions);
        _friends
            .WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!))
            .Throw(new ServerErrorException());
        await _actions.AcceptRequest();

        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Assert.False(_actions.HasError);
    }

    [Fact]
    public async Task Show_AnotherPlayerAfterRequestGone_RemovesTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        await _actions.AcceptRequest();

        ShowAnotherPlayer();

        Assert.False(_actions.HasError);
    }

    [Fact]
    public async Task AddFriend_FriendLimitReached_KeepsOfferingToAdd()
    {
        RejectWith(FriendshipRejection.FriendLimitReached);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.True(_actions.CanAddFriend);
    }

    [Fact]
    public async Task AcceptRequest_RequestGone_ShowsTheReason()
    {
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        await _actions.AcceptRequest();

        Assert.Equal(FriendRejectionText.Describe(FriendshipRejection.RequestNotFound), _actions.ErrorText);
    }

    [Fact]
    public async Task AcceptRequest_RequestReceived_ReportsTheChange()
    {
        _actions.FriendshipChanged += RecordFriendshipChange;
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        await _actions.AcceptRequest();

        Assert.Equal(OneChange, _friendshipChangeCount);
    }

    [Fact]
    public async Task AddFriend_AlreadyFriends_ReportsTheChange()
    {
        _actions.FriendshipChanged += RecordFriendshipChange;
        RejectWith(FriendshipRejection.AlreadyFriends);
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.Equal(OneChange, _friendshipChangeCount);
    }

    [Fact]
    public async Task AcceptRequest_RequestGone_ReportsTheChange()
    {
        _actions.FriendshipChanged += RecordFriendshipChange;
        RejectWith(FriendshipRejection.RequestNotFound);
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));

        await _actions.AcceptRequest();

        Assert.Equal(OneChange, _friendshipChangeCount);
    }

    [Fact]
    public async Task AddFriend_AnotherPlayerShownMeanwhile_ReportsTheChange()
    {
        using var serverAnswer = new ManualResetEventSlim();
        HoldRequestUntil(serverAnswer);
        _actions.FriendshipChanged += RecordFriendshipChange;
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        Task sending = _actions.AddFriend();
        ShowAnotherPlayer();
        serverAnswer.Set();
        await sending;

        Assert.Equal(OneChange, _friendshipChangeCount);
    }

    [Fact]
    public async Task AddFriend_ServerFails_ReportsNoChange()
    {
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(new ServerErrorException());
        _actions.FriendshipChanged += RecordFriendshipChange;
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));

        await _actions.AddFriend();

        Assert.Equal(NoChanges, _friendshipChangeCount);
    }

    [Fact]
    public void RequestChallenge_ReloadedAsFriend_WaitsForThePause()
    {
        _actions.Show(CreateProfile(FriendRelationship.RequestReceived, isGuest: false));
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        _actions.ChallengeRequested += RecordChallenge;

        _actions.RequestChallenge();

        Assert.False(_isChallengeRequested);
    }

    [Fact]
    public void RequestChallenge_FriendReloaded_NeedsNoPause()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        _actions.ChallengeRequested += RecordChallenge;

        _actions.RequestChallenge();

        Assert.True(_isChallengeRequested);
    }

    [Fact]
    public void RequestChallenge_NotAFriend_RaisesNothing()
    {
        _actions.Show(CreateProfile(FriendRelationship.None, isGuest: false));
        bool isRaised = false;
        _actions.ChallengeRequested += (_, _) => isRaised = true;

        _actions.RequestChallenge();

        Assert.False(isRaised);
    }

    [Fact]
    public void Hide_ShownFriend_HidesTheActions()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));

        _actions.Hide();

        Assert.False(_actions.AreShown);
    }

    [Fact]
    public void RequestRemoval_NotAFriend_RaisesNothing()
    {
        _actions.Show(CreateProfile(FriendRelationship.RequestSent, isGuest: false));
        bool isRaised = false;
        _actions.RemovalRequested += (_, _) => isRaised = true;

        _actions.RequestRemoval();

        Assert.False(isRaised);
    }

    [Fact]
    public void RequestRemoval_Friend_RaisesTheRemovalForThatPlayer()
    {
        _actions.Show(CreateProfile(FriendRelationship.AlreadyFriends, isGuest: false));
        PlayerTag? removedFriend = null;
        _actions.RemovalRequested += (_, e) => removedFriend = e.Friend;

        _actions.RequestRemoval();

        Assert.Equal(_shownPlayer, removedFriend);
    }

    private void RecordChallenge(object? sender, ChallengeRequestedEventArgs e)
    {
        _isChallengeRequested = true;
    }

    private void RecordFriendshipChange(object? sender, EventArgs e)
    {
        _friendshipChangeCount++;
    }

    private void RecordReloadRequest(object? sender, EventArgs e)
    {
        _isReloadRequested = true;
    }

    private static void RejectAfter(ManualResetEventSlim serverAnswer)
    {
        serverAnswer.Wait();
        var cause = new InvalidOperationException();
        throw new FriendshipRejectedException(FriendshipRejection.RequestNotFound, cause);
    }

    private void RejectWith(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        var rejected = new FriendshipRejectedException(rejection, cause);
        _friends.SendFriendRequest(default!, default!).ThrowsForAnyArgs(rejected);
        _friends.WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!)).Throw(rejected);
    }

    private static ServerErrorException WaitForFailure(ManualResetEventSlim serverAnswer)
    {
        serverAnswer.Wait();
        return new ServerErrorException();
    }

    private static FriendRequestOutcome WaitForAnswer(ManualResetEventSlim serverAnswer)
    {
        serverAnswer.Wait();
        return FriendRequestOutcome.RequestSent;
    }

    private void HoldRequestUntil(ManualResetEventSlim serverAnswer)
    {
        _friends.SendFriendRequest(default!, default!).ReturnsForAnyArgs(_ => WaitForAnswer(serverAnswer));
    }

    private void HoldAcceptanceUntil(ManualResetEventSlim serverAnswer)
    {
        _friends
            .WhenForAnyArgs(friends => friends.AcceptFriendRequest(default!, default!))
            .Do(_ => serverAnswer.Wait());
    }

    private void ShowAnotherPlayer()
    {
        _actions.Hide();
        var owner = new ProfileOwner(AnotherNickname, IconId, isGuest: false)
        {
            FriendCode = AnotherFriendCode,
        };
        var showcase = new ProfileShowcase([], []);
        _actions.Show(new PlayerProfile(owner, showcase, FriendRelationship.None));
    }

    private static PlayerProfile CreateProfile(FriendRelationship relationship, bool isGuest)
    {
        var owner = new ProfileOwner(ShownNickname, IconId, isGuest)
        {
            FriendCode = ShownFriendCode,
        };
        var showcase = new ProfileShowcase([], []);
        return new PlayerProfile(owner, showcase, relationship);
    }
}
