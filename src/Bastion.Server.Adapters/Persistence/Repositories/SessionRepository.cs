using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class SessionRepository : ISessionRepository
{
    private readonly BastionDbContext _context;

    public SessionRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(Session session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _context.Sessions.Add(session);
    }

    public Lookup<Session> FindByTokenHash(byte[] tokenHash)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        Session? matchingSession = _context.Sessions.FirstOrDefault(session => session.TokenHash == tokenHash);
        return Lookup.FromNullable(matchingSession, "Search=TokenHash");
    }

    public IReadOnlyList<Session> ListOpen(int accountId)
    {
        IQueryable<Session> openSessions = _context.Sessions
            .Where(session => session.AccountId == accountId && !session.EndedAt.HasValue);
        IReadOnlyList<Session> foundSessions = [.. openSessions];
        return foundSessions;
    }

    public IReadOnlyList<Session> ListExpired(DateTime now)
    {
        IQueryable<Session> expiredSessions = _context.Sessions
            .Where(session => !session.EndedAt.HasValue && session.ExpiresAt <= now);
        IReadOnlyList<Session> foundSessions = [.. expiredSessions];
        return foundSessions;
    }

    public bool IsOpen(int sessionId)
    {
        bool isOpen = _context.Sessions
            .Any(session => session.SessionId == sessionId && !session.EndedAt.HasValue);
        return isOpen;
    }
}
