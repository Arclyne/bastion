using System;

namespace Bastion.Server.Application.Accounts.TwoFactor;

public sealed class VerificationAnswer : IEquatable<VerificationAnswer>
{
    public VerificationAnswer(string verificationToken, string code)
    {
        ArgumentNullException.ThrowIfNull(verificationToken);
        ArgumentNullException.ThrowIfNull(code);

        VerificationToken = verificationToken;
        Code = code;
    }

    public string VerificationToken { get; }

    public string Code { get; }

    public bool Equals(VerificationAnswer? other)
    {
        return other is not null && VerificationToken == other.VerificationToken && Code == other.Code;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as VerificationAnswer);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(VerificationToken, Code);
    }
}
