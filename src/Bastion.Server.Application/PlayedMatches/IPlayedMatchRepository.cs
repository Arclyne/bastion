using System.Collections.Generic;

namespace Bastion.Server.Application.PlayedMatches;

public interface IPlayedMatchRepository
{
    int CountFinished(PlayedMatchFilter filter);

    IReadOnlyList<PlayedMatch> ListFinishedPage(PlayedMatchFilter filter, int skippedCount, int pageSize);

    IReadOnlyList<SharedMatch> ListSharedFinished(int firstAccountId, int secondAccountId);
}
