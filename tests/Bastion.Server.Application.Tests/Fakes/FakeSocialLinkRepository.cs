using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Profiles;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeSocialLinkRepository : ISocialLinkRepository
{
    private readonly List<SocialLink> _links;

    public FakeSocialLinkRepository()
    {
        _links = [];
    }

    public IReadOnlyList<SocialLink> ListByAccount(int accountId)
    {
        IEnumerable<SocialLink> accountLinks = _links
            .Where(link => link.AccountId == accountId)
            .OrderBy(link => link.Position);
        return [.. accountLinks];
    }

    public void Add(SocialLink link)
    {
        _links.Add(link);
    }

    public void RemoveAll(int accountId)
    {
        _links.RemoveAll(link => link.AccountId == accountId);
    }
}
