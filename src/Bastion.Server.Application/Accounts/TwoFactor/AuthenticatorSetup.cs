using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed record AuthenticatorSetup
{
    public AuthenticatorSetup(string setupUri, string manualEntryKey, PendingVerification pendingVerification)
    {
        ArgumentNullException.ThrowIfNull(setupUri);
        ArgumentNullException.ThrowIfNull(manualEntryKey);
        ArgumentNullException.ThrowIfNull(pendingVerification);

        SetupUri = setupUri;
        ManualEntryKey = manualEntryKey;
        PendingVerification = pendingVerification;
    }

    public string SetupUri { get; }

    public string ManualEntryKey { get; }

    public PendingVerification PendingVerification { get; }
}
