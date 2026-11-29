using System;
using System.Collections.Generic;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Friends;

public static class PlayerSearch
{
    private const int MaximumFoundPlayers = 20;

    public static IReadOnlyList<PlayerIdentity> FindByCodeOrNickname(IAccountRepository accounts, string text)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(text);

        string searchText = text.Trim();
        if (searchText.Length < AccountPolicy.MinimumNicknameLength)
        {
            return [];
        }

        Lookup<PlayerIdentity> foundCodeOwner = FriendCodeLookup.FindPlayer(accounts, searchText);
        if (foundCodeOwner.IsFound)
        {
            PlayerIdentity codeOwner = foundCodeOwner.GetValue();
            return [codeOwner];
        }

        return accounts.SearchPlayerIdentities(searchText, MaximumFoundPlayers);
    }
}
