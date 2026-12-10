using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Chat;
using Bastion.Domain.Common;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Friends.Search;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.PrivateChat;

/// <inheritdoc/>
public sealed class PrivateChatService : IPrivateChatService
{
    private readonly ISessionVerifier _sessionVerifier;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IChatModerator _chatModerator;
    private readonly IChatRateLimiter _chatRateLimiter;
    private readonly IPrivateMessageNotifier _messageNotifier;

    public PrivateChatService(
        ISessionVerifier sessionVerifier,
        IUnitOfWork unitOfWork,
        IChatModerator chatModerator,
        IChatRateLimiter chatRateLimiter,
        IPrivateMessageNotifier messageNotifier)
    {
        ArgumentNullException.ThrowIfNull(sessionVerifier);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(chatModerator);
        ArgumentNullException.ThrowIfNull(chatRateLimiter);
        ArgumentNullException.ThrowIfNull(messageNotifier);

        _sessionVerifier = sessionVerifier;
        _unitOfWork = unitOfWork;
        _chatModerator = chatModerator;
        _chatRateLimiter = chatRateLimiter;
        _messageNotifier = messageNotifier;
    }

    /// <inheritdoc/>
    public IReadOnlyList<ConversationSummary> ListConversations(string sessionToken, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        IReadOnlyList<Message> latestMessages = _unitOfWork.Messages.ListLatestPerPartner(player.AccountId);
        IReadOnlyDictionary<int, int> unreadCountsByAuthorId = _unitOfWork.Messages.CountUnreadByAuthor(
            player.AccountId);
        var friendAccountIds = new HashSet<int>(_unitOfWork.Friendships.ListFriendAccountIds(player.AccountId));
        IEnumerable<int> messagePartnerIds = latestMessages.Select(message => message.GetPartnerId(player.AccountId));
        List<int> partnerIds = [.. messagePartnerIds];
        IReadOnlyList<PlayerIdentity> partnerIdentities = _unitOfWork.Accounts.ListPlayerIdentities(partnerIds);
        var partnersById = new Dictionary<int, PlayerIdentity>(partnerIdentities.Count);
        foreach (PlayerIdentity identity in partnerIdentities)
        {
            partnersById.Add(identity.AccountId, identity);
        }

        var summaries = new List<ConversationSummary>();
        foreach (Message message in latestMessages)
        {
            int partnerId = message.GetPartnerId(player.AccountId);
            PlayerIdentity? partner = partnersById.GetValueOrDefault(partnerId);
            if (partner is null)
            {
                continue;
            }

            var conversationPartner = new ConversationPartner(partner, friendAccountIds.Contains(partnerId));
            PrivateMessageEntry lastMessage = ToMessageEntry(message, player.AccountId);
            int unreadCount = unreadCountsByAuthorId.GetValueOrDefault(partnerId);
            var summary = new ConversationSummary(conversationPartner, lastMessage, unreadCount);
            summaries.Add(summary);
        }

        IEnumerable<ConversationSummary> orderedSummaries = summaries
            .OrderByDescending(summary => summary.LastMessage.Message.SentAt);
        return [.. orderedSummaries];
    }

    /// <inheritdoc/>
    public PrivateConversation OpenConversation(string sessionToken, string friendCode, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(friendCode);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        PlayerIdentity partner = FindPartner(player.AccountId, friendCode);
        bool isFriend = IsFriend(player.AccountId, partner.AccountId);
        IReadOnlyList<Message> messages = _unitOfWork.Messages.ListConversation(
            player.AccountId,
            partner.AccountId,
            ChatPolicy.MaximumRecentMessages);
        if (!isFriend && messages.Count == 0)
        {
            throw new ChatMessageRejectedException(ChatRejection.NotFriends);
        }

        MarkPartnerMessagesRead(partner.AccountId, player.AccountId, now);
        IEnumerable<PrivateMessageEntry> messageEntries = messages
            .Select(message => ToMessageEntry(message, player.AccountId));
        List<PrivateMessageEntry> entries = [.. messageEntries];
        var conversationPartner = new ConversationPartner(partner, isFriend);
        ChatMuteStatus muteStatus = _chatModerator.FindMuteStatus(player.AccountId, now);
        return new PrivateConversation(conversationPartner, entries, muteStatus);
    }

    /// <inheritdoc/>
    public Message SendPrivateMessage(string sessionToken, PrivateMessageDraft draft, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(draft);

        PlayerIdentity author = _sessionVerifier.VerifyRegisteredIdentity(sessionToken, now);
        PlayerIdentity partner = FindPartner(author.AccountId, draft.FriendCode);
        if (!IsFriend(author.AccountId, partner.AccountId))
        {
            throw new ChatMessageRejectedException(ChatRejection.NotFriends);
        }

        string screenedText = _chatModerator.ScreenMessage(author.AccountId, draft.Text, now);
        if (!_chatRateLimiter.TryAllowMessage(author.AccountId, now))
        {
            throw new ChatMessageRejectedException(ChatRejection.TooFast);
        }

        var route = new MessageRoute(author.AccountId, partner.AccountId);
        var message = Message.CreatePrivate(route, screenedText, now);
        _unitOfWork.Messages.Add(message);
        _unitOfWork.SaveChanges();
        var delivery = new PrivateMessageDelivery(author, message);
        _messageNotifier.NotifyPrivateMessage(delivery);
        return message;
    }

    /// <inheritdoc/>
    public void MarkConversationRead(string sessionToken, string friendCode, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(friendCode);

        ConnectedPlayer player = _sessionVerifier.VerifyRegistered(sessionToken, now);
        PlayerIdentity partner = FindPartner(player.AccountId, friendCode);
        MarkPartnerMessagesRead(partner.AccountId, player.AccountId, now);
    }

    private static PrivateMessageEntry ToMessageEntry(Message message, int readerAccountId)
    {
        bool isOwn = message.IsSentBy(readerAccountId);
        return new PrivateMessageEntry(message, isOwn);
    }

    private PlayerIdentity FindPartner(int accountId, string friendCode)
    {
        Lookup<PlayerIdentity> foundPartner = PlayerDirectory.FindByFriendCode(_unitOfWork.Accounts, friendCode);
        if (!foundPartner.IsFound || foundPartner.GetValue().AccountId == accountId)
        {
            throw new ChatMessageRejectedException(ChatRejection.PlayerNotFound);
        }

        return foundPartner.GetValue();
    }

    private bool IsFriend(int accountId, int partnerAccountId)
    {
        IReadOnlyList<int> friendAccountIds = _unitOfWork.Friendships.ListFriendAccountIds(accountId);
        return friendAccountIds.Contains(partnerAccountId);
    }

    private void MarkPartnerMessagesRead(int partnerAccountId, int readerAccountId, DateTime now)
    {
        var route = new MessageRoute(partnerAccountId, readerAccountId);
        _unitOfWork.Messages.MarkRead(route, now);
    }
}
