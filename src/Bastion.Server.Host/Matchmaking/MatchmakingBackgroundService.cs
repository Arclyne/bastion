using System;
using Bastion.Server.Application.Matchmaking.Pool;

namespace Bastion.Server.Host.Matchmaking;

/// <inheritdoc/>
public sealed class MatchmakingBackgroundService : PeriodicReviewService
{
    private const int ReviewIntervalSeconds = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromSeconds(ReviewIntervalSeconds);

    private readonly IMatchmakingDispatcher _matchmakingDispatcher;

    public MatchmakingBackgroundService(IMatchmakingDispatcher matchmakingDispatcher, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(matchmakingDispatcher);

        _matchmakingDispatcher = matchmakingDispatcher;
    }

    protected override void Review(DateTime now)
    {
        _matchmakingDispatcher.ReviewAndNotify(now);
    }
}
