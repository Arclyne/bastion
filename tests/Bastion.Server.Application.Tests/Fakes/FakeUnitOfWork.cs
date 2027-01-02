using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Auditing;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.GameModes;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeUnitOfWork : IUnitOfWork
{
    public FakeUnitOfWork()
    {
        AccountRepository = new FakeAccountRepository();
        SessionRepository = new FakeSessionRepository();
        AccessLogRepository = new FakeAccessLogRepository();
        FriendshipRepository = new FakeFriendshipRepository();
        FriendRequestRepository = new FakeFriendRequestRepository();
        SanctionRepository = new FakeSanctionRepository();
        ReportRepository = new FakeReportRepository();
        ModerationLogRepository = new FakeModerationLogRepository();
        BannedWordRepository = new FakeBannedWordRepository();
        MessageRepository = new FakeMessageRepository();
        VerificationCodeRepository = new FakeVerificationCodeRepository();
        GameModeRepository = new FakeGameModeRepository();
        ModeStatisticRepository = new FakeModeStatisticRepository();
        SocialLinkRepository = new FakeSocialLinkRepository();
        PlayedMatchRepository = new FakePlayedMatchRepository();
    }

    public FakeAccountRepository AccountRepository { get; }

    public FakeSessionRepository SessionRepository { get; }

    public FakeAccessLogRepository AccessLogRepository { get; }

    public FakeFriendshipRepository FriendshipRepository { get; }

    public FakeFriendRequestRepository FriendRequestRepository { get; }

    public FakeSanctionRepository SanctionRepository { get; }

    public FakeReportRepository ReportRepository { get; }

    public FakeModerationLogRepository ModerationLogRepository { get; }

    public FakeBannedWordRepository BannedWordRepository { get; }

    public FakeMessageRepository MessageRepository { get; }

    public FakeVerificationCodeRepository VerificationCodeRepository { get; }

    public FakeGameModeRepository GameModeRepository { get; }

    public FakeModeStatisticRepository ModeStatisticRepository { get; }

    public FakeSocialLinkRepository SocialLinkRepository { get; }

    public FakePlayedMatchRepository PlayedMatchRepository { get; }

    public int SaveCount { get; private set; }

    public int TransactionCount { get; private set; }

    public int CompletedTransactionCount { get; private set; }

    public int DiscardCount { get; private set; }

    public int SavedRecordCount { get; private set; }

    public int CommittedRecordCount { get; private set; }

    public Exception? TransactionFailure { get; set; }

    public Exception? ConfirmationFailure { get; set; }

    public Action? WhenConfirmed { get; set; }

    public ConcurrentChangeException? SaveFailure { get; set; }

    public Action? WhenSaving { get; set; }

    public IAccountRepository Accounts => AccountRepository;

    public ISessionRepository Sessions => SessionRepository;

    public IAccessLogRepository AccessLogs => AccessLogRepository;

    public IFriendshipRepository Friendships => FriendshipRepository;

    public IFriendRequestRepository FriendRequests => FriendRequestRepository;

    public ISanctionRepository Sanctions => SanctionRepository;

    public IReportRepository Reports => ReportRepository;

    public IModerationLogRepository ModerationLogs => ModerationLogRepository;

    public IBannedWordRepository BannedWords => BannedWordRepository;

    public IMessageRepository Messages => MessageRepository;

    public IVerificationCodeRepository VerificationCodes => VerificationCodeRepository;

    public IGameModeRepository GameModes => GameModeRepository;

    public IModeStatisticRepository ModeStatistics => ModeStatisticRepository;

    public ISocialLinkRepository SocialLinks => SocialLinkRepository;

    public IPlayedMatchRepository PlayedMatches => PlayedMatchRepository;

    public void SaveChanges()
    {
        if (SaveFailure is not null)
        {
            throw SaveFailure;
        }

        WhenSaving?.Invoke();
        SaveCount++;
        SavedRecordCount = AccessLogRepository.AccessLogs.Count;
    }

    public void DiscardChanges()
    {
        DiscardCount++;
    }

    public void RunInTransaction(Action transactionalWork)
    {
        TransactionCount++;
        if (TransactionFailure is not null)
        {
            throw TransactionFailure;
        }

        transactionalWork();
    }

    public TResult RunInTransaction<TResult>(Func<TResult> transactionalWork)
    {
        TransactionCount++;
        if (TransactionFailure is not null)
        {
            throw TransactionFailure;
        }

        TResult result = transactionalWork();
        if (ConfirmationFailure is not null)
        {
            throw ConfirmationFailure;
        }

        WhenConfirmed?.Invoke();
        CompletedTransactionCount++;
        CommittedRecordCount = SavedRecordCount;
        return result;
    }
}
