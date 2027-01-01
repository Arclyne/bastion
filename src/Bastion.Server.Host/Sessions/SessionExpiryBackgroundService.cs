using System;
using System.Data.Common;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;
using log4net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Sessions;

/// <inheritdoc/>
public sealed class SessionExpiryBackgroundService : PeriodicReviewService
{
    private const int ReviewIntervalMinutes = 1;

    private static readonly TimeSpan _reviewInterval = TimeSpan.FromMinutes(ReviewIntervalMinutes);
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SessionExpiryBackgroundService));

    private readonly IServiceScopeFactory _scopeFactory;

    public SessionExpiryBackgroundService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider)
        : base(_reviewInterval, timeProvider)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);

        _scopeFactory = scopeFactory;
    }

    protected override void Review(DateTime now)
    {
        try
        {
            CloseExpiredSessionsInScope(now);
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

    private void CloseExpiredSessionsInScope(DateTime now)
    {
        using IServiceScope scope = _scopeFactory.CreateScope();
        ISessionExpiryService expiryService = scope.ServiceProvider.GetRequiredService<ISessionExpiryService>();
        expiryService.CloseExpiredSessions(now);
    }
}
