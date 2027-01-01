using System;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking.Search;

public interface IMatchmakingPlayerVerifier
{
    ConnectedPlayer VerifyPlayerCanSearch(string sessionToken, SearchChoice choice, DateTime now);

    void VerifyPlayerCanKeepSearching(PlayerSession session);
}
