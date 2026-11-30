using System.Collections.Generic;
using Bastion.Domain.Profiles;

namespace Bastion.Server.Application.Profiles;

public interface ISocialLinkRepository
{
    IReadOnlyList<SocialLink> ListByAccount(int accountId);

    void Add(SocialLink link);

    void RemoveAll(int accountId);
}
