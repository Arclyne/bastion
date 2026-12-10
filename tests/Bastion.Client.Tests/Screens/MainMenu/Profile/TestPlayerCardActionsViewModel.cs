using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Screens.MainMenu.Profile;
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
    private const byte IconId = 1;

    private static readonly PlayerTag _shownPlayer = new(ShownNickname, ShownFriendCode);

    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly PlayerCardActionsViewModel _actions;

    public TestPlayerCardActionsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _actions = new PlayerCardActionsViewModel(session, _friends);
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
