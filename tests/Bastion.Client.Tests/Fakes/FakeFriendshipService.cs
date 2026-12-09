using System;
using Bastion.Contracts.Friends;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeFriendshipService : IFriendshipService
{
    public FakeFriendshipService()
    {
        ListAnswer = new FriendList();
        SearchAnswer = [];
        RequestListAnswer = new FriendRequestList();
    }

    public FriendList ListAnswer { get; set; }

    public PlayerSearchEntry[] SearchAnswer { get; set; }

    public FriendRequestResult RequestResultAnswer { get; set; }

    public FriendRequestList RequestListAnswer { get; set; }

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public string? ReceivedText { get; private set; }

    public string? ReceivedFriendCode { get; private set; }

    public FriendList ListFriends(string? sessionToken)
    {
        Receive(nameof(ListFriends), sessionToken);
        return ListAnswer;
    }

    public PlayerSearchEntry[] SearchPlayers(string? sessionToken, string? text)
    {
        ReceivedText = text;
        Receive(nameof(SearchPlayers), sessionToken);
        return SearchAnswer;
    }

    public FriendRequestResult SendFriendRequest(string? sessionToken, string? friendCode)
    {
        ReceivedFriendCode = friendCode;
        Receive(nameof(SendFriendRequest), sessionToken);
        return RequestResultAnswer;
    }

    public FriendRequestList ListFriendRequests(string? sessionToken)
    {
        Receive(nameof(ListFriendRequests), sessionToken);
        return RequestListAnswer;
    }

    public void AcceptFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        ReceivedFriendCode = requesterFriendCode;
        Receive(nameof(AcceptFriendRequest), sessionToken);
    }

    public void RejectFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        ReceivedFriendCode = requesterFriendCode;
        Receive(nameof(RejectFriendRequest), sessionToken);
    }

    public void CancelFriendRequest(string? sessionToken, string? recipientFriendCode)
    {
        ReceivedFriendCode = recipientFriendCode;
        Receive(nameof(CancelFriendRequest), sessionToken);
    }

    public void RemoveFriend(string? sessionToken, string? friendCode)
    {
        ReceivedFriendCode = friendCode;
        Receive(nameof(RemoveFriend), sessionToken);
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
