using System;
using Bastion.Domain.Accounts;
using Bastion.Domain.Common;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Security;
using log4net;

namespace Bastion.Server.Application.Sessions;

public sealed class SessionVerifier : ISessionVerifier
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(SessionVerifier));

    private readonly IUnitOfWork _unitOfWork;
    private readonly ISessionTokenGenerator _tokenGenerator;

    public SessionVerifier(IUnitOfWork unitOfWork, ISessionTokenGenerator tokenGenerator)
    {
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(tokenGenerator);

        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
    }

    public ConnectedPlayer Verify(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Account account = FindSessionAccount(sessionToken, now);
        return ToConnectedPlayer(account);
    }

    public PlayerIdentity VerifyIdentity(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Account account = FindSessionAccount(sessionToken, now);
        return PlayerIdentity.FromAccount(account);
    }

    public ConnectedPlayer VerifyRegistered(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Account account = FindRegisteredAccount(sessionToken, now);
        return ToConnectedPlayer(account);
    }

    public PlayerIdentity VerifyRegisteredIdentity(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Account account = FindRegisteredAccount(sessionToken, now);
        return PlayerIdentity.FromAccount(account);
    }

    private static ConnectedPlayer ToConnectedPlayer(Account account)
    {
        return new ConnectedPlayer(account.AccountId, account.Nickname)
        {
            Avatar = account.Avatar,
        };
    }

    private Account FindSessionAccount(string sessionToken, DateTime now)
    {
        byte[] tokenHash = _tokenGenerator.Hash(sessionToken);
        Lookup<Session> foundSession = _unitOfWork.Sessions.FindByTokenHash(tokenHash);
        if (!foundSession.IsFound || !foundSession.GetValue().IsActiveAt(now))
        {
            throw new InvalidSessionException();
        }

        Session session = foundSession.GetValue();
        Lookup<Account> foundAccount = _unitOfWork.Accounts.FindById(session.AccountId);
        if (!foundAccount.IsFound)
        {
            throw new InvalidSessionException();
        }

        return foundAccount.GetValue();
    }

    private Account FindRegisteredAccount(string sessionToken, DateTime now)
    {
        Account account = FindSessionAccount(sessionToken, now);
        if (account.AccountType != AccountType.Registered)
        {
            _logger.Warn(
                "A guest session was rejected because the operation is only for registered players. "
                + $"AccountId={account.AccountId}");
            throw new GuestAccountException();
        }

        return account;
    }
}
