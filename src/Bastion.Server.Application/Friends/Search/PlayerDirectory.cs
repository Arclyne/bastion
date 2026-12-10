using System;
using System.Collections.Generic;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Friends;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Friends.Search;

public static class PlayerDirectory
{
    private const int MaximumFoundPlayers = 20;
    private const int MaximumFriendCodeDraws = 10;
    public const string FriendCodeTakenWhileSavingMessage = "Another account took the drawn friend code first.";

    public static Lookup<PlayerIdentity> FindByFriendCode(IAccountRepository accounts, string enteredCode)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(enteredCode);

        string normalizedCode = FriendCodePolicy.Normalize(enteredCode);
        if (!FriendCodePolicy.IsValid(normalizedCode))
        {
            return Lookup.Missing<PlayerIdentity>($"FriendCode={normalizedCode}");
        }

        return accounts.FindPlayerIdentityByFriendCode(normalizedCode);
    }

    public static IReadOnlyList<PlayerIdentity> FindByCodeOrNickname(IAccountRepository accounts, string text)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(text);

        string searchText = text.Trim();
        if (searchText.Length < AccountPolicy.MinimumNicknameLength)
        {
            return [];
        }

        Lookup<PlayerIdentity> foundCodeOwner = FindByFriendCode(accounts, searchText);
        if (foundCodeOwner.IsFound)
        {
            PlayerIdentity codeOwner = foundCodeOwner.GetValue();
            return [codeOwner];
        }

        return accounts.SearchPlayerIdentities(searchText, MaximumFoundPlayers);
    }

    public static string DrawFreeFriendCode(IAccountRepository accounts, IFriendCodeGenerator generator)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(generator);

        for (int draw = 0; draw < MaximumFriendCodeDraws; draw++)
        {
            string friendCode = generator.CreateCode();
            if (!accounts.IsFriendCodeTaken(friendCode))
            {
                return friendCode;
            }
        }

        throw new FriendCodeUnavailableException();
    }
}
