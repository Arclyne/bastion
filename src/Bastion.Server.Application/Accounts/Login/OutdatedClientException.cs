using System;

namespace Bastion.Server.Application.Accounts.Login;

public sealed class OutdatedClientException : Exception
{
    public OutdatedClientException(Version minimumVersion)
        : base($"The client is older than the oldest version the server accepts. MinimumVersion={minimumVersion}")
    {
        ArgumentNullException.ThrowIfNull(minimumVersion);

        MinimumVersion = minimumVersion;
    }

    public Version MinimumVersion { get; }
}
