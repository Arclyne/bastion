using System;
using Bastion.Contracts.Friends;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeFriendshipService : IFriendshipService
{
    public Exception? Failure { get; set; }

    public FriendList ListFriends(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new FriendList();
    }

    public PlayerSearchEntry[] SearchPlayers(string? sessionToken, string? text)
    {
        ThrowFailureIfSet();
        return [];
    }

    public FriendRequestResult SendFriendRequest(string? sessionToken, string? friendCode)
    {
        ThrowFailureIfSet();
        return new FriendRequestResult();
    }

    public FriendRequestList ListFriendRequests(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new FriendRequestList();
    }

    public void AcceptFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        ThrowFailureIfSet();
    }

    public void RejectFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        ThrowFailureIfSet();
    }

    public void CancelFriendRequest(string? sessionToken, string? recipientFriendCode)
    {
        ThrowFailureIfSet();
    }

    public void RemoveFriend(string? sessionToken, string? friendCode)
    {
        ThrowFailureIfSet();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
