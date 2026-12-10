using System;
using Bastion.Contracts.Matchmaking;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Matchmaking.Search;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Matchmaking;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class MatchmakingService : IMatchmakingService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchmakingService));

    private readonly IMatchSearchService _matchSearchService;
    private readonly TimeProvider _timeProvider;

    public MatchmakingService(IMatchSearchService matchSearchService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(matchSearchService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _matchSearchService = matchSearchService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public void StartSearch(string? sessionToken, SearchOptions? options)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        SearchChoice choice = RequireChoice(options);
        Action startSearch = () => _matchSearchService.StartSearch(token, choice, GetUtcNow());
        TranslateMatchmakingFailures(startSearch);
    }

    /// <inheritdoc/>
    public void CancelSearch(string? sessionToken)
    {
        Action<string> cancelSearch = token => _matchSearchService.CancelSearch(token, GetUtcNow());
        LogOneWayFailures(nameof(CancelSearch), sessionToken, cancelSearch);
    }

    /// <inheritdoc/>
    public void ConfirmPresence(string? sessionToken)
    {
        Action<string> confirmPresence = token => _matchSearchService.ConfirmPresence(token, GetUtcNow());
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

    private static void TranslateMatchmakingFailures(Action operation)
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
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
