using System;

namespace Bastion.Server.Application.Matchmaking.Creation;

public interface IRankedMatchCreator
{
    void CreateMatch(MatchPairing pairing, DateTime startedAt);
}
