using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Contracts.Chat;

namespace Bastion.Client.Networking.Chat;

public sealed class ChatClient : IChatClient
{
    private readonly IServiceChannel<IChatService> _channel;
    private readonly INotificationClient _notificationClient;

    public ChatClient(IServiceChannel<IChatService> channel, INotificationClient notificationClient)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(notificationClient);

        _channel = channel;
        _notificationClient = notificationClient;
    }

    public event EventHandler<MatchChatMessageReceivedEventArgs>? MatchChatMessageReceived
    {
        add => _notificationClient.MatchChatMessageReceived += value;
        remove => _notificationClient.MatchChatMessageReceived -= value;
    }

    public event EventHandler<SanctionAppliedEventArgs>? SanctionApplied
    {
        add => _notificationClient.SanctionApplied += value;
        remove => _notificationClient.SanctionApplied -= value;
    }

    public DateTime SendLobbyChatMessage(string sessionToken, string text)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(text);

        Func<IChatService, ChatMessageReceipt> sendLobbyChatMessage = service => service.SendChatMessage(
            sessionToken,
            text);
        ChatMessageReceipt receipt = Call(sendLobbyChatMessage);
        return receipt.SentAt;
    }

    public DateTime SendMatchChatMessage(string sessionToken, int matchId, string text)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(text);

        Func<IChatService, ChatMessageReceipt> sendMatchChatMessage = service => service.SendMatchChatMessage(
            sessionToken,
            matchId,
            text);
        ChatMessageReceipt receipt = Call(sendMatchChatMessage);
        return receipt.SentAt;
    }

    public LobbyChatTranscript OpenLobbyChat(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IChatService, LobbyChatLog> openLobbyChat = service => service.OpenLobbyChat(sessionToken);
        LobbyChatLog log = Call(openLobbyChat);
        return ChatContractTranslator.ToTranscript(log);
    }

    private TResult Call<TResult>(Func<IChatService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        Exception translated = cause switch
        {
            FaultException<ChatMessageRejectedFault> rejected => ChatContractTranslator.ToMessageRejectedException(rejected),
            FaultException<ChatChannelForbiddenFault> => new ChatChannelForbiddenException(cause),
            _ => ServiceFailureTranslator.ToServiceCallException(cause),
        };
        return translated;
    }
}
