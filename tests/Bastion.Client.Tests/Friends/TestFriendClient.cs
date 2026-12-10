using System;
using System.Collections.Generic;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Tests.Fakes;
using Bastion.Contracts.Friends;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Bastion.Client.Tests.Friends;

public sealed class TestFriendClient
{
    private const string SessionToken = "session-token";
    private const string FriendCode = "MA3R7T";
    private const string OwnFriendCode = "QU7K2P";
    private const string FriendNickname = "marta_muros";
    private const string SearchText = "marta";
    private const PresenceState UnknownPresence = (PresenceState)99;
    private const PlayerRelationship UnknownRelationship = (PlayerRelationship)99;
    private const FriendRequestResult UnknownResult = (FriendRequestResult)99;
    private const FriendshipRejectionReason UnknownReason = (FriendshipRejectionReason)99;

    private static readonly DateTime _listedAt = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _lastSeenAt = new(2026, 12, 9, 17, 40, 0, DateTimeKind.Utc);
    private static readonly DateTime _requestedAt = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiresAt = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly IFriendshipService _service = Substitute.For<IFriendshipService>();
    private readonly FriendClient _friendClient;

    public TestFriendClient()
    {
        _service.ListFriends(default).ReturnsForAnyArgs(new FriendList());
        _service.SearchPlayers(default, default).ReturnsForAnyArgs([]);
        _service.ListFriendRequests(default).ReturnsForAnyArgs(new FriendRequestList());
        var channel = new FakeServiceChannel<IFriendshipService>(_service);
        _friendClient = new FriendClient(channel);
    }

    public static TheoryData<FriendshipRejectionReason> RejectionReasons =>
        EnumTheoryData.ListAllValues<FriendshipRejectionReason>();

    [Theory]
    [MemberData(nameof(RejectionReasons))]
    public void SendFriendRequest_RejectedFault_ThrowsSameRejection(FriendshipRejectionReason reason)
    {
        var fault = new FriendshipRejectedFault { Reason = reason };
        _service.SendFriendRequest(default, default)
            .ThrowsForAnyArgs(new FaultException<FriendshipRejectedFault>(fault));
        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Exception? exception = Record.Exception(sendFriendRequest);

        var rejected = exception as FriendshipRejectedException;
        Assert.Equal(reason.ToString(), rejected?.Rejection.ToString());
    }

    [Fact]
    public void SendFriendRequest_UnknownRejectionReason_ThrowsArgumentOutOfRangeException()
    {
        var fault = new FriendshipRejectedFault { Reason = UnknownReason };
        _service.SendFriendRequest(default, default)
            .ThrowsForAnyArgs(new FaultException<FriendshipRejectedFault>(fault));

        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<ArgumentOutOfRangeException>(sendFriendRequest);
    }

    [Fact]
    public void ListFriends_NullSessionToken_ThrowsArgumentNullException()
    {
        Action listFriends = () => _friendClient.ListFriends(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", listFriends);
    }

    [Fact]
    public void ListFriends_AnyToken_SendsTheSessionToken()
    {
        _friendClient.ListFriends(SessionToken);

        _service.Received(1).ListFriends(SessionToken);
    }

    [Fact]
    public void ListFriends_ServerList_KeepsOwnFriendCode()
    {
        _service.ListFriends(default).ReturnsForAnyArgs(CreateFriendList(PresenceState.Disconnected));

        FriendListing listing = _friendClient.ListFriends(SessionToken);

        Assert.Equal(OwnFriendCode, listing.OwnFriendCode);
    }

    [Fact]
    public void ListFriends_ListWithoutOwnCode_UsesEmptyCode()
    {
        _service.ListFriends(default).ReturnsForAnyArgs(new FriendList());

        FriendListing listing = _friendClient.ListFriends(SessionToken);

        Assert.Equal(string.Empty, listing.OwnFriendCode);
    }

    [Fact]
    public void ListFriends_DisconnectedFriend_KeepsTheFriend()
    {
        _service.ListFriends(default).ReturnsForAnyArgs(CreateFriendList(PresenceState.Disconnected));
        var expectedFriend = new ListedFriend(CreateFriendTag(), FriendPresence.Disconnected, _lastSeenAt);

        FriendListing listing = _friendClient.ListFriends(SessionToken);

        Assert.Equal(expectedFriend, listing.Friends[0]);
    }

    [Theory]
    [InlineData(PresenceState.Connected, FriendPresence.Connected)]
    [InlineData(PresenceState.Disconnected, FriendPresence.Disconnected)]
    public void ListFriends_AnyPresence_MapsSamePresence(PresenceState state, FriendPresence expectedPresence)
    {
        _service.ListFriends(default).ReturnsForAnyArgs(CreateFriendList(state));

        FriendListing listing = _friendClient.ListFriends(SessionToken);

        Assert.Equal(expectedPresence, listing.Friends[0].Presence);
    }

    [Fact]
    public void ListFriends_UnknownPresence_ThrowsArgumentOutOfRangeException()
    {
        _service.ListFriends(default).ReturnsForAnyArgs(CreateFriendList(UnknownPresence));

        Action listFriends = () => _friendClient.ListFriends(SessionToken);

        Assert.Throws<ArgumentOutOfRangeException>(listFriends);
    }

    [Fact]
    public void ListFriends_LostConnection_ThrowsConnectionLostException()
    {
        _service.ListFriends(default).ThrowsForAnyArgs(new CommunicationException());

        Action listFriends = () => _friendClient.ListFriends(SessionToken);

        Assert.Throws<ConnectionLostException>(listFriends);
    }

    [Fact]
    public void ListFriends_TimedOut_ThrowsConnectionLostException()
    {
        _service.ListFriends(default).ThrowsForAnyArgs(new TimeoutException());

        Action listFriends = () => _friendClient.ListFriends(SessionToken);

        Assert.Throws<ConnectionLostException>(listFriends);
    }

    [Fact]
    public void SearchPlayers_NullSessionToken_ThrowsArgumentNullException()
    {
        Action searchPlayers = () => _friendClient.SearchPlayers(null!, SearchText);

        Assert.Throws<ArgumentNullException>("sessionToken", searchPlayers);
    }

    [Fact]
    public void SearchPlayers_NullText_ThrowsArgumentNullException()
    {
        Action searchPlayers = () => _friendClient.SearchPlayers(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("text", searchPlayers);
    }

    [Fact]
    public void SearchPlayers_AnyText_SendsTokenAndText()
    {
        _friendClient.SearchPlayers(SessionToken, SearchText);

        _service.Received(1).SearchPlayers(SessionToken, SearchText);
    }

    [Theory]
    [InlineData(PlayerRelationship.NotRelated, FriendRelationship.None)]
    [InlineData(PlayerRelationship.RequestSent, FriendRelationship.RequestSent)]
    [InlineData(PlayerRelationship.RequestReceived, FriendRelationship.RequestReceived)]
    [InlineData(PlayerRelationship.Friends, FriendRelationship.AlreadyFriends)]
    [InlineData(PlayerRelationship.Self, FriendRelationship.OwnAccount)]
    public void SearchPlayers_FoundPlayer_KeepsTagAndRelationship(
        PlayerRelationship relationship,
        FriendRelationship expectedRelationship)
    {
        _service.SearchPlayers(default, default).ReturnsForAnyArgs([CreateSearchEntry(relationship)]);
        var expectedPlayer = new FoundPlayer(CreateFriendTag(), expectedRelationship);

        IReadOnlyList<FoundPlayer> foundPlayers = _friendClient.SearchPlayers(SessionToken, SearchText);

        Assert.Equal(expectedPlayer, foundPlayers[0]);
    }

    [Fact]
    public void SearchPlayers_UnknownRelationship_ThrowsArgumentOutOfRangeException()
    {
        _service.SearchPlayers(default, default).ReturnsForAnyArgs([CreateSearchEntry(UnknownRelationship)]);

        Action searchPlayers = () => _friendClient.SearchPlayers(SessionToken, SearchText);

        Assert.Throws<ArgumentOutOfRangeException>(searchPlayers);
    }

    [Fact]
    public void SendFriendRequest_NullSessionToken_ThrowsArgumentNullException()
    {
        Action sendFriendRequest = () => _friendClient.SendFriendRequest(null!, FriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_NullFriendCode_ThrowsArgumentNullException()
    {
        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("friendCode", sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_AnyCode_SendsTokenAndCode()
    {
        _friendClient.SendFriendRequest(SessionToken, FriendCode);

        _service.Received(1).SendFriendRequest(SessionToken, FriendCode);
    }

    [Theory]
    [InlineData(FriendRequestResult.RequestSent, FriendRequestOutcome.RequestSent)]
    [InlineData(FriendRequestResult.FriendshipStarted, FriendRequestOutcome.FriendshipStarted)]
    public void SendFriendRequest_AnyResult_ReturnsSameOutcome(
        FriendRequestResult result,
        FriendRequestOutcome expectedOutcome)
    {
        _service.SendFriendRequest(default, default).ReturnsForAnyArgs(result);

        FriendRequestOutcome outcome = _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Assert.Equal(expectedOutcome, outcome);
    }

    [Fact]
    public void SendFriendRequest_UnknownResult_ThrowsArgumentOutOfRangeException()
    {
        _service.SendFriendRequest(default, default).ReturnsForAnyArgs(UnknownResult);

        Action sendFriendRequest = () => _friendClient.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<ArgumentOutOfRangeException>(sendFriendRequest);
    }

    [Fact]
    public void ListFriendRequests_NullSessionToken_ThrowsArgumentNullException()
    {
        Action listFriendRequests = () => _friendClient.ListFriendRequests(null!);

        Assert.Throws<ArgumentNullException>("sessionToken", listFriendRequests);
    }

    [Fact]
    public void ListFriendRequests_AnyToken_SendsTheSessionToken()
    {
        _friendClient.ListFriendRequests(SessionToken);

        _service.Received(1).ListFriendRequests(SessionToken);
    }

    [Fact]
    public void ListFriendRequests_ReceivedRequest_KeepsTheRequest()
    {
        _service.ListFriendRequests(default)
            .ReturnsForAnyArgs(new FriendRequestList { ReceivedRequests = [CreateRequestEntry()] });

        FriendRequestListing listing = _friendClient.ListFriendRequests(SessionToken);

        Assert.Equal(CreateExpectedRequest(), listing.ReceivedRequests[0]);
    }

    [Fact]
    public void ListFriendRequests_SentRequest_KeepsTheRequest()
    {
        _service.ListFriendRequests(default)
            .ReturnsForAnyArgs(new FriendRequestList { SentRequests = [CreateRequestEntry()] });

        FriendRequestListing listing = _friendClient.ListFriendRequests(SessionToken);

        Assert.Equal(CreateExpectedRequest(), listing.SentRequests[0]);
    }

    [Fact]
    public void ListFriendRequests_NullSentRequests_ReturnsEmptySent()
    {
        _service.ListFriendRequests(default)
            .ReturnsForAnyArgs(new FriendRequestList { ReceivedRequests = [CreateRequestEntry()] });

        FriendRequestListing listing = _friendClient.ListFriendRequests(SessionToken);

        Assert.Empty(listing.SentRequests);
    }

    [Fact]
    public void ListFriendRequests_AnyList_KeepsListedAt()
    {
        _service.ListFriendRequests(default).ReturnsForAnyArgs(new FriendRequestList { ListedAt = _listedAt });

        FriendRequestListing listing = _friendClient.ListFriendRequests(SessionToken);

        Assert.Equal(_listedAt, listing.ListedAt);
    }

    [Fact]
    public void AcceptFriendRequest_NullSessionToken_ThrowsArgumentNullException()
    {
        Action acceptFriendRequest = () => _friendClient.AcceptFriendRequest(null!, FriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", acceptFriendRequest);
    }

    [Fact]
    public void AcceptFriendRequest_NullRequesterCode_ThrowsArgumentNullException()
    {
        Action acceptFriendRequest = () => _friendClient.AcceptFriendRequest(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("requesterFriendCode", acceptFriendRequest);
    }

    [Fact]
    public void AcceptFriendRequest_AnyRequester_SendsTokenAndCode()
    {
        _friendClient.AcceptFriendRequest(SessionToken, FriendCode);

        _service.Received(1).AcceptFriendRequest(SessionToken, FriendCode);
    }

    [Fact]
    public void RejectFriendRequest_NullSessionToken_ThrowsArgumentNullException()
    {
        Action rejectFriendRequest = () => _friendClient.RejectFriendRequest(null!, FriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", rejectFriendRequest);
    }

    [Fact]
    public void RejectFriendRequest_NullRequesterCode_ThrowsArgumentNullException()
    {
        Action rejectFriendRequest = () => _friendClient.RejectFriendRequest(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("requesterFriendCode", rejectFriendRequest);
    }

    [Fact]
    public void RejectFriendRequest_AnyRequester_SendsTokenAndCode()
    {
        _friendClient.RejectFriendRequest(SessionToken, FriendCode);

        _service.Received(1).RejectFriendRequest(SessionToken, FriendCode);
    }

    [Fact]
    public void CancelFriendRequest_NullSessionToken_ThrowsArgumentNullException()
    {
        Action cancelFriendRequest = () => _friendClient.CancelFriendRequest(null!, FriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", cancelFriendRequest);
    }

    [Fact]
    public void CancelFriendRequest_NullRecipientCode_ThrowsArgumentNullException()
    {
        Action cancelFriendRequest = () => _friendClient.CancelFriendRequest(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("recipientFriendCode", cancelFriendRequest);
    }

    [Fact]
    public void CancelFriendRequest_AnyRecipient_SendsTokenAndCode()
    {
        _friendClient.CancelFriendRequest(SessionToken, FriendCode);

        _service.Received(1).CancelFriendRequest(SessionToken, FriendCode);
    }

    [Fact]
    public void RemoveFriend_NullSessionToken_ThrowsArgumentNullException()
    {
        Action removeFriend = () => _friendClient.RemoveFriend(null!, FriendCode);

        Assert.Throws<ArgumentNullException>("sessionToken", removeFriend);
    }

    [Fact]
    public void RemoveFriend_NullFriendCode_ThrowsArgumentNullException()
    {
        Action removeFriend = () => _friendClient.RemoveFriend(SessionToken, null!);

        Assert.Throws<ArgumentNullException>("friendCode", removeFriend);
    }

    [Fact]
    public void RemoveFriend_AnyFriend_SendsTokenAndCode()
    {
        _friendClient.RemoveFriend(SessionToken, FriendCode);

        _service.Received(1).RemoveFriend(SessionToken, FriendCode);
    }

    private static PlayerTag CreateFriendTag()
    {
        return new PlayerTag(FriendNickname, FriendCode);
    }

    private static FriendList CreateFriendList(PresenceState presence)
    {
        var entry = new FriendListEntry
        {
            Nickname = FriendNickname,
            FriendCode = FriendCode,
            Presence = presence,
            LastSeenAt = _lastSeenAt,
        };
        var list = new FriendList
        {
            OwnFriendCode = OwnFriendCode,
            Friends = [entry],
            ListedAt = _listedAt,
        };
        return list;
    }

    private static PlayerSearchEntry CreateSearchEntry(PlayerRelationship relationship)
    {
        var entry = new PlayerSearchEntry
        {
            Nickname = FriendNickname,
            FriendCode = FriendCode,
            Relationship = relationship,
        };
        return entry;
    }

    private static FriendRequestEntry CreateRequestEntry()
    {
        var entry = new FriendRequestEntry
        {
            Nickname = FriendNickname,
            FriendCode = FriendCode,
            RequestedAt = _requestedAt,
            ExpiresAt = _expiresAt,
        };
        return entry;
    }

    private static PendingFriendRequest CreateExpectedRequest()
    {
        return new PendingFriendRequest(CreateFriendTag(), _requestedAt, _expiresAt);
    }
}
