using System;
using System.Linq;
using Bastion.Contracts.Friends;
using Bastion.Contracts.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Friends;
using Bastion.Server.Host.Tests.Fakes;
using CoreWCF;
using Microsoft.EntityFrameworkCore;
using Xunit;
using FriendEntrySummary = (string? Nickname, string? FriendCode, Bastion.Contracts.Friends.PresenceState Presence, System.DateTime? LastSeenAt);
using RequestSummary = (string? Nickname, string? FriendCode, System.DateTime RequestedAt, System.DateTime ExpiresAt);

namespace Bastion.Server.Host.Tests.Friends;

public sealed class TestFriendshipService
{
    private const string SessionToken = "open-session-token";
    private const string OwnFriendCode = "LQU8VN";
    private const string FriendCode = "MRT4KQ";
    private const string FriendNickname = "marta_muros";
    private const string OtherFriendCode = "PDR7ZX";
    private const string OtherNickname = "pedro_rocas";
    private const string SearchText = "mar";
    private const int FriendAccountId = 9;
    private const int OtherAccountId = 11;
    private const FriendshipRejection UnknownRejection = (FriendshipRejection)99;
    private const FriendRequestOutcome UnknownOutcome = (FriendRequestOutcome)99;
    private const FriendPresence UnknownPresence = (FriendPresence)99;
    private const FriendRelationship UnknownRelationship = (FriendRelationship)99;
    private const int OneCall = 1;

    private static readonly DateTime _now = new(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _lastSeenAt = new(2026, 12, 8, 21, 30, 0, DateTimeKind.Utc);
    private static readonly DateTime _requestedAt = new(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _expiresAt = new(2026, 12, 16, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _otherRequestedAt = new(2026, 12, 9, 11, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _otherExpiresAt = new(2026, 12, 16, 11, 0, 0, DateTimeKind.Utc);
    private static readonly PlayerIdentity _friend = new(FriendAccountId, FriendNickname, FriendCode);
    private static readonly PlayerIdentity _other = new(OtherAccountId, OtherNickname, OtherFriendCode);

    private readonly FakeFriendListService _friendListService = new();
    private readonly FakeFriendRequestService _friendRequestService = new();
    private readonly FriendshipService _friendshipService;

    public TestFriendshipService()
    {
        var clock = new FixedTimeProvider(_now);
        _friendshipService = new FriendshipService(_friendListService, _friendRequestService, clock);
    }

    public static TheoryData<FriendshipRejection, FriendshipRejectionReason> Rejections => new()
    {
        { FriendshipRejection.PlayerNotFound, FriendshipRejectionReason.PlayerNotFound },
        { FriendshipRejection.OwnAccount, FriendshipRejectionReason.OwnAccount },
        { FriendshipRejection.AlreadyFriends, FriendshipRejectionReason.AlreadyFriends },
        { FriendshipRejection.RequestAlreadySent, FriendshipRejectionReason.RequestAlreadySent },
        { FriendshipRejection.FriendLimitReached, FriendshipRejectionReason.FriendLimitReached },
        { FriendshipRejection.RecipientFriendLimitReached, FriendshipRejectionReason.RecipientFriendLimitReached },
        { FriendshipRejection.RequestNotFound, FriendshipRejectionReason.RequestNotFound },
        { FriendshipRejection.NotFriends, FriendshipRejectionReason.NotFriends },
    };

    public static TheoryData<FriendRelationship, PlayerRelationship> Relationships => new()
    {
        { FriendRelationship.None, PlayerRelationship.NotRelated },
        { FriendRelationship.RequestSent, PlayerRelationship.RequestSent },
        { FriendRelationship.RequestReceived, PlayerRelationship.RequestReceived },
        { FriendRelationship.AlreadyFriends, PlayerRelationship.Friends },
        { FriendRelationship.OwnAccount, PlayerRelationship.Self },
    };

    public static TheoryData<FriendRequestOutcome, FriendRequestResult> Outcomes => new()
    {
        { FriendRequestOutcome.RequestSent, FriendRequestResult.RequestSent },
        { FriendRequestOutcome.FriendshipStarted, FriendRequestResult.FriendshipStarted },
    };

    [Fact]
    public void ListFriends_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _friendshipService.ListFriends(SessionToken);

        Assert.Equal((SessionToken, _now), (_friendListService.ReceivedSessionToken, _friendListService.ReceivedNow));
    }

    [Fact]
    public void ListFriends_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action listFriends = () => _friendshipService.ListFriends(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(listFriends);
    }

    [Fact]
    public void ListFriends_InvalidSession_ThrowsInvalidSessionFault()
    {
        _friendListService.Failure = new InvalidSessionException();

        Action listFriends = () => _friendshipService.ListFriends(SessionToken);

        Assert.Throws<FaultException<InvalidSessionFault>>(listFriends);
    }

    [Fact]
    public void ListFriends_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendListService.Failure = new GuestAccountException();

        Action listFriends = () => _friendshipService.ListFriends(SessionToken);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(listFriends));
    }

    [Fact]
    public void ListFriends_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendListService.Failure = new FakeDbException();

        Action listFriends = () => _friendshipService.ListFriends(SessionToken);

        Assert.Throws<FaultException>(listFriends);
    }

    [Fact]
    public void ListFriends_DatabaseFailure_KeepsDatabaseMessageOut()
    {
        _friendListService.Failure = new FakeDbException();
        Action listFriends = () => _friendshipService.ListFriends(SessionToken);

        Exception? exception = Record.Exception(listFriends);

        Assert.DoesNotContain(FakeDbException.UnreachableDatabaseMessage, exception?.Message);
    }

    [Fact]
    public void ListFriends_Roster_ReturnsSameOwnCodeAndListTime()
    {
        _friendListService.RosterAnswer = new FriendRoster(OwnFriendCode, [], _now);

        FriendList friendList = _friendshipService.ListFriends(SessionToken);

        Assert.Equal((OwnFriendCode, _now), (friendList.OwnFriendCode, friendList.ListedAt));
    }

    [Fact]
    public void ListFriends_Roster_ReturnsSameFriendsInOrder()
    {
        FriendStatus[] friends =
        [
            new(new FriendSummary(_friend, lastSeenAt: null), FriendPresence.Connected),
            new(new FriendSummary(_other, _lastSeenAt), FriendPresence.Disconnected),
        ];
        _friendListService.RosterAnswer = new FriendRoster(OwnFriendCode, friends, _now);
        FriendEntrySummary[] expectedFriends =
        [
            (FriendNickname, FriendCode, PresenceState.Connected, null),
            (OtherNickname, OtherFriendCode, PresenceState.Disconnected, _lastSeenAt),
        ];

        FriendList friendList = _friendshipService.ListFriends(SessionToken);

        Assert.Equal(expectedFriends, SummarizeFriends(friendList));
    }

    [Fact]
    public void ListFriends_UnknownPresence_ThrowsArgumentOutOfRangeException()
    {
        FriendStatus[] friends = [new(new FriendSummary(_friend, lastSeenAt: null), UnknownPresence)];
        _friendListService.RosterAnswer = new FriendRoster(OwnFriendCode, friends, _now);

        Action listFriends = () => _friendshipService.ListFriends(SessionToken);

        Assert.Throws<ArgumentOutOfRangeException>(listFriends);
    }

    [Fact]
    public void SearchPlayers_Text_AsksWithSameTokenTextAndClockTime()
    {
        _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Equal((SessionToken, SearchText, _now), SummarizeSearchRequest());
    }

    [Fact]
    public void SearchPlayers_NullText_AsksWithEmptyText()
    {
        _friendshipService.SearchPlayers(SessionToken, null);

        Assert.Equal(string.Empty, _friendRequestService.ReceivedText);
    }

    [Fact]
    public void SearchPlayers_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action searchPlayers = () => _friendshipService.SearchPlayers(null, SearchText);

        Assert.Throws<FaultException<InvalidSessionFault>>(searchPlayers);
    }

    [Fact]
    public void SearchPlayers_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendRequestService.Failure = new GuestAccountException();

        Action searchPlayers = () => _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(searchPlayers));
    }

    [Fact]
    public void SearchPlayers_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new FakeDbException();

        Action searchPlayers = () => _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Throws<FaultException>(searchPlayers);
    }

    [Theory]
    [MemberData(nameof(Relationships))]
    public void SearchPlayers_Relationship_ReturnsSameRelationship(
        FriendRelationship relationship,
        PlayerRelationship expectedRelationship)
    {
        _friendRequestService.SearchResultsAnswer = [new PlayerSearchResult(_friend, relationship)];

        PlayerSearchEntry[] entries = _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Equal(expectedRelationship, entries.Single().Relationship);
    }

    [Fact]
    public void SearchPlayers_UnknownRelationship_ThrowsArgumentOutOfRangeException()
    {
        _friendRequestService.SearchResultsAnswer = [new PlayerSearchResult(_friend, UnknownRelationship)];

        Action searchPlayers = () => _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Throws<ArgumentOutOfRangeException>(searchPlayers);
    }

    [Fact]
    public void SearchPlayers_Results_ReturnsSamePlayersInOrder()
    {
        _friendRequestService.SearchResultsAnswer =
        [
            new PlayerSearchResult(_friend, FriendRelationship.None),
            new PlayerSearchResult(_other, FriendRelationship.None),
        ];
        (string?, string?)[] expectedPlayers = [(FriendNickname, FriendCode), (OtherNickname, OtherFriendCode)];

        PlayerSearchEntry[] entries = _friendshipService.SearchPlayers(SessionToken, SearchText);

        Assert.Equal(expectedPlayers, SummarizePlayers(entries));
    }

    [Fact]
    public void SendFriendRequest_FriendCode_SendsWithSameTokenCodeAndClockTime()
    {
        _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeRequestServiceCall(_friendRequestService.SendCallCount));
    }

    [Fact]
    public void SendFriendRequest_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_NullFriendCode_ThrowsPlayerNotFoundRejection()
    {
        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, null);

        Assert.Equal(FriendshipRejectionReason.PlayerNotFound, RecordRejectionReason(sendFriendRequest));
    }

    [Fact]
    public void SendFriendRequest_InvalidSession_ThrowsInvalidSessionFault()
    {
        _friendRequestService.Failure = new InvalidSessionException();

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendRequestService.Failure = new GuestAccountException();

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(sendFriendRequest));
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public void SendFriendRequest_Rejected_ThrowsSameReason(
        FriendshipRejection rejection,
        FriendshipRejectionReason expectedReason)
    {
        _friendRequestService.Failure = new FriendshipRejectedException(rejection);

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Equal(expectedReason, RecordRejectionReason(sendFriendRequest));
    }

    [Fact]
    public void SendFriendRequest_UnknownRejection_ThrowsArgumentOutOfRangeException()
    {
        _friendRequestService.Failure = new FriendshipRejectedException(UnknownRejection);

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<ArgumentOutOfRangeException>(sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_SaveFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new DbUpdateException();

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException>(sendFriendRequest);
    }

    [Fact]
    public void SendFriendRequest_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new FakeDbException();

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException>(sendFriendRequest);
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public void SendFriendRequest_Outcome_ReturnsSameResult(FriendRequestOutcome outcome, FriendRequestResult expectedResult)
    {
        _friendRequestService.OutcomeAnswer = outcome;

        FriendRequestResult result = _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Equal(expectedResult, result);
    }

    [Fact]
    public void SendFriendRequest_UnknownOutcome_ThrowsArgumentOutOfRangeException()
    {
        _friendRequestService.OutcomeAnswer = UnknownOutcome;

        Action sendFriendRequest = () => _friendshipService.SendFriendRequest(SessionToken, FriendCode);

        Assert.Throws<ArgumentOutOfRangeException>(sendFriendRequest);
    }

    [Fact]
    public void ListFriendRequests_SessionToken_AsksWithSameTokenAndClockTime()
    {
        _friendshipService.ListFriendRequests(SessionToken);

        Assert.Equal((SessionToken, _now), (_friendRequestService.ReceivedSessionToken, _friendRequestService.ReceivedNow));
    }

    [Fact]
    public void ListFriendRequests_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action listFriendRequests = () => _friendshipService.ListFriendRequests(null);

        Assert.Throws<FaultException<InvalidSessionFault>>(listFriendRequests);
    }

    [Fact]
    public void ListFriendRequests_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendRequestService.Failure = new GuestAccountException();

        Action listFriendRequests = () => _friendshipService.ListFriendRequests(SessionToken);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(listFriendRequests));
    }

    [Fact]
    public void ListFriendRequests_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new FakeDbException();

        Action listFriendRequests = () => _friendshipService.ListFriendRequests(SessionToken);

        Assert.Throws<FaultException>(listFriendRequests);
    }

    [Fact]
    public void ListFriendRequests_Board_ReturnsSameReceivedRequestsInOrder()
    {
        _friendRequestService.BoardAnswer = CreateBoard();
        RequestSummary[] expectedRequests =
        [
            (FriendNickname, FriendCode, _requestedAt, _expiresAt),
            (OtherNickname, OtherFriendCode, _otherRequestedAt, _otherExpiresAt),
        ];

        FriendRequestList requestList = _friendshipService.ListFriendRequests(SessionToken);

        Assert.Equal(expectedRequests, SummarizeRequests(requestList.ReceivedRequests ?? []));
    }

    [Fact]
    public void ListFriendRequests_Board_ReturnsSameSentRequests()
    {
        _friendRequestService.BoardAnswer = CreateBoard();
        RequestSummary[] expectedRequests = [(OtherNickname, OtherFriendCode, _otherRequestedAt, _otherExpiresAt)];

        FriendRequestList requestList = _friendshipService.ListFriendRequests(SessionToken);

        Assert.Equal(expectedRequests, SummarizeRequests(requestList.SentRequests ?? []));
    }

    [Fact]
    public void ListFriendRequests_Board_ReturnsSameListTime()
    {
        _friendRequestService.BoardAnswer = CreateBoard();

        FriendRequestList requestList = _friendshipService.ListFriendRequests(SessionToken);

        Assert.Equal(_now, requestList.ListedAt);
    }

    [Fact]
    public void AcceptFriendRequest_FriendCode_AcceptsWithSameTokenCodeAndClockTime()
    {
        _friendshipService.AcceptFriendRequest(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeRequestServiceCall(_friendRequestService.AcceptCallCount));
    }

    [Fact]
    public void AcceptFriendRequest_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action acceptFriendRequest = () => _friendshipService.AcceptFriendRequest(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(acceptFriendRequest);
    }

    [Fact]
    public void AcceptFriendRequest_NullFriendCode_ThrowsRequestNotFoundRejection()
    {
        Action acceptFriendRequest = () => _friendshipService.AcceptFriendRequest(SessionToken, null);

        Assert.Equal(FriendshipRejectionReason.RequestNotFound, RecordRejectionReason(acceptFriendRequest));
    }

    [Fact]
    public void AcceptFriendRequest_FriendLimitReached_ThrowsFriendLimitRejection()
    {
        _friendRequestService.Failure = new FriendshipRejectedException(FriendshipRejection.FriendLimitReached);

        Action acceptFriendRequest = () => _friendshipService.AcceptFriendRequest(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.FriendLimitReached, RecordRejectionReason(acceptFriendRequest));
    }

    [Fact]
    public void AcceptFriendRequest_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendRequestService.Failure = new GuestAccountException();

        Action acceptFriendRequest = () => _friendshipService.AcceptFriendRequest(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(acceptFriendRequest));
    }

    [Fact]
    public void AcceptFriendRequest_SaveFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new DbUpdateException();

        Action acceptFriendRequest = () => _friendshipService.AcceptFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException>(acceptFriendRequest);
    }

    [Fact]
    public void RejectFriendRequest_FriendCode_RejectsWithSameTokenCodeAndClockTime()
    {
        _friendshipService.RejectFriendRequest(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeRequestServiceCall(_friendRequestService.RejectCallCount));
    }

    [Fact]
    public void RejectFriendRequest_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action rejectFriendRequest = () => _friendshipService.RejectFriendRequest(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(rejectFriendRequest);
    }

    [Fact]
    public void RejectFriendRequest_NullFriendCode_ThrowsRequestNotFoundRejection()
    {
        Action rejectFriendRequest = () => _friendshipService.RejectFriendRequest(SessionToken, null);

        Assert.Equal(FriendshipRejectionReason.RequestNotFound, RecordRejectionReason(rejectFriendRequest));
    }

    [Fact]
    public void RejectFriendRequest_RequestNotFound_ThrowsRequestNotFoundRejection()
    {
        _friendRequestService.Failure = new FriendshipRejectedException(FriendshipRejection.RequestNotFound);

        Action rejectFriendRequest = () => _friendshipService.RejectFriendRequest(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.RequestNotFound, RecordRejectionReason(rejectFriendRequest));
    }

    [Fact]
    public void RejectFriendRequest_SaveFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new DbUpdateException();

        Action rejectFriendRequest = () => _friendshipService.RejectFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException>(rejectFriendRequest);
    }

    [Fact]
    public void CancelFriendRequest_FriendCode_CancelsWithSameTokenCodeAndClockTime()
    {
        _friendshipService.CancelFriendRequest(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now, OneCall), SummarizeRequestServiceCall(_friendRequestService.CancelCallCount));
    }

    [Fact]
    public void CancelFriendRequest_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action cancelFriendRequest = () => _friendshipService.CancelFriendRequest(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(cancelFriendRequest);
    }

    [Fact]
    public void CancelFriendRequest_NullFriendCode_ThrowsRequestNotFoundRejection()
    {
        Action cancelFriendRequest = () => _friendshipService.CancelFriendRequest(SessionToken, null);

        Assert.Equal(FriendshipRejectionReason.RequestNotFound, RecordRejectionReason(cancelFriendRequest));
    }

    [Fact]
    public void CancelFriendRequest_RequestNotFound_ThrowsRequestNotFoundRejection()
    {
        _friendRequestService.Failure = new FriendshipRejectedException(FriendshipRejection.RequestNotFound);

        Action cancelFriendRequest = () => _friendshipService.CancelFriendRequest(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.RequestNotFound, RecordRejectionReason(cancelFriendRequest));
    }

    [Fact]
    public void CancelFriendRequest_DatabaseFailure_ThrowsUntypedFault()
    {
        _friendRequestService.Failure = new FakeDbException();

        Action cancelFriendRequest = () => _friendshipService.CancelFriendRequest(SessionToken, FriendCode);

        Assert.Throws<FaultException>(cancelFriendRequest);
    }

    [Fact]
    public void RemoveFriend_FriendCode_AsksWithSameTokenCodeAndClockTime()
    {
        _friendshipService.RemoveFriend(SessionToken, FriendCode);

        Assert.Equal((SessionToken, FriendCode, _now), SummarizeRemoveRequest());
    }

    [Fact]
    public void RemoveFriend_NullSessionToken_ThrowsInvalidSessionFault()
    {
        Action removeFriend = () => _friendshipService.RemoveFriend(null, FriendCode);

        Assert.Throws<FaultException<InvalidSessionFault>>(removeFriend);
    }

    [Fact]
    public void RemoveFriend_NullFriendCode_ThrowsNotFriendsRejection()
    {
        Action removeFriend = () => _friendshipService.RemoveFriend(SessionToken, null);

        Assert.Equal(FriendshipRejectionReason.NotFriends, RecordRejectionReason(removeFriend));
    }

    [Fact]
    public void RemoveFriend_NotFriends_ThrowsNotFriendsRejection()
    {
        _friendListService.Failure = new FriendshipRejectedException(FriendshipRejection.NotFriends);

        Action removeFriend = () => _friendshipService.RemoveFriend(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.NotFriends, RecordRejectionReason(removeFriend));
    }

    [Fact]
    public void RemoveFriend_GuestAccount_ThrowsGuestAccountRejection()
    {
        _friendListService.Failure = new GuestAccountException();

        Action removeFriend = () => _friendshipService.RemoveFriend(SessionToken, FriendCode);

        Assert.Equal(FriendshipRejectionReason.GuestAccount, RecordRejectionReason(removeFriend));
    }

    [Fact]
    public void RemoveFriend_SaveFailure_ThrowsUntypedFault()
    {
        _friendListService.Failure = new DbUpdateException();

        Action removeFriend = () => _friendshipService.RemoveFriend(SessionToken, FriendCode);

        Assert.Throws<FaultException>(removeFriend);
    }

    private static FriendRequestBoard CreateBoard()
    {
        FriendRequestSummary[] receivedRequests =
        [
            new(_friend, _requestedAt, _expiresAt),
            new(_other, _otherRequestedAt, _otherExpiresAt),
        ];
        FriendRequestSummary[] sentRequests = [new(_other, _otherRequestedAt, _otherExpiresAt)];
        return new FriendRequestBoard(receivedRequests, sentRequests, _now);
    }

    private static FriendshipRejectionReason? RecordRejectionReason(Action operation)
    {
        Exception? exception = Record.Exception(operation);
        var rejection = exception as FaultException<FriendshipRejectedFault>;
        return rejection?.Detail.Reason;
    }

    private static FriendEntrySummary[] SummarizeFriends(FriendList friendList)
    {
        FriendListEntry[] friends = friendList.Friends ?? [];
        return
        [
            .. friends
                .Select(friend => (friend.Nickname, friend.FriendCode, friend.Presence, friend.LastSeenAt)),
        ];
    }

    private static (string?, string?)[] SummarizePlayers(PlayerSearchEntry[] entries)
    {
        return
        [
            .. entries
                .Select(entry => (entry.Nickname, entry.FriendCode)),
        ];
    }

    private static RequestSummary[] SummarizeRequests(FriendRequestEntry[] requests)
    {
        return
        [
            .. requests
                .Select(request => (request.Nickname, request.FriendCode, request.RequestedAt, request.ExpiresAt)),
        ];
    }

    private (string, string, DateTime) SummarizeSearchRequest()
    {
        return (_friendRequestService.ReceivedSessionToken, _friendRequestService.ReceivedText, _friendRequestService.ReceivedNow);
    }

    private (string, string, DateTime, int) SummarizeRequestServiceCall(int callCount)
    {
        return (_friendRequestService.ReceivedSessionToken, _friendRequestService.ReceivedFriendCode, _friendRequestService.ReceivedNow, callCount);
    }

    private (string, string, DateTime) SummarizeRemoveRequest()
    {
        return (_friendListService.ReceivedSessionToken, _friendListService.ReceivedFriendCode, _friendListService.ReceivedNow);
    }
}
