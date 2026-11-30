using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Friends;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeFriendClient : IFriendClient
{
    private const string CallNotSupported = "The tests that use this fake only call the friends service to fail.";

    public Exception? ListFailure { get; set; }

    public Exception? SearchFailure { get; set; }

    public Exception? RequestsFailure { get; set; }

    public Exception? RemoveFailure { get; set; }

    public Exception? SendFailure { get; set; }

    public FriendRequestOutcome RequestOutcome { get; set; }

    public string SentFriendCode { get; private set; } = string.Empty;

    public string AcceptedFriendCode { get; private set; } = string.Empty;

    public int ListCount { get; private set; }

    public int RequestsCount { get; private set; }

    public FriendListing ListFriends(string sessionToken)
    {
        ListCount++;
        if (ListFailure is not null)
        {
            throw ListFailure;
        }

        throw new NotSupportedException(CallNotSupported);
    }

    public IReadOnlyList<FoundPlayer> SearchPlayers(string sessionToken, string text)
    {
        if (SearchFailure is not null)
        {
            throw SearchFailure;
        }

        throw new NotSupportedException(CallNotSupported);
    }

    public FriendRequestOutcome SendFriendRequest(string sessionToken, string friendCode)
    {
        if (SendFailure is not null)
        {
            throw SendFailure;
        }

        SentFriendCode = friendCode;
        return RequestOutcome;
    }

    public FriendRequestListing ListFriendRequests(string sessionToken)
    {
        RequestsCount++;
        if (RequestsFailure is not null)
        {
            throw RequestsFailure;
        }

        throw new NotSupportedException(CallNotSupported);
    }

    public void AcceptFriendRequest(string sessionToken, string requesterFriendCode)
    {
        AcceptedFriendCode = requesterFriendCode;
    }

    public void RejectFriendRequest(string sessionToken, string requesterFriendCode)
    {
        throw new NotSupportedException(CallNotSupported);
    }

    public void CancelFriendRequest(string sessionToken, string recipientFriendCode)
    {
        throw new NotSupportedException(CallNotSupported);
    }

    public void RemoveFriend(string sessionToken, string friendCode)
    {
        if (RemoveFailure is not null)
        {
            throw RemoveFailure;
        }

        throw new NotSupportedException(CallNotSupported);
    }
}
