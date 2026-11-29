using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Bastion.Domain.Accounts;

public static class NicknameSuggestionPolicy
{
    public const int SuggestionCount = 3;

    private const int FirstSuffix = 1;
    private const int CandidateCount = 9;

    public static IReadOnlyList<string> ListCandidates(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        IEnumerable<string> candidates = Enumerable.Range(FirstSuffix, CandidateCount)
            .Select(suffix => AppendSuffix(nickname, suffix));
        return [.. candidates];
    }

    private static string AppendSuffix(string nickname, int suffix)
    {
        string suffixText = suffix.ToString(CultureInfo.InvariantCulture);
        int roomForNickname = AccountPolicy.MaximumNicknameLength - suffixText.Length;
        int keptLength = Math.Min(nickname.Length, roomForNickname);
        string keptNickname = nickname[..keptLength];
        string candidate = keptNickname + suffixText;
        return candidate;
    }
}
