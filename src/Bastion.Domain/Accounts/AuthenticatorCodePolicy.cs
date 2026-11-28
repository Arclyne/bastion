using System;
using System.Linq;

namespace Bastion.Domain.Accounts;

public static class AuthenticatorCodePolicy
{
    public const int CodeLength = 6;

    public static bool IsWellFormedCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        bool hasCodeLength = code.Length == CodeLength;
        return hasCodeLength && code.All(char.IsAsciiDigit);
    }
}
