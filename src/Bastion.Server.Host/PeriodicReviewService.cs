using System;
using System.Threading;
using System.Threading.Tasks;
using log4net;
using Microsoft.Extensions.Hosting;

namespace Bastion.Server.Host;

/// <summary>
/// Repeats a review at a fixed interval. A review that fails is logged and the next one still runs.
/// </summary>
public abstract class PeriodicReviewService : BackgroundService
{
    private readonly TimeSpan _interval;
    private readonly TimeProvider _timeProvider;
    private readonly ILog _logger;

    protected PeriodicReviewService(TimeSpan interval, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _interval = interval;
        _timeProvider = timeProvider;
        _logger = LogManager.GetLogger(GetType());
    }

    protected abstract void Review(DateTime now);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval, _timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ReviewAndReportFailure();
        }
    }

    private async Task ReviewAndReportFailure()
    {
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        Action review = () => Review(now);
        var running = Task.Run(review);
        await running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (running.IsFaulted)
        {
            _logger.Error("A periodic review failed unexpectedly; the next one still runs.", running.Exception);
        }
    }
}
