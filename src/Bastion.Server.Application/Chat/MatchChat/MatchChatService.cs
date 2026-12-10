using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;
using log4net;

namespace Bastion.Server.Application.Chat.MatchChat;

/// <inheritdoc/>
public sealed class MatchChatService : IMatchChatService
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchChatService));

    private readonly ISessionVerifier _sessionVerifier;
    private readonly IChatModerator _chatModerator;
    private readonly IChatRateLimiter _chatRateLimiter;
    private readonly IMatchRepository _matchRepository;
    private readonly IMatchChatNotifier _matchChatNotifier;

    public MatchChatService(
        ISessionVerifier sessionVerifier,
        IChatModerator chatModerator,
        IChatRateLimiter chatRateLimiter,
        IMatchRepository matchRepository,
        IMatchChatNotifier matchChatNotifier)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(chatModerator);
        ArgumentNullException.ThrowIfNull(chatRateLimiter);
        ArgumentNullException.ThrowIfNull(matchRepository);
        ArgumentNullException.ThrowIfNull(matchChatNotifier);

        _sessionVerifier = sessionVerifier;
        _chatModerator = chatModerator;
        _chatRateLimiter = chatRateLimiter;
        _matchRepository = matchRepository;
        _matchChatNotifier = matchChatNotifier;
    }

    /// <inheritdoc/>
    public PostedChatLine SendMessage(string sessionToken, MatchChatSubmission submission, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(submission);

        ConnectedPlayer author = _sessionVerifier.Verify(sessionToken, now);
        IReadOnlyList<int> activeParticipantAccountIds = _matchRepository.FindAccountIdsWithUnfinishedParticipation(
            submission.MatchId);
        if (!activeParticipantAccountIds.Contains(author.AccountId))
        {
            _logger.Warn(
                "A player without an unfinished participation wrote in a match chat. "
                + $"AccountId={author.AccountId}; MatchId={submission.MatchId}");
            throw new ChatChannelForbiddenException();
        }

        string screenedText = _chatModerator.ScreenMessage(author.AccountId, submission.Text, now);
        if (!_chatRateLimiter.TryAllowMessage(author.AccountId, now))
        {
            throw new ChatMessageRejectedException(ChatRejection.TooFast);
        }

        IEnumerable<int> otherParticipantAccountIds = activeParticipantAccountIds.Where(
            accountId => accountId != author.AccountId);
        List<int> recipientAccountIds = [.. otherParticipantAccountIds];
        var screenedSubmission = new MatchChatSubmission(submission.MatchId, screenedText);
        var message = Message.CreateForMatch(screenedSubmission, author.AccountId, now);
        long messageId = _matchRepository.SaveMatchChatMessage(message);
        var line = new ChatLine(author, screenedText, now);
        var postedLine = new PostedChatLine(messageId, line);
        _matchChatNotifier.NotifyMatchChatMessage(submission.MatchId, recipientAccountIds, postedLine);
        return postedLine;
    }
}
