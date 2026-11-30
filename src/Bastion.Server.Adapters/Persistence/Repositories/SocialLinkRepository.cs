using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Profiles;
using Bastion.Server.Application.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class SocialLinkRepository : ISocialLinkRepository
{
    private readonly BastionDbContext _context;

    public SocialLinkRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public IReadOnlyList<SocialLink> ListByAccount(int accountId)
    {
        IQueryable<SocialLink> accountLinks = _context.SocialLinks
            .AsNoTracking()
            .Where(link => link.AccountId == accountId)
            .OrderBy(link => link.Position);
        return [.. accountLinks];
    }

    public void Add(SocialLink link)
    {
        ArgumentNullException.ThrowIfNull(link);

        _context.SocialLinks.Add(link);
    }

    public void RemoveAll(int accountId)
    {
        FormattableString command = $"EXEC dbo.usp_SocialLink_DeleteByAccount @AccountId = {accountId}";
        DeleteProcedure.Run(_context.Database, command);
        IEnumerable<EntityEntry<SocialLink>> trackedLinks = _context.ChangeTracker
            .Entries<SocialLink>()
            .Where(entry => entry.Entity.AccountId == accountId);
        List<EntityEntry<SocialLink>> linksToForget = [.. trackedLinks];
        foreach (EntityEntry<SocialLink> trackedLink in linksToForget)
        {
            trackedLink.State = EntityState.Detached;
        }
    }
}
