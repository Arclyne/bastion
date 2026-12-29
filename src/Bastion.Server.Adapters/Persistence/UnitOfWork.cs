using System;
using System.Collections.Generic;
using Bastion.Server.Adapters.Persistence.Repositories;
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
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Bastion.Server.Adapters.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;
    private const string ConcurrentChangeMessage = "Another request changed the same rows first.";
    private const string CurrentCodeIndexName = "UX_VerificationCode_Current";
    private const string NoIndexName = "";
    private const AccountUniqueField NoAccountField = (AccountUniqueField)(-1);

    private static readonly IReadOnlyDictionary<string, AccountUniqueField> _accountFieldsByIndexName =
        new Dictionary<string, AccountUniqueField>
        {
            ["UQ_Account_Nickname"] = AccountUniqueField.Nickname,
            ["UX_Account_Email"] = AccountUniqueField.Email,
            ["UQ_Account_FriendCode"] = AccountUniqueField.FriendCode,
        };

    private static readonly string[] _translatedIndexNames = [.. _accountFieldsByIndexName.Keys, CurrentCodeIndexName];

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
        Reports = new ReportRepository(context);
        ModerationLogs = new ModerationLogRepository(context);
        BannedWords = new BannedWordRepository(context);
        Messages = new MessageRepository(context);
        VerificationCodes = new VerificationCodeRepository(context);
        GameModes = new GameModeRepository(context);
        ModeStatistics = new ModeStatisticRepository(context);
        SocialLinks = new SocialLinkRepository(context);
        PlayedMatches = new PlayedMatchRepository(context);
    }

    public IAccountRepository Accounts { get; }

    public ISessionRepository Sessions { get; }

    public IAccessLogRepository AccessLogs { get; }

    public IFriendshipRepository Friendships { get; }

    public IFriendRequestRepository FriendRequests { get; }

    public ISanctionRepository Sanctions { get; }

    public IReportRepository Reports { get; }

    public IModerationLogRepository ModerationLogs { get; }

    public IBannedWordRepository BannedWords { get; }

    public IMessageRepository Messages { get; }

    public IVerificationCodeRepository VerificationCodes { get; }

    public IGameModeRepository GameModes { get; }

    public IModeStatisticRepository ModeStatistics { get; }

    public ISocialLinkRepository SocialLinks { get; }

    public IPlayedMatchRepository PlayedMatches { get; }

    public void SaveChanges()
    {
        try
        {
            _context.SaveChanges();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrentChangeException(ConcurrentChangeMessage, ex);
        }
        catch (DbUpdateException ex)
        {
            string violatedIndexName = FindViolatedIndexName(ex);
            AccountUniqueField violatedField = _accountFieldsByIndexName.GetValueOrDefault(
                violatedIndexName,
                NoAccountField);
            if (violatedField != NoAccountField)
            {
                throw new DuplicateAccountFieldException(violatedField);
            }

            if (violatedIndexName == CurrentCodeIndexName)
            {
                throw new ConcurrentChangeException(ConcurrentChangeMessage, ex);
            }

            throw;
        }
    }

    public void DiscardChanges()
    {
        _context.ChangeTracker.Clear();
    }

    public void RunInTransaction(Action transactionalWork)
    {
        ArgumentNullException.ThrowIfNull(transactionalWork);

        using IDbContextTransaction transaction = _context.Database.BeginTransaction();
        bool isCommitted = false;
        try
        {
            transactionalWork();
            transaction.Commit();
            isCommitted = true;
        }
        finally
        {
            if (!isCommitted)
            {
                DiscardChanges();
            }
        }
    }

    public TResult RunInTransaction<TResult>(Func<TResult> transactionalWork)
    {
        ArgumentNullException.ThrowIfNull(transactionalWork);

        using IDbContextTransaction transaction = _context.Database.BeginTransaction();
        bool isCommitted = false;
        try
        {
            TResult result = transactionalWork();
            transaction.Commit();
            isCommitted = true;
            return result;
        }
        finally
        {
            if (!isCommitted)
            {
                DiscardChanges();
            }
        }
    }

    private static string FindViolatedIndexName(DbUpdateException exception)
    {
        string violatedIndexName = NoIndexName;
        if (exception.InnerException is SqlException sqlError && IsUniqueViolation(sqlError))
        {
            violatedIndexName = FindIndexNameInMessage(sqlError.Message);
        }

        return violatedIndexName;
    }

    private static bool IsUniqueViolation(SqlException sqlError)
    {
        return sqlError.Number == UniqueIndexViolation || sqlError.Number == UniqueConstraintViolation;
    }

    private static string FindIndexNameInMessage(string errorMessage)
    {
        string foundIndexName = NoIndexName;
        foreach (string indexName in _translatedIndexNames)
        {
            string quotedIndexName = $"'{indexName}'";
            if (errorMessage.Contains(quotedIndexName, StringComparison.Ordinal))
            {
                foundIndexName = indexName;
            }
        }

        return foundIndexName;
    }
}
