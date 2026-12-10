using System;
using Bastion.Server.Application.Matchmaking.Creation;

namespace Bastion.Server.Application.Rooms;

public interface IPrivateMatchCreator
{
    CreatedMatch CreateMatch(RoomSnapshot room, DateTime startedAt);
}
