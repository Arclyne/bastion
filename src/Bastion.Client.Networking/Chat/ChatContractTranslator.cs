using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceModel;
using Bastion.Contracts.Chat;
using Bastion.Contracts.Notifications.Chat;

namespace Bastion.Client.Networking.Chat;

public static class ChatContractTranslator
{
    public static LobbyChatTranscript ToTranscript(LobbyChatLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        LobbyChatMessage[] logMessages = log.Messages ?? [];
        IEnumerable<ChatMessage> chatMessages = logMessages.Select(ToChatMessage);
        List<ChatMessage> messages = [.. chatMessages];
        var muteStatus = new ChatMuteStatus(log.IsMuted, log.MutedUntil);
        return new LobbyChatTranscript(messages, log.ConnectedPlayerCount, muteStatus);
    }

    public static ChatMessage ToChatMessage(ChatMessageNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return ToOtherPlayerMessage(notification.SenderNickname, notification.Text, notification.OccurredAt);
    }

    public static ChatMessage ToChatMessage(MatchChatMessageNotification notification)
    {
        ArgumentNullException.ThrowIfNull(notification);

        return ToOtherPlayerMessage(notification.SenderNickname, notification.Text, notification.OccurredAt);
    }

    public static ChatRejection ToRejection(ChatRejectionReason reason)
    {
        return reason switch
        {
            ChatRejectionReason.InvalidMessage => ChatRejection.InvalidMessage,
            ChatRejectionReason.Muted => ChatRejection.Muted,
            ChatRejectionReason.BannedTerm => ChatRejection.BannedTerm,
            ChatRejectionReason.TooFast => ChatRejection.TooFast,
            ChatRejectionReason.NotFriends => ChatRejection.NotFriends,
            ChatRejectionReason.PlayerNotFound => ChatRejection.PlayerNotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported rejection reason."),
        };
    }

    public static ChatMessageRejectedException ToMessageRejectedException(FaultException<ChatMessageRejectedFault> fault)
    {
        ArgumentNullException.ThrowIfNull(fault);

        ChatRejection rejection = ToRejection(fault.Detail.Reason);
        return new ChatMessageRejectedException(rejection, fault.Detail.MutedUntil, fault);
    }

    private static ChatMessage ToChatMessage(LobbyChatMessage message)
    {
        string senderNickname = message.SenderNickname ?? string.Empty;
        var author = new ChatAuthor(senderNickname, message.IsOwn);
        string text = message.Text ?? string.Empty;
        return new ChatMessage(author, text, message.SentAt);
    }

    private static ChatMessage ToOtherPlayerMessage(string? senderNickname, string? text, DateTime sentAt)
    {
        string authorNickname = senderNickname ?? string.Empty;
        var author = new ChatAuthor(authorNickname, isOwn: false);
        string messageText = text ?? string.Empty;
        return new ChatMessage(author, messageText, sentAt);
    }
}
