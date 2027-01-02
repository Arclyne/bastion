using System;
using Bastion.Domain.Common;
using Bastion.Domain.Matches;
using log4net;

namespace Bastion.Server.Application.Matches;

public sealed class ConfirmedMatchSave
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ConfirmedMatchSave));

    private readonly IMatchRepository _matchRepository;

    public ConfirmedMatchSave(IMatchRepository matchRepository)
    {
        ArgumentNullException.ThrowIfNull(matchRepository);

        _matchRepository = matchRepository;
    }

    public void Run(int matchId, Action save, Predicate<Match> isSaved)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(isSaved);

        try
        {
            save();
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Warn(
                "The database did not confirm a change of the match; it is read again to find out if it was saved. "
                + $"MatchId={matchId}",
                ex);
            if (!IsStored(matchId, isSaved))
            {
                throw;
            }
        }
    }

    public bool IsStored(int matchId, Predicate<Match> isSaved)
    {
        ArgumentNullException.ThrowIfNull(isSaved);

        Lookup<Match> storedMatch = _matchRepository.FindMatch(matchId);
        return storedMatch.IsFound && isSaved(storedMatch.GetValue());
    }
}
