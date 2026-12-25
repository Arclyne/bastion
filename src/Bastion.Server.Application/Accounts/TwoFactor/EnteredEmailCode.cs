using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class EnteredEmailCode
{
    public EnteredEmailCode(string verificationToken, string code, EmailCodeUse use)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);
        ArgumentNullException.ThrowIfNull(code);

        VerificationToken = verificationToken;
        Code = code;
        Use = use;
    }

    public string VerificationToken { get; }

    public string Code { get; }

    public EmailCodeUse Use { get; }
}
