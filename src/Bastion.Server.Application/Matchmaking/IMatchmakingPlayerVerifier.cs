using System;
using Bastion.Domain.Matchmaking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Matchmaking;

public interface IMatchmakingPlayerVerifier
{
    ConnectedPlayer VerifySession(string sessionToken, DateTime now);

    ConnectedPlayer VerifyPlayerCanSearch(string sessionToken, SearchChoice choice, DateTime now);
}
