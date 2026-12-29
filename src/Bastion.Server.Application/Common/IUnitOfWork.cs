using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Auditing;
using Bastion.Server.Application.Friends;
using Bastion.Server.Application.GameModes;
using Bastion.Server.Application.Moderation;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Profiles;
using Bastion.Server.Application.Ranking;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Common;

public interface IUnitOfWork
{
    IAccountRepository Accounts { get; }

    ISessionRepository Sessions { get; }

    IAccessLogRepository AccessLogs { get; }

    IFriendshipRepository Friendships { get; }

    IFriendRequestRepository FriendRequests { get; }

    ISanctionRepository Sanctions { get; }

    IReportRepository Reports { get; }

    IModerationLogRepository ModerationLogs { get; }

    IBannedWordRepository BannedWords { get; }

    IMessageRepository Messages { get; }

    IVerificationCodeRepository VerificationCodes { get; }

    IGameModeRepository GameModes { get; }

    IModeStatisticRepository ModeStatistics { get; }

    ISocialLinkRepository SocialLinks { get; }

    IPlayedMatchRepository PlayedMatches { get; }

    void SaveChanges();

    void DiscardChanges();

    void RunInTransaction(Action transactionalWork);

    TResult RunInTransaction<TResult>(Func<TResult> transactionalWork);
}
