using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Friends;
using Bastion.Contracts.Friends;
using Xunit;

namespace Bastion.Client.Tests.Friends;

public sealed class TestFriendContractTranslator
{
    private const string OwnFriendCode = "QU7K2P";
    private const string FriendNickname = "marta_muros";
    private const string FriendCode = "MA3R7T";
    private const FriendshipRejectionReason UnknownReason = (FriendshipRejectionReason)99;

    private static readonly DateTime _listedAt = new DateTime(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ToFriendListing_ConnectedEntry_MapsConnectedPresence()
    {
        FriendListEntry entry = CreateEntry(FriendNickname, FriendCode);
        FriendList list = CreateList(entry);

        var listing = FriendContractTranslator.ToFriendListing(list);

        ListedFriend friend = listing.Friends[0];
        Assert.Equal(FriendPresence.Connected, friend.Presence);
    }

    [Fact]
    public void ToFriendListing_NullFriends_ReturnsEmptyList()
    {
        var list = new FriendList
        {
            OwnFriendCode = OwnFriendCode,
            ListedAt = _listedAt,
        };

        var listing = FriendContractTranslator.ToFriendListing(list);

        Assert.Empty(listing.Friends);
    }

    [Fact]
    public void ToFriendListing_NullFriendCode_UsesEmptyText()
    {
        FriendListEntry entry = CreateEntry(FriendNickname, friendCode: null);
        FriendList list = CreateList(entry);

        var listing = FriendContractTranslator.ToFriendListing(list);

        ListedFriend friend = listing.Friends[0];
        Assert.Empty(friend.Friend.FriendCode);
    }

    [Fact]
    public void ToFriendListing_AnyList_KeepsListedAt()
    {
        FriendListEntry entry = CreateEntry(FriendNickname, FriendCode);
        FriendList list = CreateList(entry);

        var listing = FriendContractTranslator.ToFriendListing(list);

        Assert.Equal(_listedAt, listing.ListedAt);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ToFriendListing_EnglishOrSpanishNickname_KeepsNickname(string nickname)
    {
        FriendListEntry entry = CreateEntry(nickname, FriendCode);
        FriendList list = CreateList(entry);

        var listing = FriendContractTranslator.ToFriendListing(list);

        ListedFriend friend = listing.Friends[0];
        Assert.Equal(nickname, friend.Friend.Nickname);
    }

    [Fact]
    public void ToFoundPlayers_SelfEntry_MapsOwnAccount()
    {
        var selfEntry = new PlayerSearchEntry
        {
            Nickname = FriendNickname,
            FriendCode = OwnFriendCode,
            Relationship = PlayerRelationship.Self,
        };
        PlayerSearchEntry[] entries = { selfEntry };

        IReadOnlyList<FoundPlayer> foundPlayers = FriendContractTranslator.ToFoundPlayers(entries);

        FoundPlayer foundPlayer = foundPlayers[0];
        Assert.Equal(FriendRelationship.OwnAccount, foundPlayer.Relationship);
    }

    [Fact]
    public void ToFoundPlayers_NullEntries_ReturnsEmptyList()
    {
        IReadOnlyList<FoundPlayer> foundPlayers = FriendContractTranslator.ToFoundPlayers(entries: null);

        Assert.Empty(foundPlayers);
    }

    [Fact]
    public void ToRejection_FriendLimitReached_MapsFriendLimitReached()
    {
        FriendshipRejection rejection = FriendContractTranslator.ToRejection(
            FriendshipRejectionReason.FriendLimitReached);

        Assert.Equal(FriendshipRejection.FriendLimitReached, rejection);
    }

    [Fact]
    public void ToRejection_GuestAccount_MapsGuestAccount()
    {
        FriendshipRejection rejection = FriendContractTranslator.ToRejection(FriendshipRejectionReason.GuestAccount);

        Assert.Equal(FriendshipRejection.GuestAccount, rejection);
    }

    [Theory]
    [InlineData(FriendshipRejectionReason.PlayerNotFound, FriendshipRejection.PlayerNotFound)]
    [InlineData(FriendshipRejectionReason.OwnAccount, FriendshipRejection.OwnAccount)]
    [InlineData(FriendshipRejectionReason.AlreadyFriends, FriendshipRejection.AlreadyFriends)]
    [InlineData(FriendshipRejectionReason.RequestAlreadySent, FriendshipRejection.RequestAlreadySent)]
    [InlineData(FriendshipRejectionReason.FriendLimitReached, FriendshipRejection.FriendLimitReached)]
    [InlineData(FriendshipRejectionReason.RecipientFriendLimitReached, FriendshipRejection.RecipientFriendLimitReached)]
    [InlineData(FriendshipRejectionReason.RequestNotFound, FriendshipRejection.RequestNotFound)]
    [InlineData(FriendshipRejectionReason.NotFriends, FriendshipRejection.NotFriends)]
    [InlineData(FriendshipRejectionReason.GuestAccount, FriendshipRejection.GuestAccount)]
    public void ToRejection_KnownReason_MapsRejection(
        FriendshipRejectionReason reason,
        FriendshipRejection expected)
    {
        FriendshipRejection rejection = FriendContractTranslator.ToRejection(reason);

        Assert.Equal(expected, rejection);
    }

    [Fact]
    public void ToRejection_UnknownReason_ThrowsArgumentOutOfRangeException()
    {
        Action translate = () => FriendContractTranslator.ToRejection(UnknownReason);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    [Fact]
    public void ToFriendRequestListing_NullLists_ReturnsEmptyReceived()
    {
        var list = new FriendRequestList { ListedAt = _listedAt };

        var listing = FriendContractTranslator.ToFriendRequestListing(list);

        Assert.Empty(listing.ReceivedRequests);
    }

    private static FriendListEntry CreateEntry(string nickname, string? friendCode)
    {
        return new FriendListEntry
        {
            Nickname = nickname,
            FriendCode = friendCode,
            Presence = PresenceState.Connected,
        };
    }

    private static FriendList CreateList(FriendListEntry entry)
    {
        FriendListEntry[] friends = { entry };
        return new FriendList
        {
            OwnFriendCode = OwnFriendCode,
            Friends = friends,
            ListedAt = _listedAt,
        };
    }
}
