using System;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Screens.MainMenu.Friends;
using Bastion.Client.Tests.Fakes;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Friends;

public sealed class TestFriendActionsViewModel
{
    private const string SessionToken = "session-token";
    private const string OwnNickname = "marta_muros";
    private const string PreferredLanguage = "es-MX";
    private const string FriendNickname = "pedro_peon";
    private const string FriendCode = "PDR7WX";

    private static readonly DateTime _listedAt = new DateTime(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly PlayerTag _friend = new PlayerTag(FriendNickname, FriendCode);

    private readonly FriendActionsViewModel _actions;

    public TestFriendActionsViewModel()
    {
        var session = new LoggedInSession(SessionToken, OwnNickname, PreferredLanguage);
        _actions = new FriendActionsViewModel(session, new FakeFriendClient());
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

    private void OpenMenuFor(FriendPresence presence)
    {
        var listedFriend = new ListedFriend(_friend, presence, _listedAt);
        var row = new FriendRowViewModel(listedFriend, _listedAt);
        _actions.OpenMenu(row);
    }
}
