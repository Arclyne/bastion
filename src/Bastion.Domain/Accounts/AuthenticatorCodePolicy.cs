using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Domain.Accounts;

public static class AuthenticatorCodePolicy
{
    public const int CodeLength = 6;

    public static string RemoveSpaces(string typedCode)
    {
        ArgumentNullException.ThrowIfNull(typedCode);

        IEnumerable<char> visibleCharacters = typedCode.Where(character => !char.IsWhiteSpace(character));
        return string.Concat(visibleCharacters);
    }

    public static bool IsWellFormedCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        bool hasCodeLength = code.Length == CodeLength;
        return hasCodeLength && code.All(char.IsAsciiDigit);
    }
}
