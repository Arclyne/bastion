using System.Collections.Generic;
using Bastion.Server.Application.GameModes;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeGameModeRepository : IGameModeRepository
{
    public FakeGameModeRepository()
    {
        ActiveGameModeIds = [];
    }

    public List<byte> ActiveGameModeIds { get; }

    public IReadOnlyList<byte> ListActiveGameModeIds()
    {
        return ActiveGameModeIds;
    }
}
