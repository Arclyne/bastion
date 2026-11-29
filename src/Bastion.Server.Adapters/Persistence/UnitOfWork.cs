using System;
using Bastion.Server.Adapters.Persistence.Repositories;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Auditing;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Adapters.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly BastionDbContext _context;

    public UnitOfWork(BastionDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        Accounts = new AccountRepository(context);
        Sessions = new SessionRepository(context);
        AccessLogs = new AccessLogRepository(context);
        Friendships = new FriendshipRepository(context);
        FriendRequests = new FriendRequestRepository(context);
        Sanctions = new SanctionRepository(context);
        BannedWords = new BannedWordRepository(context);
        Messages = new MessageRepository(context);
        VerificationCodes = new VerificationCodeRepository(context);
        ModeStatistics = new ModeStatisticRepository(context);
    }

    public IAccountRepository Accounts { get; }

    public ISessionRepository Sessions { get; }

    public IAccessLogRepository AccessLogs { get; }

    public IFriendshipRepository Friendships { get; }

    public IFriendRequestRepository FriendRequests { get; }

    public ISanctionRepository Sanctions { get; }

    public IBannedWordRepository BannedWords { get; }

    public IMessageRepository Messages { get; }

    public IVerificationCodeRepository VerificationCodes { get; }
    public IModeStatisticRepository ModeStatistics { get; }

    public void SaveChanges()
    {
        _context.SaveChanges();
    }
}
