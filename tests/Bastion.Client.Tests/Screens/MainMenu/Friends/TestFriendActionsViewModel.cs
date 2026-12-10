using System;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends.Roster;
using NSubstitute;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendActionsViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string FriendNickname = "pedro_peon";
    private const string FriendCode = "PDR7WX";

    private static readonly DateTime _listedAt = new(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly PlayerTag _friend = new(FriendNickname, FriendCode);

    private readonly IFriendClient _friends = Substitute.For<IFriendClient>();
    private readonly FriendActionsViewModel _actions;

    public TestFriendActionsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _actions = new FriendActionsViewModel(session, _friends);
    }

    [Fact]
    public void RequestProfile_OpenMenu_RaisesTheProfileOfThatFriend()
    {
        OpenMenuFor(FriendPresence.Connected);
        string requestedNickname = string.Empty;
        _actions.ProfileRequested += (_, e) => requestedNickname = e.Nickname;

        _actions.RequestProfile();

        Assert.Equal(FriendNickname, requestedNickname);
    }

    [Fact]
    public void OpenRemoval_Friend_OpensTheRemovalDialog()
    {
        _actions.OpenRemoval(_friend);

        Assert.True(_actions.IsDialogOpen);
    }

    [Fact]
    public void RequestChallenge_ConnectedFriend_RaisesTheChallengeForThatFriend()
    {
        OpenMenuFor(FriendPresence.Connected);
        PlayerTag? challengedFriend = null;
        _actions.ChallengeRequested += (_, e) => challengedFriend = e.Friend;

        _actions.RequestChallenge();

        Assert.Equal(_friend, challengedFriend);
    }

    [Fact]
    public void RequestChallenge_ConnectedFriend_ClosesTheMenu()
    {
        OpenMenuFor(FriendPresence.Connected);

        _actions.RequestChallenge();

        Assert.False(_actions.IsMenuOpen);
    }

    [Fact]
    public void RequestChallenge_OfflineFriend_RaisesNothing()
    {
        OpenMenuFor(FriendPresence.Disconnected);
        bool isRaised = false;
        _actions.ChallengeRequested += (_, _) => isRaised = true;

        _actions.RequestChallenge();

        Assert.False(isRaised);
    }

    [Fact]
    public async Task ConfirmRemoval_GuestAccount_ShowsRegisteredAccountsOnly()
    {
        AskRemovalOfFriend();
        _friends.WhenForAnyArgs(friends => friends.RemoveFriend(default!, default!)).Throw(CreateRejection(FriendshipRejection.GuestAccount));

        await _actions.ConfirmRemoval();

        Assert.Equal(Strings.RegisteredAccountsOnly, _actions.ErrorText);
    }

    [Fact]
    public async Task ConfirmRemoval_GuestAccount_RaisesNothing()
    {
        AskRemovalOfFriend();
        _friends.WhenForAnyArgs(friends => friends.RemoveFriend(default!, default!)).Throw(CreateRejection(FriendshipRejection.GuestAccount));
        bool isRaised = false;
        _actions.FriendRemoved += (_, _) => isRaised = true;

        await _actions.ConfirmRemoval();

        Assert.False(isRaised);
    }

    [Fact]
    public async Task ConfirmRemoval_NotFriends_RaisesTheRemovalOfThatFriend()
    {
        AskRemovalOfFriend();
        _friends.WhenForAnyArgs(friends => friends.RemoveFriend(default!, default!)).Throw(CreateRejection(FriendshipRejection.NotFriends));
        string? removedFriendCode = null;
        _actions.FriendRemoved += (_, e) => removedFriendCode = e.FriendCode;

        await _actions.ConfirmRemoval();

        Assert.Equal(FriendCode, removedFriendCode);
    }

    [Fact]
    public async Task ConfirmRemoval_NotFriends_ClosesTheDialog()
    {
        AskRemovalOfFriend();
        _friends.WhenForAnyArgs(friends => friends.RemoveFriend(default!, default!)).Throw(CreateRejection(FriendshipRejection.NotFriends));

        await _actions.ConfirmRemoval();

        Assert.False(_actions.IsDialogOpen);
    }

    private void OpenMenuFor(FriendPresence presence)
    {
        var listedFriend = new ListedFriend(_friend, presence, _listedAt);
        var row = new FriendRowViewModel(listedFriend, _listedAt);
        _actions.OpenMenu(row);
    }

    private void AskRemovalOfFriend()
    {
        OpenMenuFor(FriendPresence.Connected);
        _actions.AskRemoval();
    }

    private static FriendshipRejectedException CreateRejection(FriendshipRejection rejection)
    {
        var cause = new InvalidOperationException();
        return new FriendshipRejectedException(rejection, cause);
    }
}
