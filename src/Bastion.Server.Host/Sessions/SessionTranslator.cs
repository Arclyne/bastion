using System;
using Bastion.Contracts.Sessions;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Common;
using CoreWCF;

namespace Bastion.Server.Host.Sessions;

public static class SessionTranslator
{
    public static string RequireSessionToken(string? sessionToken)
    {
        if (sessionToken is null)
        {
            var missingSessionToken = new InvalidSessionException();
            throw ToFault(missingSessionToken);
        }

        return sessionToken;
    }

    public static SessionAttempt ToSessionAttempt(string sessionToken, string ipAddress, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(ipAddress);

        var connection = new ClientConnection(ipAddress, string.Empty, string.Empty);
        return new SessionAttempt(sessionToken, connection, now);
    }

    public static FaultException<InvalidSessionFault> ToFault(InvalidSessionException rejection)
    {
        ArgumentNullException.ThrowIfNull(rejection);

        var fault = new InvalidSessionFault();
        return FaultExceptionFactory.Create(fault, rejection);
    }
}
