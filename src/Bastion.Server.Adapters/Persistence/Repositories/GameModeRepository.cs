using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Server.Application.GameModes;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class GameModeRepository : IGameModeRepository
{
    private readonly BastionDbContext _context;

    public GameModeRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public IReadOnlyList<byte> ListActiveGameModeIds()
    {
        IQueryable<byte> activeGameModeIds = _context.GameModes
            .Where(gameMode => gameMode.IsActive)
            .OrderBy(gameMode => gameMode.GameModeId)
            .Select(gameMode => gameMode.GameModeId);
        return [.. activeGameModeIds];
    }
}
