using System;
using Bastion.Contracts.Chat;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.LobbyChat;
using Bastion.Server.Application.Chat.MatchChat;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.Chat;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ChatService : IChatService
{
    private readonly ILobbyChatService _lobbyChatService;
    private readonly IMatchChatService _matchChatService;
    private readonly TimeProvider _timeProvider;

    public ChatService(
        ILobbyChatService lobbyChatService,
        IMatchChatService matchChatService,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(lobbyChatService);
        ArgumentNullException.ThrowIfNull(matchChatService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _lobbyChatService = lobbyChatService;
        _matchChatService = matchChatService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public ChatMessageReceipt SendChatMessage(string? sessionToken, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string messageText = ChatTranslator.RequireText(text);
        Func<ChatMessageReceipt> sendChatMessage = () => SendChatMessageThroughApplication(token, messageText);
        return TranslateChatFailures(sendChatMessage);
    }

    /// <inheritdoc/>
    public LobbyChatLog OpenLobbyChat(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<LobbyChatLog> openLobbyChat = () => OpenLobbyChatThroughApplication(token);
        return TranslateChatFailures(openLobbyChat);
    }

    /// <inheritdoc/>
    public ChatMessageReceipt SendMatchChatMessage(string? sessionToken, int matchId, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string messageText = ChatTranslator.RequireText(text);
        var submission = new MatchChatSubmission(matchId, messageText);
        Func<ChatMessageReceipt> sendMatchChatMessage = () => SendMatchChatMessageThroughApplication(token, submission);
        return TranslateChatFailures(sendMatchChatMessage);
    }

    private ChatMessageReceipt SendChatMessageThroughApplication(string token, string messageText)
    {
        PostedChatLine postedLine = _lobbyChatService.SendMessage(token, messageText, GetUtcNow());
        return ChatTranslator.ToReceipt(postedLine);
    }

    private LobbyChatLog OpenLobbyChatThroughApplication(string token)
    {
        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(token, GetUtcNow());
        return ChatTranslator.ToChatLog(history);
    }

    private ChatMessageReceipt SendMatchChatMessageThroughApplication(string token, MatchChatSubmission submission)
    {
        PostedChatLine postedLine = _matchChatService.SendMessage(token, submission, GetUtcNow());
        return ChatTranslator.ToReceipt(postedLine);
    }

    private static TResult TranslateChatFailures<TResult>(Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (GuestAccountException ex)
        {
            throw ChatTranslator.ToFault(ex);
        }
        catch (ChatChannelForbiddenException ex)
        {
            throw ChatTranslator.ToFault(ex);
        }
        catch (ChatMessageRejectedException ex)
        {
            throw ChatTranslator.ToFault(ex);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
