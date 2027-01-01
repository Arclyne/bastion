using System;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Server.Host.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Host.Tests;

public sealed class TestPeriodicReviewService : IDisposable
{
    private const int TwoReviews = 2;
    private const int MaximumWaitSteps = 200;
    private const int WaitStepMilliseconds = 10;

    private static readonly DateTime _now = new(2026, 12, 31, 18, 0, 0, DateTimeKind.Utc);

    private readonly ManualTimeProvider _timeProvider = new(_now);
    private readonly FailingReviewService _reviewService;

    public TestPeriodicReviewService()
    {
        _reviewService = new FailingReviewService(_timeProvider);
    }

    public void Dispose()
    {
        _reviewService.Dispose();
    }

    [Fact]
    public async Task StartAsync_ReviewFails_RunsTheNextOne()
    {
        await _reviewService.StartAsync(TestContext.Current.CancellationToken);
        ManualTimer timer = await _timeProvider.WaitForTimerAsync();

        await FireUntilReviewed(timer, TwoReviews);

        Assert.Equal(TwoReviews, _reviewService.ReviewCount);
    }

    private async Task FireUntilReviewed(ManualTimer timer, int reviewCount)
    {
        for (int step = 0; step < MaximumWaitSteps && _reviewService.ReviewCount < reviewCount; step++)
        {
            timer.Fire();
            await Task.Delay(WaitStepMilliseconds, TestContext.Current.CancellationToken);
        }

        await HostedServiceStopper.StopAsync(_reviewService);
    }

    private sealed class FailingReviewService : PeriodicReviewService
    {
        private const int IntervalSeconds = 1;
        private const string FailureMessage = "The review failed in a way nobody expected.";

        private int _reviewCount;

        public FailingReviewService(TimeProvider timeProvider)
            : base(TimeSpan.FromSeconds(IntervalSeconds), timeProvider)
        {
        }

        public int ReviewCount => Volatile.Read(ref _reviewCount);

        protected override void Review(DateTime now)
        {
            int reviewCount = Interlocked.Increment(ref _reviewCount);
            if (reviewCount < TwoReviews)
            {
                throw new InvalidOperationException(FailureMessage);
            }
        }
    }
}
