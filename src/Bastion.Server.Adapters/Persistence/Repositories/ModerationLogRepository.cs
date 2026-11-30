using System;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class ModerationLogRepository : IModerationLogRepository
{
    private readonly BastionDbContext _context;

    public ModerationLogRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public void Add(ModerationLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        _context.ModerationLogEntries.Add(entry);
    }
}
