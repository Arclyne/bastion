using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Bastion.Domain.Text;

namespace Bastion.Domain.Friends;

public static class FriendCodePolicy
{
    public const int Length = 6;
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private const int SeparatorPosition = 2;
    private const char Separator = '-';

    private static readonly Regex _friendCodePattern = TextPattern.Create($@"^[{Alphabet}]{{{Length}}}\z");

    public static bool IsValid(string? text)
    {
        return text is not null && _friendCodePattern.IsMatch(text);
    }

    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        IEnumerable<char> codeCharacters = text
            .Where(character => character != Separator && !char.IsWhiteSpace(character))
            .Select(character => char.ToUpper(character, CultureInfo.InvariantCulture));
        char[] normalizedCharacters = [.. codeCharacters];
        string normalizedCode = new(normalizedCharacters);
        return normalizedCode;
    }

    public static string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (code.Length <= SeparatorPosition)
        {
            return code;
        }

        string separatorText = Separator.ToString();
        return code.Insert(SeparatorPosition, separatorText);
    }
}
