using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Friends.Presence;
using Bastion.Server.Application.Friends.Roster;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using NSubstitute;
using Xunit;

namespace Bastion.Server.Application.Tests.Friends;

public sealed class TestFriendListService
{
    private const int AccountId = 3;
    private const string Nickname = "luis_quo";
    private const string FriendCode = "QU7K2P";
    private const string Token = "luis-token";
    private const string UnknownToken = "unknown-token";
    private const int FriendAccountId = 4;
    private const string FriendNickname = "marta_muros";
    private const int SecondFriendAccountId = 5;
    private const string SecondFriendNickname = "Pedro_peon";
    private const int ThirdFriendAccountId = 6;
    private const string ThirdFriendNickname = "sofia_salto";
    private const string StoredFriendCode = "AB2CD9";
    private const string HyphenatedStoredFriendCode = "ab-2cd9";

    private static readonly DateTime _now = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _lastSeenAt = new(2026, 11, 5, 16, 0, 0, DateTimeKind.Utc);
    private static readonly PlayerIdentity _caller = new(AccountId, Nickname, FriendCode);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly IPlayerPresence _playerPresence = Substitute.For<IPlayerPresence>();
    private readonly FriendListService _friendListService;

    public TestFriendListService()
    {
        _friendListService = new FriendListService(_unitOfWork, _sessionVerifier, _playerPresence);
    }

    [Fact]
    public void ListFriends_InvalidSession_ThrowsInvalidSessionException()
    {
        Action list = () => _friendListService.ListFriends(UnknownToken, _now);

        Assert.Throws<InvalidSessionException>(list);
    }

    [Fact]
    public void ListFriends_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(Token);
        Action list = () => _friendListService.ListFriends(Token, _now);

        Assert.Throws<GuestAccountException>(list);
    }

    [Fact]
    public void ListFriends_NoFriends_ReturnsEmptyList()
    {
        AddCaller();

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        Assert.Empty(roster.Friends);
    }

    [Fact]
    public void ListFriends_ConnectedFriend_ReturnsConnectedPresence()
    {
        AddCallerWithFriend();
        _playerPresence.IsPlayerConnected(FriendAccountId).Returns(true);

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        FriendStatus friend = roster.Friends[0];
        Assert.Equal(FriendPresence.Connected, friend.Presence);
    }

    [Fact]
    public void ListFriends_DisconnectedFriend_ReturnsDisconnectedPresence()
    {
        AddCallerWithFriend();

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        FriendStatus friend = roster.Friends[0];
        Assert.Equal(FriendPresence.Disconnected, friend.Presence);
    }

    [Fact]
    public void ListFriends_DisconnectedFriend_ReturnsLastSeen()
    {
        AddCallerWithFriend();

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        FriendStatus friend = roster.Friends[0];
        Assert.Equal(_lastSeenAt, friend.Summary.LastSeenAt);
    }

    [Fact]
    public void ListFriends_AnyCaller_ReturnsOwnFriendCode()
    {
        AddCaller();

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        Assert.Equal(FriendCode, roster.OwnFriendCode);
    }

    [Fact]
    public void ListFriends_AnyCaller_ReturnsListedAtNow()
    {
        AddCaller();

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        Assert.Equal(_now, roster.ListedAt);
    }

    [Fact]
    public void ListFriends_UnsortedFriends_ReturnsAlphabeticalFirst()
    {
        AddCaller();
        AddFriend(ThirdFriendAccountId, ThirdFriendNickname);
        AddFriend(SecondFriendAccountId, SecondFriendNickname);
        AddFriend(FriendAccountId, FriendNickname);

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        FriendStatus first = roster.Friends[0];
        Assert.Equal(FriendNickname, first.Summary.Friend.Nickname);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ListFriends_EnglishOrSpanishNickname_ReturnsSameNickname(string nickname)
    {
        AddCaller();
        AddFriend(FriendAccountId, nickname);

        FriendRoster roster = _friendListService.ListFriends(Token, _now);

        FriendStatus friend = roster.Friends[0];
        Assert.Equal(nickname, friend.Summary.Friend.Nickname);
    }

    [Fact]
    public void RemoveFriend_InvalidSession_ThrowsInvalidSessionException()
    {
        Action remove = () => _friendListService.RemoveFriend(UnknownToken, StoredFriendCode, _now);

        Assert.Throws<InvalidSessionException>(remove);
    }

    [Fact]
    public void RemoveFriend_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(Token);
        Action remove = () => _friendListService.RemoveFriend(Token, StoredFriendCode, _now);

        Assert.Throws<GuestAccountException>(remove);
    }

    [Fact]
    public void RemoveFriend_Stranger_RejectsNotFriends()
    {
        AddCaller();
        Action remove = () => _friendListService.RemoveFriend(Token, StoredFriendCode, _now);

        Exception? exception = Record.Exception(remove);

        var rejection = exception as FriendshipRejectedException;
        Assert.Equal(FriendshipRejection.NotFriends, rejection?.Rejection);
    }

    [Fact]
    public void RemoveFriend_HyphenatedCode_RemovesFriendship()
    {
        AddCallerWithFriend();
        int[] expectedRemovedAccountIds = [FriendAccountId];

        _friendListService.RemoveFriend(Token, HyphenatedStoredFriendCode, _now);

        Assert.Equal(expectedRemovedAccountIds, _unitOfWork.FriendshipRepository.RemovedFriendAccountIds);
    }

    private void AddCallerWithFriend()
    {
        AddCaller();
        AddFriend(FriendAccountId, FriendNickname);
    }

    private void AddCaller()
    {
        _sessionVerifier.Add(Token, _caller);
        _unitOfWork.AccountRepository.AddPlayerIdentity(_caller);
    }

    private void AddFriend(int friendAccountId, string friendNickname)
    {
        var friend = new PlayerIdentity(friendAccountId, friendNickname, StoredFriendCode);
        var summary = new FriendSummary(friend, _lastSeenAt);
        _unitOfWork.FriendshipRepository.AddFriendSummary(AccountId, summary);
    }
}
