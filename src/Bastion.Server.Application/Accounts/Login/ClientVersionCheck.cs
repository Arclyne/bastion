using System;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Common;
using log4net;

namespace Bastion.Server.Application.Accounts.Login;

public static class ClientVersionCheck
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ClientVersionCheck));

    public static void RequireSupported(AccessAttempt attempt, IUnitOfWork unitOfWork)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        ClientConnection connection = attempt.Connection;
        if (ClientVersionPolicy.IsSupported(connection.ClientVersion))
        {
            return;
        }

        _logger.Warn(
            $"An outdated client was turned down. ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}");
        var accessLog = new AccessLog(AccessLogResult.ClientOutdated, attempt, accountId: null);
        unitOfWork.AccessLogs.Add(accessLog);
        unitOfWork.SaveChanges();
        throw new OutdatedClientException(ClientVersionPolicy.MinimumVersion);
    }
}
