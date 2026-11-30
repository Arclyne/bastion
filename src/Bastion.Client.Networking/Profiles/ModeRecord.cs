using System;
using Bastion.Client.Networking.Ranking;

namespace Bastion.Client.Networking.Profiles;

public sealed record ModeRecord
{
    public ModeRecord(RankingGameMode gameMode, short eloRating, MatchTally matches)
    {
        ArgumentNullException.ThrowIfNull(matches);

        GameMode = gameMode;
        EloRating = eloRating;
        Matches = matches;
    }

    public RankingGameMode GameMode { get; }

    public short EloRating { get; }

    public MatchTally Matches { get; }
}
