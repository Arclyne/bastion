using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Tests.Fakes;
using NSubstitute;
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

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
    private static readonly PlayerTag _shownPlayer = new(ShownNickname, ShownFriendCode);

    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly PlayerCardActionsViewModel _actions;
    private bool _isChallengeRequested;

    public TestPlayerCardActionsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _actions = new PlayerCardActionsViewModel(session, _friends, _timeProvider);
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
