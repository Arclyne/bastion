using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Profiles;

namespace Bastion.Server.Application.Profiles;

public static class ProfileLinkReader
{
    public static IReadOnlyList<string> ListAddresses(ISocialLinkRepository socialLinks, int accountId)
    {
        ArgumentNullException.ThrowIfNull(socialLinks);

        IReadOnlyList<SocialLink> savedLinks = socialLinks.ListByAccount(accountId);
        IEnumerable<string> linkAddresses = savedLinks
            .Select(link => link.Url);
        return [.. linkAddresses];
    }
}
