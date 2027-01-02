using System;

namespace Bastion.Client.Networking.Accounts.Login;

public sealed class OutdatedClientException : Exception
{
    public OutdatedClientException(string minimumVersion, Exception innerException)
        : base($"The server no longer accepts this version of the game. MinimumVersion={minimumVersion}", innerException)
    {
        ArgumentNullException.ThrowIfNull(minimumVersion);
        ArgumentNullException.ThrowIfNull(innerException);

        MinimumVersion = minimumVersion;
    }

    public string MinimumVersion { get; }
}
