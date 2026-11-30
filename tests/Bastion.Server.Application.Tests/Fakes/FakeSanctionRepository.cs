using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Moderation;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeSanctionRepository : ISanctionRepository
{
    private readonly List<Sanction> _sanctions;

    public FakeSanctionRepository()
    {
        _sanctions = [];
    }

    public void AddSanction(Sanction sanction)
    {
        _sanctions.Add(sanction);
    }

    public IReadOnlyList<Sanction> ListChatSanctions(int accountId)
    {
        IEnumerable<Sanction> chatSanctions = _sanctions
            .Where(sanction => sanction.AccountId == accountId && sanction.Scope == SanctionScope.Chat);
        return [.. chatSanctions];
    }

    public IReadOnlyList<Sanction> ListAccountSanctions(int accountId)
    {
        IEnumerable<Sanction> accountSanctions = _sanctions
            .Where(sanction => sanction.AccountId == accountId && sanction.Scope == SanctionScope.Account);
        return [.. accountSanctions];
    }

    public int CountReceived(int accountId)
    {
        return _sanctions.Count(sanction => sanction.AccountId == accountId);
    }

    public void Add(Sanction sanction)
    {
        _sanctions.Add(sanction);
    }
}
