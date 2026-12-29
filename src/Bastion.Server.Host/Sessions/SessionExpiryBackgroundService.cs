using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bastion.Server.Host.Sessions;

/// <inheritdoc/>
public sealed class SessionExpiryBackgroundService : BackgroundService
{
    private const int ReviewIntervalMinutes = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromMinutes(ReviewIntervalMinutes);
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SessionExpiryBackgroundService));

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;

    public SessionExpiryBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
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
            ReviewSessions();
        }
    }

    private void ReviewSessions()
    {
        try
        {
            CloseExpiredSessionsInScope();
        }
        catch (ConcurrentChangeException ex)
        {
            _logger.Error("An expired session changed while it was being closed; they are reviewed again.", ex);
        }
        catch (DbUpdateException ex)
        {
            _logger.Error("The expired sessions could not be saved as closed; they are reviewed again.", ex);
        }
        catch (DbException ex)
        {
            _logger.Error("The expired sessions could not be read; they are reviewed again.", ex);
        }
    }

    private void CloseExpiredSessionsInScope()
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ISessionExpiryService expiryService = scope.ServiceProvider.GetRequiredService<ISessionExpiryService>();
        DateTime now = _timeProvider.GetUtcNow().UtcDateTime;
        expiryService.CloseExpiredSessions(now);
    }
}
