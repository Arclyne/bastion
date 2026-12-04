using System.Collections.Generic;
using Bastion.Domain.Profiles;

namespace Bastion.Server.Application.Profiles;

public interface ISocialLinkRepository
{
    IReadOnlyList<string> ListUrlsByAccount(int accountId);

    void Add(SocialLink link);

    void RemoveAll(int accountId);
}
