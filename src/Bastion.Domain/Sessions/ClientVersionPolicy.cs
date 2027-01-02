using System;

namespace Bastion.Domain.Sessions;

public static class ClientVersionPolicy
{
    private const int MinimumMajor = 0;
    private const int MinimumMinor = 2;
    private const int MinimumPatch = 0;

    public static Version MinimumVersion { get; } = new(MinimumMajor, MinimumMinor, MinimumPatch);

    public static bool IsSupported(string clientVersion)
    {
        ArgumentNullException.ThrowIfNull(clientVersion);

        bool isReadable = Version.TryParse(clientVersion, out Version? version);
        return isReadable && version >= MinimumVersion;
    }
}
