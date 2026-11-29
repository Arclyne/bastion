using System.Collections.Generic;

namespace Bastion.Client.Networking.Ranking;

public interface ILeaderboardClient
{
    RankingPage ListLeaderboardPage(string sessionToken, RankingSelection selection);

    IReadOnlyList<RankingEntry> SearchLeaderboardPlayers(string sessionToken, RankingSearchTerm searchTerm);
}
