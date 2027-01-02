using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Bastion.Server.Adapters.Persistence.Repositories;

public sealed class AccountRepository : IAccountRepository
{
    private readonly BastionDbContext _context;

    public AccountRepository(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public Lookup<Account> FindByLoginIdentifier(string loginIdentifier)
    {
        ArgumentNullException.ThrowIfNull(loginIdentifier);

        string email = loginIdentifier.ToLowerInvariant();
        Account? matchingAccount = _context.Accounts.FirstOrDefault(
            account => account.Nickname == loginIdentifier || account.Email == email);
        return Lookup.FromNullable(matchingAccount, "Search=LoginIdentifier");
    }

    public Lookup<Account> FindById(int accountId)
    {
        Account? matchingAccount = _context.Accounts.FirstOrDefault(account => account.AccountId == accountId);
        return Lookup.FromNullable(matchingAccount, $"AccountId={accountId}");
    }

    public Lookup<Account> FindByNickname(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Account? matchingAccount = _context.Accounts
            .AsNoTracking()
            .FirstOrDefault(account => account.Nickname == nickname);
        return Lookup.FromNullable(matchingAccount, "Search=Nickname");
    }

    public Lookup<PlayerIdentity> FindPlayerIdentity(int accountId)
    {
        IQueryable<Account> matchingAccounts = _context.Accounts
            .AsNoTracking()
            .Where(account => account.AccountId == accountId);
        return FindIdentity(matchingAccounts, $"AccountId={accountId}");
    }

    public IReadOnlyList<PlayerIdentity> ListPlayerIdentities(IReadOnlyCollection<int> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);

        IQueryable<Account> requestedAccounts = _context.Accounts
            .AsNoTracking()
            .Where(account => accountIds.Contains(account.AccountId));
        return ListIdentities(requestedAccounts);
    }

    public Lookup<PlayerIdentity> FindPlayerIdentityByFriendCode(string friendCode)
    {
        ArgumentNullException.ThrowIfNull(friendCode);

        IQueryable<Account> playersWithCode = SelectActivePlayers()
            .Where(account => account.FriendCode == friendCode);
        return FindIdentity(playersWithCode, $"FriendCode={friendCode}");
    }

    public IReadOnlyList<PlayerIdentity> SearchPlayerIdentities(string nicknamePrefix, int limit)
    {
        ArgumentNullException.ThrowIfNull(nicknamePrefix);

        IQueryable<Account> matchingPlayers = SelectActivePlayers()
            .Where(account => account.Nickname.StartsWith(nicknamePrefix))
            .OrderBy(account => account.Nickname)
            .Take(limit);
        return ListIdentities(matchingPlayers);
    }

    public bool IsNicknameTaken(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        IQueryable<Account> accountsWithNickname = _context.Accounts.Where(account => account.Nickname == nickname);
        return accountsWithNickname.Any();
    }

    public bool IsEmailTaken(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

        IQueryable<Account> accountsWithEmail = _context.Accounts.Where(account => account.Email == email);
        return accountsWithEmail.Any();
    }

    public bool IsFriendCodeTaken(string friendCode)
    {
        ArgumentNullException.ThrowIfNull(friendCode);

        IQueryable<Account> accountsWithFriendCode = _context.Accounts
            .Where(account => account.FriendCode == friendCode);
        return accountsWithFriendCode.Any();
    }

    public int TakeNextGuestNumber()
    {
        IQueryable<int> nextGuestNumbers = _context.Database.SqlQuery<int>(
            $"SELECT NEXT VALUE FOR dbo.GuestNumber AS Value");
        int guestNumber = nextGuestNumbers
            .AsEnumerable()
            .Single();
        return guestNumber;
    }

    public void LockForUpdate(int accountId)
    {
        IQueryable<int> lockedAccountIds = _context.Database.SqlQuery<int>(
            $"SELECT AccountId AS Value FROM dbo.Account WITH (UPDLOCK, ROWLOCK) WHERE AccountId = {accountId}");
        _ = lockedAccountIds
            .AsEnumerable()
            .Single();
    }

    public void LockAndReload(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        LockForUpdate(account.AccountId);
        EntityEntry<Account> accountEntry = _context.Entry(account);
        accountEntry.Reload();
    }

    public void Add(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);

        _context.Accounts.Add(account);
    }

    private static Lookup<PlayerIdentity> FindIdentity(IQueryable<Account> accounts, string searchedKey)
    {
        Account? account = accounts.FirstOrDefault();
        if (account is null)
        {
            return Lookup.Missing<PlayerIdentity>(searchedKey);
        }

        var identity = PlayerIdentity.FromAccount(account);
        return Lookup.Found(identity);
    }

    private static List<PlayerIdentity> ListIdentities(IQueryable<Account> accounts)
    {
        List<Account> loadedAccounts = [.. accounts];
        IEnumerable<PlayerIdentity> identities = loadedAccounts
            .Select(PlayerIdentity.FromAccount);
        return [.. identities];
    }

    private IQueryable<Account> SelectActivePlayers()
    {
        IQueryable<Account> activePlayers = _context.Accounts
            .AsNoTracking()
            .FilterActivePlayers();
        return activePlayers;
    }
}
