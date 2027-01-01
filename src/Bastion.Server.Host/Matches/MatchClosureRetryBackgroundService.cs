using System;
using Bastion.Server.Application.Matches.Closure;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Matches;

/// <inheritdoc/>
public sealed class MatchClosureRetryBackgroundService : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IServiceScopeFactory _scopeFactory;

    public MatchClosureRetryBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);

        _scopeFactory = scopeFactory;
    }

    protected override void Review(DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchClosureRetryService retryService = scope.ServiceProvider.GetRequiredService<IMatchClosureRetryService>();
        retryService.RetryDueClosures(now);
    }
}
