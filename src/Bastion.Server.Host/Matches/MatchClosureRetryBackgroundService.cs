using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Server.Application.Matches.Closure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Server.Host.Matches;

/// <inheritdoc/>
public sealed class MatchClosureRetryBackgroundService : BackgroundService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public MatchClosureRetryBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_reviewInterval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            RetryDueClosuresInScope();
        }
    }

    private void RetryDueClosuresInScope()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IMatchClosureRetryService retryService = scope.ServiceProvider.GetRequiredService<IMatchClosureRetryService>();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        retryService.RetryDueClosures(now);
    }
}
