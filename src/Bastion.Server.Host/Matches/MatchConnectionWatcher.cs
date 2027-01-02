using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Host.Sessions;
using log4net;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Matches;

/// <inheritdoc/>
public sealed class MatchConnectionWatcher : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchConnectionWatcher));

    private readonly INotificationChannelRegistry _channelRegistry;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<int, DateTime> _unrecordedDisconnections = new();
    private bool _isRecoveryPending = true;
    private DateTime _startedAt;

    public MatchConnectionWatcher(
        INotificationChannelRegistry channelRegistry,
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(channelRegistry);
        ArgumentNullException.ThrowIfNull(scopeFactory);

        _channelRegistry = channelRegistry;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _startedAt = GetUtcNow();
        RecoverMatchesAfterRestart(_startedAt);
        _channelRegistry.PlayerDisconnected += HandlePlayerDisconnected;
        return base.StartAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _channelRegistry.PlayerDisconnected -= HandlePlayerDisconnected;
        return base.StopAsync(cancellationToken);
    }

    protected override void Review(DateTime now)
    {
        if (_isRecoveryPending)
        {
            RecoverMatchesAfterRestart(now);
        }

        foreach (int accountId in _unrecordedDisconnections.Keys)
        {
            RecordDisconnection(accountId, now);
        }
    }

    private void RecoverMatchesAfterRestart(DateTime now)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IMatchConnectionService connectionService =
                scope.ServiceProvider.GetRequiredService<IMatchConnectionService>();
            connectionService.RecoverMatchesAfterRestart(_startedAt, now);
            _isRecoveryPending = false;
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error("The matches in progress could not be picked up after the restart; it is tried again.", ex);
        }
    }

    private void HandlePlayerDisconnected(object? sender, PlayerDisconnectedEventArgs e)
    {
        RecordDisconnection(e.AccountId, GetUtcNow());
    }

    private void RecordDisconnection(int accountId, DateTime now)
    {
        try
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            IMatchConnectionService connectionService =
                scope.ServiceProvider.GetRequiredService<IMatchConnectionService>();
            connectionService.MarkDisconnected(accountId, now);
            ForgetUnrecordedDisconnection(accountId);
        }
        catch (MatchClosurePendingException ex)
        {
            ForgetUnrecordedDisconnection(accountId);
            _logger.Info(
                "A player lost the connection when the match was already over. "
                + $"AccountId={accountId}; IncidentId={ex.IncidentId}");
        }
        catch (MatchRepositoryException ex)
        {
            KeepUnrecordedDisconnection(accountId, now, ex);
        }
    }

    private void KeepUnrecordedDisconnection(int accountId, DateTime lostAt, MatchRepositoryException failure)
    {
        if (_unrecordedDisconnections.TryAdd(accountId, lostAt))
        {
            _logger.Error(
                $"The disconnection of a player could not be recorded; it is tried again. AccountId={accountId}",
                failure);
        }
    }

    private void ForgetUnrecordedDisconnection(int accountId)
    {
        if (_unrecordedDisconnections.TryRemove(accountId, out DateTime lostAt))
        {
            _logger.Info($"A pending disconnection was settled. AccountId={accountId}; LostAt={lostAt:O}");
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
