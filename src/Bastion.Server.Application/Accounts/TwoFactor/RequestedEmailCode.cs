using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class RequestedEmailCode
{
    public RequestedEmailCode(string verificationToken, EmailCodeUse use)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);

        VerificationToken = verificationToken;
        Use = use;
    }

    public string VerificationToken { get; }

    public EmailCodeUse Use { get; }
}
