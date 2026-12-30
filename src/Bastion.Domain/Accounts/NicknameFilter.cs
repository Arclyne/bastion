using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Bastion.Domain.Chat;
using Bastion.Domain.Text;

namespace Bastion.Domain.Accounts;

public static class NicknameFilter
{
    private const char WordSeparator = '_';
    private const string AllowedWord = "badminton";
    private const string AllowedWordReplacement = " ";
    private const int MinimumDisguisedLength = 5;

    private static readonly Dictionary<char, char> _lettersByLookalike = new()
    {
        ['0'] = 'o',
        ['1'] = 'l',
        ['i'] = 'l',
        ['3'] = 'e',
        ['4'] = 'a',
        ['5'] = 's',
        ['7'] = 't',
        ['8'] = 'b',
    };

    public static bool HasBannedTerm(string nickname, IReadOnlyList<string> bannedTerms)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(bannedTerms);

        string separatedNickname = SeparateWords(nickname);
        bool hasBannedTerm = ChatWordFilter.HasBannedTerm(nickname, bannedTerms)
            || ChatWordFilter.HasBannedTerm(separatedNickname, bannedTerms)
            || HasDisguisedTerm(separatedNickname, bannedTerms);
        return hasBannedTerm;
    }

    private static string SeparateWords(string nickname)
    {
        var builder = new StringBuilder(nickname.Length);
        char previousCharacter = WordSeparator;
        foreach (char character in nickname)
        {
            if (!char.IsUpper(previousCharacter) && char.IsUpper(character))
            {
                builder.Append(WordSeparator);
            }

            builder.Append(character);
            previousCharacter = character;
        }

        return builder.ToString();
    }

    private static bool HasDisguisedTerm(string separatedNickname, IReadOnlyList<string> bannedTerms)
    {
        string allowedLetters = ReadLetters(AllowedWord);
        IEnumerable<string> readableWords = separatedNickname
            .Split(WordSeparator)
            .Select(ReadLetters);
        string readableNickname = string.Join(WordSeparator, readableWords)
            .Replace(allowedLetters, AllowedWordReplacement, StringComparison.Ordinal);
        bool hasDisguisedTerm = bannedTerms
            .Select(ReadLetters)
            .Where(term => term.Length >= MinimumDisguisedLength)
            .Any(term => HasHiddenTerm(readableNickname, term));
        return hasDisguisedTerm;
    }

    private static string ReadLetters(string text)
    {
        IEnumerable<char> letters = text
            .Normalize(NormalizationForm.FormD)
            .Select(char.ToLowerInvariant)
            .Select(ReadLookalike)
            .Where(char.IsLetter);
        return string.Concat(letters);
    }

    private static char ReadLookalike(char character)
    {
        return _lettersByLookalike.GetValueOrDefault(character, character);
    }

    private static bool HasHiddenTerm(string readableNickname, string term)
    {
        IEnumerable<string> repeatedLetters = term.Select(letter => $"{letter}+");
        IEnumerable<string> separatedLetters = term.Select(letter => $"{letter}[{letter}{WordSeparator}]*");
        string insideOneWord = string.Concat(repeatedLetters);
        string acrossWords = $"(^|{WordSeparator}){string.Concat(separatedLetters)}";
        Regex hiddenTerm = TextPattern.Create($"{insideOneWord}|{acrossWords}");
        return hiddenTerm.IsMatch(readableNickname);
    }
}
