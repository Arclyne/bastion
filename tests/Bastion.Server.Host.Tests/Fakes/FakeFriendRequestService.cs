using System;
using System.Collections.Generic;
using Bastion.Server.Application.Friends;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeFriendRequestService : IFriendRequestService
{
    public IReadOnlyList<PlayerSearchResult> SearchResultsAnswer { get; set; } = [];

    public FriendRequestOutcome OutcomeAnswer { get; set; }

    public FriendRequestBoard BoardAnswer { get; set; } = new([], [], DateTime.MinValue);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public string ReceivedText { get; private set; } = string.Empty;

    public string ReceivedFriendCode { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public int SendCallCount { get; private set; }

    public int AcceptCallCount { get; private set; }

    public int RejectCallCount { get; private set; }

    public int CancelCallCount { get; private set; }

    public IReadOnlyList<PlayerSearchResult> SearchPlayers(string sessionToken, string text, DateTime now)
    {
        ReceivedText = text;
        RecordRequest(sessionToken, now);
        return SearchResultsAnswer;
    }

    public FriendRequestOutcome SendFriendRequest(string sessionToken, string friendCode, DateTime now)
    {
        SendCallCount++;
        RecordCodeRequest(sessionToken, friendCode, now);
        return OutcomeAnswer;
    }

    public FriendRequestBoard ListFriendRequests(string sessionToken, DateTime now)
    {
        RecordRequest(sessionToken, now);
        return BoardAnswer;
    }

    public void AcceptFriendRequest(string sessionToken, string requesterFriendCode, DateTime now)
    {
        AcceptCallCount++;
        RecordCodeRequest(sessionToken, requesterFriendCode, now);
    }

    public void RejectFriendRequest(string sessionToken, string requesterFriendCode, DateTime now)
    {
        RejectCallCount++;
        RecordCodeRequest(sessionToken, requesterFriendCode, now);
    }

    public void CancelFriendRequest(string sessionToken, string recipientFriendCode, DateTime now)
    {
        CancelCallCount++;
        RecordCodeRequest(sessionToken, recipientFriendCode, now);
    }

    private void RecordCodeRequest(string sessionToken, string friendCode, DateTime now)
    {
        ReceivedFriendCode = friendCode;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
