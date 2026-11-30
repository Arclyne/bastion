using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Auditing;
using Bastion.Server.Application.Auditing;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class AccessLogRepository : IAccessLogRepository
{
    private readonly BastionDbContext _context;

    public AccessLogRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(AccessLog accessLog)
    {
        ArgumentNullException.ThrowIfNull(accessLog);

        _context.AccessLogs.Add(accessLog);
    }

    public IReadOnlyList<DateTime> ListGuestEntryTimesAfter(string ipAddress, DateTime windowStart)
    {
        ArgumentNullException.ThrowIfNull(ipAddress);

        IQueryable<DateTime> entryTimes = _context.AccessLogs
            .Where(accessLog => accessLog.Result == AccessLogResult.GuestCreated)
            .Where(accessLog => accessLog.IpAddress == ipAddress)
            .Where(accessLog => accessLog.OccurredAt > windowStart)
            .Select(accessLog => accessLog.OccurredAt);
        return [.. entryTimes];
    }
}
