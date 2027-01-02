using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class EnteredAuthenticatorCode
{
    public EnteredAuthenticatorCode(VerificationAnswer answer, AuthenticatorCodeUse use)
    {
        ArgumentNullException.ThrowIfNull(answer);

        VerificationToken = answer.VerificationToken;
        Code = answer.Code;
        Use = use;
    }

    public string VerificationToken { get; }

    public string Code { get; }

    public AuthenticatorCodeUse Use { get; }
}
