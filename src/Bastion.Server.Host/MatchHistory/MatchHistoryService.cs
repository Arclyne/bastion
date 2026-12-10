using System;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.MatchHistory;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class MatchHistoryService : IMatchHistoryService
{
    private readonly IPlayedMatchService _playedMatchService;
    private readonly TimeProvider _timeProvider;

    public MatchHistoryService(IPlayedMatchService playedMatchService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(playedMatchService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _playedMatchService = playedMatchService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public MatchHistoryPage ListMatchHistory(string? sessionToken, MatchHistorySelection? selection)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        PlayedMatchSelection playedMatchSelection = MatchHistoryTranslator.RequireSelection(selection);
        Func<PlayedMatchPage> listMatchHistory =
            () => _playedMatchService.ListPlayedMatches(token, playedMatchSelection, GetUtcNow());
        PlayedMatchPage page = TranslateHistoryFailures(listMatchHistory);
        return MatchHistoryTranslator.ToMatchHistoryPage(page);
    }

    private static TResult TranslateHistoryFailures<TResult>(Func<TResult> operation)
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
            throw MatchHistoryTranslator.ToFault(ex);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
