using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Auditing;
using Bastion.Server.Application.Auditing;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeAccessLogRepository : IAccessLogRepository
{
    public FakeAccessLogRepository()
    {
        AccessLogs = [];
    }

    public List<AccessLog> AccessLogs { get; }

    public void Add(AccessLog accessLog)
    {
        AccessLogs.Add(accessLog);
    }

    public IReadOnlyList<DateTime> ListGuestEntryTimesAfter(string ipAddress, DateTime windowStart)
    {
        IEnumerable<DateTime> entryTimes = AccessLogs
            .Where(accessLog => IsGuestEntryAfter(accessLog, ipAddress, windowStart))
            .Select(accessLog => accessLog.OccurredAt);
        return [.. entryTimes];
    }

    private static bool IsGuestEntryAfter(AccessLog accessLog, string ipAddress, DateTime windowStart)
    {
        bool isGuestEntry = accessLog.Result == AccessLogResult.GuestCreated;
        bool isSameAddress = accessLog.IpAddress == ipAddress;
        bool isInsideWindow = accessLog.OccurredAt > windowStart;
        return isGuestEntry && isSameAddress && isInsideWindow;
    }
}
