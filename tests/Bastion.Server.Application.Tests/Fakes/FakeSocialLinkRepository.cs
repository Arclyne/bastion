using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Profiles;
using Bastion.Server.Application.Profiles;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeSocialLinkRepository : ISocialLinkRepository
{
    private readonly List<SocialLink> _links = [];

    public IReadOnlyList<string> ListUrlsByAccount(int accountId)
    {
        IEnumerable<string> accountUrls = _links
            .Where(link => link.AccountId == accountId)
            .OrderBy(link => link.Position)
            .Select(link => link.Url);
        return [.. accountUrls];
    }

    public void Add(SocialLink link)
    {
        _links.Add(link);
    }

    public void Clear()
    {
        _links.Clear();
    }

    public void RemoveAll(int accountId)
    {
        _links.RemoveAll(link => link.AccountId == accountId);
    }
}
