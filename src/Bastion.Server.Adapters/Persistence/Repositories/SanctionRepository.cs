using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class SanctionRepository : ISanctionRepository
{
    private readonly BastionDbContext _context;

    public SanctionRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public IReadOnlyList<Sanction> ListChatSanctions(int accountId)
    {
        IQueryable<Sanction> chatSanctions = _context.Sanctions
            .AsNoTracking()
            .Where(sanction => sanction.AccountId == accountId)
            .Where(sanction => sanction.Scope == SanctionScope.Chat);
        return [.. chatSanctions];
    }

    public IReadOnlyList<Sanction> ListAccountSanctions(int accountId)
    {
        IQueryable<Sanction> accountSanctions = _context.Sanctions
            .AsNoTracking()
            .Where(sanction => sanction.AccountId == accountId)
            .Where(sanction => sanction.Scope == SanctionScope.Account);
        return [.. accountSanctions];
    }

    public int CountReceived(int accountId)
    {
        return _context.Sanctions.Count(sanction => sanction.AccountId == accountId);
    }

    public void Add(Sanction sanction)
    {
        ArgumentNullException.ThrowIfNull(sanction);

        _context.Sanctions.Add(sanction);
    }
}
