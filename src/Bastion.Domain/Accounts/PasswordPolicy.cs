using System;
using System.Linq;

namespace Bastion.Domain.Accounts;

public static class PasswordPolicy
{
    private const int MinimumLength = 8;
    private const int RequiredCharacterGroupCount = 3;

    public static PasswordShortfalls FindShortfalls(string password, string nickname, string email)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(email);

        PasswordShortfalls shortfalls = PasswordShortfalls.None;
        if (password.Length < MinimumLength)
        {
            shortfalls |= PasswordShortfalls.TooShort;
        }

        int characterGroupCount = CountCharacterGroups(password);
        if (characterGroupCount < RequiredCharacterGroupCount)
        {
            shortfalls |= PasswordShortfalls.TooFewCharacterGroups;
        }

        if (HasPersonalText(password, nickname))
        {
            shortfalls |= PasswordShortfalls.ContainsNickname;
        }

        if (HasPersonalText(password, email))
        {
            shortfalls |= PasswordShortfalls.ContainsEmail;
        }

        return shortfalls;
    }

    private static int CountCharacterGroups(string password)
    {
        bool hasLowercase = password.Any(char.IsLower);
        bool hasUppercase = password.Any(char.IsUpper);
        bool hasDigit = password.Any(char.IsDigit);
        bool hasSymbol = password.Any(IsSymbol);
        bool[] groupPresences = [hasLowercase, hasUppercase, hasDigit, hasSymbol];
        return groupPresences.Count(isPresent => isPresent);
    }

    private static bool IsSymbol(char character)
    {
        bool isLetterOrDigit = char.IsLetterOrDigit(character);
        bool isWhiteSpace = char.IsWhiteSpace(character);
        return !isLetterOrDigit && !isWhiteSpace;
    }

    private static bool HasPersonalText(string password, string personalText)
    {
        if (personalText.Length == 0)
        {
            return false;
        }

        return password.Contains(personalText, StringComparison.OrdinalIgnoreCase);
    }
}
