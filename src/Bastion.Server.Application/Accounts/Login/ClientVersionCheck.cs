using System;
using Bastion.Domain.Sessions;
using log4net;

namespace Bastion.Server.Application.Accounts.Login;

public static class ClientVersionCheck
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ClientVersionCheck));

    public static void RequireSupported(ClientConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (ClientVersionPolicy.IsSupported(connection.ClientVersion))
        {
            return;
        }

        _logger.Warn(
            $"An outdated client was turned down. ClientVersion={connection.ClientVersion}; IpAddress={connection.IpAddress}");
        throw new OutdatedClientException(ClientVersionPolicy.MinimumVersion);
    }
}
