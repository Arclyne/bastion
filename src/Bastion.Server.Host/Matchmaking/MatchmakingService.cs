using System;
using System.Data.Common;
using Bastion.Contracts.Matchmaking;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Matchmaking;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class MatchmakingService : IMatchmakingService
{
    private const string ServerFailureReason = "The server could not start the match search.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchmakingService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public MatchmakingService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public void StartSearch(string? sessionToken, SearchOptions? options)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        SearchChoice choice = RequireChoice(options);
        Action startSearch = () => StartSearchInRequestScope(token, choice);
        TranslateMatchmakingFailures(nameof(StartSearch), startSearch);
    }

    /// <inheritdoc/>
    public void CancelSearch(string? sessionToken)
    {
        Action<string> cancelSearch = CancelSearchInRequestScope;
        LogOneWayFailures(nameof(CancelSearch), sessionToken, cancelSearch);
    }

    /// <inheritdoc/>
    public void ConfirmPresence(string? sessionToken)
    {
        Action<string> confirmPresence = ConfirmPresenceInRequestScope;
        LogOneWayFailures(nameof(ConfirmPresence), sessionToken, confirmPresence);
    }

    private static SearchChoice RequireChoice(SearchOptions? options)
    {
        if (options is null || !Enum.IsDefined(options.GameMode))
        {
            _logger.Warn("A match search arrived without a valid game mode.");
            var invalidChoice = new SearchRejectedException(SearchRejection.InvalidChoice);
            throw MatchmakingTranslator.ToFault(invalidChoice);
        }

        return MatchmakingTranslator.ToSearchChoice(options);
    }

    private void StartSearchInRequestScope(string token, SearchChoice choice)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchSearchService matchSearch = scope.ServiceProvider.GetRequiredService<IMatchSearchService>();
        matchSearch.StartSearch(token, choice, GetUtcNow());
    }

    private static void TranslateMatchmakingFailures(string operationName, Action operation)
    {
        try
        {
            operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw MatchmakingTranslator.ToFault(ex);
        }
        catch (SearchRejectedException ex)
        {
            throw MatchmakingTranslator.ToFault(ex);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"The match repository could not be read. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private void CancelSearchInRequestScope(string token)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchSearchService matchSearch = scope.ServiceProvider.GetRequiredService<IMatchSearchService>();
        matchSearch.CancelSearch(token, GetUtcNow());
    }

    private static void LogOneWayFailures(string operationName, string? sessionToken, Action<string> operation)
    {
        if (sessionToken is null)
        {
            _logger.Warn($"A one-way matchmaking request arrived without a session. Operation={operationName}");
            return;
        }

        try
        {
            operation(sessionToken);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn(
                $"A one-way matchmaking request was ignored because the session is not valid. Operation={operationName}",
                ex);
        }
        catch (DbException ex)
        {
            _logger.Error(
                $"A database command failed during a one-way matchmaking request. Operation={operationName}",
                ex);
        }
    }

    private void ConfirmPresenceInRequestScope(string token)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchSearchService matchSearch = scope.ServiceProvider.GetRequiredService<IMatchSearchService>();
        matchSearch.ConfirmPresence(token, GetUtcNow());
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
