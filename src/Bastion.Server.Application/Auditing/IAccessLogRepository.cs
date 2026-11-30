using System;
using System.Collections.Generic;
using Bastion.Domain.Auditing;

namespace Bastion.Server.Application.Auditing;

public interface IAccessLogRepository
{
    void Add(AccessLog accessLog);

    IReadOnlyList<DateTime> ListGuestEntryTimesAfter(string ipAddress, DateTime windowStart);
}
