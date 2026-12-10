using System;
using System.Collections.Generic;
using Bastion.Contracts.Friends;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Friends.Requests;
using Bastion.Server.Application.Friends.Roster;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.Friends;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class FriendshipService : IFriendshipService
{
    private readonly IFriendListService _friendListService;
    private readonly IFriendRequestService _friendRequestService;
    private readonly TimeProvider _timeProvider;

    public FriendshipService(
        IFriendListService friendListService,
        IFriendRequestService friendRequestService,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(friendListService);
        ArgumentNullException.ThrowIfNull(friendRequestService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _friendListService = friendListService;
        _friendRequestService = friendRequestService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public FriendList ListFriends(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<FriendRoster> listFriends = () => _friendListService.ListFriends(token, GetUtcNow());
        FriendRoster roster = TranslateFriendshipFailures(listFriends);
        return FriendshipTranslator.ToFriendList(roster);
    }

    /// <inheritdoc/>
    public PlayerSearchEntry[] SearchPlayers(string? sessionToken, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string searchText = text ?? string.Empty;
        Func<IReadOnlyList<PlayerSearchResult>> searchPlayers =
            () => _friendRequestService.SearchPlayers(token, searchText, GetUtcNow());
        IReadOnlyList<PlayerSearchResult> results = TranslateFriendshipFailures(searchPlayers);
        return FriendshipTranslator.ToSearchEntries(results);
    }

    /// <inheritdoc/>
    public FriendRequestResult SendFriendRequest(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(friendCode, FriendshipRejection.PlayerNotFound);
        Func<FriendRequestOutcome> sendFriendRequest =
            () => _friendRequestService.SendFriendRequest(token, recipientCode, GetUtcNow());
        FriendRequestOutcome outcome = TranslateFriendshipFailures(sendFriendRequest);
        return FriendshipTranslator.ToFriendRequestResult(outcome);
    }

    /// <inheritdoc/>
    public FriendRequestList ListFriendRequests(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<FriendRequestBoard> listFriendRequests =
            () => _friendRequestService.ListFriendRequests(token, GetUtcNow());
        FriendRequestBoard board = TranslateFriendshipFailures(listFriendRequests);
        return FriendshipTranslator.ToFriendRequestList(board);
    }

    /// <inheritdoc/>
    public void AcceptFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string requesterCode = RequireFriendCode(requesterFriendCode, FriendshipRejection.RequestNotFound);
        Action acceptFriendRequest = () => _friendRequestService.AcceptFriendRequest(token, requesterCode, GetUtcNow());
        TranslateFriendshipFailures(acceptFriendRequest);
    }

    /// <inheritdoc/>
    public void RejectFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string requesterCode = RequireFriendCode(requesterFriendCode, FriendshipRejection.RequestNotFound);
        Action rejectFriendRequest = () => _friendRequestService.RejectFriendRequest(token, requesterCode, GetUtcNow());
        TranslateFriendshipFailures(rejectFriendRequest);
    }

    /// <inheritdoc/>
    public void CancelFriendRequest(string? sessionToken, string? recipientFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(recipientFriendCode, FriendshipRejection.RequestNotFound);
        Action cancelFriendRequest = () => _friendRequestService.CancelFriendRequest(token, recipientCode, GetUtcNow());
        TranslateFriendshipFailures(cancelFriendRequest);
    }

    /// <inheritdoc/>
    public void RemoveFriend(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string removedFriendCode = RequireFriendCode(friendCode, FriendshipRejection.NotFriends);
        Action removeFriend = () => _friendListService.RemoveFriend(token, removedFriendCode, GetUtcNow());
        TranslateFriendshipFailures(removeFriend);
    }

    private static string RequireFriendCode(string? friendCode, FriendshipRejection rejectionWhenMissing)
    {
        if (friendCode is null)
        {
            var missingFriendCode = new FriendshipRejectedException(rejectionWhenMissing);
            throw FriendshipTranslator.ToFault(missingFriendCode);
        }

        return friendCode;
    }

    private static TResult TranslateFriendshipFailures<TResult>(Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw FriendshipTranslator.ToFault(ex);
        }
        catch (FriendshipRejectedException ex)
        {
            throw FriendshipTranslator.ToFault(ex);
        }
    }

    private static void TranslateFriendshipFailures(Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateFriendshipFailures(completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
