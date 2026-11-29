using System.Collections.Generic;

namespace Bastion.Server.Application.GameModes;

public interface IGameModeRepository
{
    IReadOnlyList<byte> ListActiveGameModeIds();
}
