using System;

namespace Bastion.Server.Application.Security;

public sealed record AuthenticatorKey
{
    public AuthenticatorKey(byte[] storedSecret, string manualEntryKey, string setupUri)
    {
        ArgumentNullException.ThrowIfNull(storedSecret);
        ArgumentNullException.ThrowIfNull(manualEntryKey);
        ArgumentNullException.ThrowIfNull(setupUri);

        StoredSecret = storedSecret;
        ManualEntryKey = manualEntryKey;
        SetupUri = setupUri;
    }

    public byte[] StoredSecret { get; }

    public string ManualEntryKey { get; }

    public string SetupUri { get; }
}
