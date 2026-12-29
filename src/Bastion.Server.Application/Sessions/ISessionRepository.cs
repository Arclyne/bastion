using System;
using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;

namespace Bastion.Server.Application.Sessions;

public interface ISessionRepository
{
    void Add(Session session);

    Lookup<Session> FindByTokenHash(byte[] tokenHash);

    IReadOnlyList<Session> ListOpen(int accountId);

    IReadOnlyList<Session> ListExpired(DateTime now);

    bool IsOpen(int sessionId);
}
