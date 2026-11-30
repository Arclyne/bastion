using System.Collections.Generic;
using Bastion.Domain.GameModes;

namespace Bastion.Server.Application.GameModes;

public interface IGameModeRepository
{
    IReadOnlyList<byte> ListActiveGameModeIds();

    IReadOnlyList<GameMode> ListActiveGameModes();

    IReadOnlyList<GameMode> ListGameModes();
}
