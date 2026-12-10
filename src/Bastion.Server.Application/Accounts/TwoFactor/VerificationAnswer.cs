using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed record VerificationAnswer
{
    public VerificationAnswer(string verificationToken, string authenticatorCode)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);
        ArgumentNullException.ThrowIfNull(authenticatorCode);

        VerificationToken = verificationToken;
        AuthenticatorCode = authenticatorCode;
    }

    public string VerificationToken { get; }

    public string AuthenticatorCode { get; }
}
