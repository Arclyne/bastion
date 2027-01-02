using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeAccountRepository : IAccountRepository
{
    private readonly List<Account> _accounts = [];
    private readonly List<PlayerIdentity> _playerIdentities = [];

    public FakeAccountRepository()
    {
        NextGuestNumber = GuestPolicy.FirstGuestNumber;
    }

    public Account? LastAddedAccount { get; private set; }

    public int NextGuestNumber { get; set; }

    public int LockedAccountId { get; private set; }

    public int LockCount { get; private set; }

    public Action? WhenLocking { get; set; }

    public Action<Account>? ChangeWhileWaiting { get; set; }

    public void AddAccount(Account account)
    {
        _accounts.Add(account);
    }

    public void AddPlayerIdentity(PlayerIdentity playerIdentity)
    {
        _playerIdentities.Add(playerIdentity);
    }

    public Lookup<Account> FindByLoginIdentifier(string loginIdentifier)
    {
        foreach (Account account in _accounts)
        {
            bool isNickname = string.Equals(account.Nickname, loginIdentifier, StringComparison.OrdinalIgnoreCase);
            bool isEmail = string.Equals(account.Email, loginIdentifier, StringComparison.OrdinalIgnoreCase);
            if (isNickname || isEmail)
            {
                return Lookup.Found(account);
            }
        }

        return Lookup.Missing<Account>("Search=LoginIdentifier");
    }

    public Lookup<Account> FindById(int accountId)
    {
        Account? account = _accounts.Find(candidate => candidate.AccountId == accountId);
        return Lookup.FromNullable(account, $"AccountId={accountId}");
    }

    public Lookup<Account> FindByNickname(string nickname)
    {
        Account? account = _accounts.Find(
            candidate => string.Equals(candidate.Nickname, nickname, StringComparison.OrdinalIgnoreCase));
        return Lookup.FromNullable(account, "Search=Nickname");
    }

    public Lookup<PlayerIdentity> FindPlayerIdentity(int accountId)
    {
        PlayerIdentity? identity = _playerIdentities.Find(playerIdentity => playerIdentity.AccountId == accountId);
        return Lookup.FromNullable(identity, $"AccountId={accountId}");
    }

    public Lookup<PlayerIdentity> FindPlayerIdentityByFriendCode(string friendCode)
    {
        PlayerIdentity? identity = _playerIdentities.Find(playerIdentity => playerIdentity.FriendCode == friendCode);
        return Lookup.FromNullable(identity, $"FriendCode={friendCode}");
    }

    public IReadOnlyList<PlayerIdentity> SearchPlayerIdentities(string nicknamePrefix, int limit)
    {
        IEnumerable<PlayerIdentity> matchingIdentities = _playerIdentities
            .Where(playerIdentity => HasNicknamePrefix(playerIdentity, nicknamePrefix))
            .OrderBy(playerIdentity => playerIdentity.Nickname, StringComparer.OrdinalIgnoreCase)
            .Take(limit);
        return [.. matchingIdentities];
    }

    public IReadOnlyList<PlayerIdentity> ListPlayerIdentities(IReadOnlyCollection<int> accountIds)
    {
        IEnumerable<PlayerIdentity> listedIdentities = _playerIdentities
            .Where(playerIdentity => accountIds.Contains(playerIdentity.AccountId));
        return [.. listedIdentities];
    }

    public bool IsNicknameTaken(string nickname)
    {
        return _accounts.Exists(
            account => string.Equals(account.Nickname, nickname, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsEmailTaken(string email)
    {
        return _accounts.Exists(account => string.Equals(account.Email, email, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsFriendCodeTaken(string friendCode)
    {
        return _accounts.Exists(account => account.FriendCode == friendCode);
    }

    public int TakeNextGuestNumber()
    {
        int guestNumber = NextGuestNumber;
        NextGuestNumber++;
        return guestNumber;
    }

    public void LockForUpdate(int accountId)
    {
        LockedAccountId = accountId;
        LockCount++;
        WhenLocking?.Invoke();
    }

    public void LockAndReload(Account account)
    {
        LockForUpdate(account.AccountId);
        ChangeWhileWaiting?.Invoke(account);
    }

    public void Add(Account account)
    {
        _accounts.Add(account);
        LastAddedAccount = account;
    }

    private static bool HasNicknamePrefix(PlayerIdentity playerIdentity, string nicknamePrefix)
    {
        return playerIdentity.Nickname.StartsWith(nicknamePrefix, StringComparison.OrdinalIgnoreCase);
    }
}
