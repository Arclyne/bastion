using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.GameModes;
using Microsoft.EntityFrameworkCore;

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

    public IReadOnlyList<GameMode> ListActiveGameModes()
    {
        IQueryable<GameMode> activeGameModes = _context.GameModes
            .AsNoTracking()
            .Where(gameMode => gameMode.IsActive)
            .OrderBy(gameMode => gameMode.GameModeId);
        return [.. activeGameModes];
    }

    public IReadOnlyList<GameMode> ListGameModes()
    {
        IQueryable<GameMode> gameModes = _context.GameModes
            .AsNoTracking()
            .OrderBy(gameMode => gameMode.GameModeId);
        return [.. gameModes];
    }
}
