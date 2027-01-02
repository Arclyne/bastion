using System;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using log4net;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Matches;

/// <inheritdoc/>
public sealed class MatchClockBackgroundService : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchClockBackgroundService));

    private readonly IServiceScopeFactory _scopeFactory;

    public MatchClockBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);

        _scopeFactory = scopeFactory;
    }

    protected override void Review(DateTime now)
    {
        try
        {
            ExpireRunOutClocksInScope(now);
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error("The clocks of the matches in progress could not be reviewed; they are reviewed again.", ex);
        }
    }

    private void ExpireRunOutClocksInScope(DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchClockService clockService = scope.ServiceProvider.GetRequiredService<IMatchClockService>();
        clockService.ExpireRunOutClocks(now);
        clockService.ResolveAbsences(now);
    }
}
