using System.Collections.Generic;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.GameModes;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeGameModeRepository : IGameModeRepository
{
    public FakeGameModeRepository()
    {
        ActiveGameModeIds = [];
        ActiveGameModes = [];
    }

    public List<byte> ActiveGameModeIds { get; }

    public List<GameMode> ActiveGameModes { get; }

    public IReadOnlyList<byte> ListActiveGameModeIds()
    {
        return ActiveGameModeIds;
    }

    public IReadOnlyList<GameMode> ListActiveGameModes()
    {
        return ActiveGameModes;
    }
}
