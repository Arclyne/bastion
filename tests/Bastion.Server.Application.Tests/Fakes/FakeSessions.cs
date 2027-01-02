using System;
using System.Reflection;
using Bastion.Domain.Sessions;

namespace Bastion.Server.Application.Tests.Fakes;

public static class FakeSessions
{
    public static void AssignSessionId(Session session, int sessionId)
    {
        ArgumentNullException.ThrowIfNull(session);

        PropertyInfo idProperty = typeof(Session).GetProperty(nameof(Session.SessionId))
            ?? throw new InvalidOperationException("The session has no identifier to assign.");
        idProperty.SetValue(session, sessionId);
    }
}
