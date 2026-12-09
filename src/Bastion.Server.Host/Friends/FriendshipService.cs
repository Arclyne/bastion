using System;
using System.Collections.Generic;
using System.Data.Common;
using Bastion.Contracts.Friends;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Host.Friends;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class FriendshipService : IFriendshipService
{
    private const string ServerFailureReason = "The server could not complete the friend operation.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(FriendshipService));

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
        Func<FriendList> listFriends = () => ListFriendsThroughApplication(token);
        return TranslateFriendshipFailures(nameof(ListFriends), listFriends);
    }

    /// <inheritdoc/>
    public PlayerSearchEntry[] SearchPlayers(string? sessionToken, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string searchText = text ?? string.Empty;
        Func<PlayerSearchEntry[]> searchPlayers = () => SearchPlayersThroughApplication(token, searchText);
        return TranslateFriendshipFailures(nameof(SearchPlayers), searchPlayers);
    }

    /// <inheritdoc/>
    public FriendRequestResult SendFriendRequest(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(friendCode, FriendshipRejection.PlayerNotFound);
        Func<FriendRequestResult> sendFriendRequest = () => SendFriendRequestThroughApplication(token, recipientCode);
        return TranslateFriendshipFailures(nameof(SendFriendRequest), sendFriendRequest);
    }

    /// <inheritdoc/>
    public FriendRequestList ListFriendRequests(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<FriendRequestList> listFriendRequests = () => ListFriendRequestsThroughApplication(token);
        return TranslateFriendshipFailures(nameof(ListFriendRequests), listFriendRequests);
    }

    /// <inheritdoc/>
    public void AcceptFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string requesterCode = RequireFriendCode(requesterFriendCode, FriendshipRejection.RequestNotFound);
        Action acceptFriendRequest = () => _friendRequestService.AcceptFriendRequest(token, requesterCode, GetUtcNow());
        TranslateFriendshipFailures(nameof(AcceptFriendRequest), acceptFriendRequest);
    }

    /// <inheritdoc/>
    public void RejectFriendRequest(string? sessionToken, string? requesterFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string requesterCode = RequireFriendCode(requesterFriendCode, FriendshipRejection.RequestNotFound);
        Action rejectFriendRequest = () => _friendRequestService.RejectFriendRequest(token, requesterCode, GetUtcNow());
        TranslateFriendshipFailures(nameof(RejectFriendRequest), rejectFriendRequest);
    }

    /// <inheritdoc/>
    public void CancelFriendRequest(string? sessionToken, string? recipientFriendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(recipientFriendCode, FriendshipRejection.RequestNotFound);
        Action cancelFriendRequest = () => _friendRequestService.CancelFriendRequest(token, recipientCode, GetUtcNow());
        TranslateFriendshipFailures(nameof(CancelFriendRequest), cancelFriendRequest);
    }

    /// <inheritdoc/>
    public void RemoveFriend(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string removedFriendCode = RequireFriendCode(friendCode, FriendshipRejection.NotFriends);
        Action removeFriend = () => _friendListService.RemoveFriend(token, removedFriendCode, GetUtcNow());
        TranslateFriendshipFailures(nameof(RemoveFriend), removeFriend);
    }

    private FriendList ListFriendsThroughApplication(string token)
    {
        FriendRoster roster = _friendListService.ListFriends(token, GetUtcNow());
        return FriendshipTranslator.ToFriendList(roster);
    }

    private PlayerSearchEntry[] SearchPlayersThroughApplication(string token, string searchText)
    {
        IReadOnlyList<PlayerSearchResult> results = _friendRequestService.SearchPlayers(token, searchText, GetUtcNow());
        return FriendshipTranslator.ToSearchEntries(results);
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

    private FriendRequestResult SendFriendRequestThroughApplication(string token, string recipientCode)
    {
        FriendRequestOutcome outcome = _friendRequestService.SendFriendRequest(token, recipientCode, GetUtcNow());
        return FriendshipTranslator.ToFriendRequestResult(outcome);
    }

    private FriendRequestList ListFriendRequestsThroughApplication(string token)
    {
        FriendRequestBoard board = _friendRequestService.ListFriendRequests(token, GetUtcNow());
        return FriendshipTranslator.ToFriendRequestList(board);
    }

    private static TResult TranslateFriendshipFailures<TResult>(string operationName, Func<TResult> operation)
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
        catch (DbUpdateException ex)
        {
            _logger.Error($"The friend operation could not be saved. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private static void TranslateFriendshipFailures(string operationName, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateFriendshipFailures(operationName, completeOperation);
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
