using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestNicknameSuggestionPolicy
{
    private const string ThirtyCharacterNickname = "high_tower_of_marta_muros_2026";

    [Theory]
    [InlineData("rival_one", "rival_one1")]
    [InlineData("peón_ñandú", "peón_ñandú1")]
    public void ListCandidates_EnglishOrSpanishNickname_KeepsSameNickname(
        string nickname,
        string expectedFirstCandidate)
    {
        IReadOnlyList<string> candidates = NicknameSuggestionPolicy.ListCandidates(nickname);

        string firstCandidate = candidates.First();
        Assert.Equal(expectedFirstCandidate, firstCandidate);
    }

    [Fact]
    public void ListCandidates_ThirtyCharacterNickname_TrimsToMaximumLength()
    {
        IReadOnlyList<string> candidates = NicknameSuggestionPolicy.ListCandidates(ThirtyCharacterNickname);

        int longestLength = candidates.Max(candidate => candidate.Length);
        Assert.Equal(AccountPolicy.MaximumNicknameLength, longestLength);
    }
}
