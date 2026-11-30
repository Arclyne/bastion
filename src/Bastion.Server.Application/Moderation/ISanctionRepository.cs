using System.Collections.Generic;
using Bastion.Domain.Moderation;

namespace Bastion.Server.Application.Moderation;

public interface ISanctionRepository
{
    IReadOnlyList<Sanction> ListChatSanctions(int accountId);

    IReadOnlyList<Sanction> ListAccountSanctions(int accountId);

    int CountReceived(int accountId);

    void Add(Sanction sanction);
}
