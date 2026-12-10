using System;
using System.Data.Common;
using Bastion.Contracts.Chat;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;

namespace Bastion.Server.Host.Chat;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ChatService : IChatService
{
    private const string ServerFailureReason = "The server could not complete the chat operation.";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ChatService));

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
        return TranslateChatFailures(nameof(SendChatMessage), sendChatMessage);
    }

    /// <inheritdoc/>
    public LobbyChatLog OpenLobbyChat(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<LobbyChatLog> openLobbyChat = () => OpenLobbyChatThroughApplication(token);
        return TranslateChatFailures(nameof(OpenLobbyChat), openLobbyChat);
    }

    /// <inheritdoc/>
    public ChatMessageReceipt SendMatchChatMessage(string? sessionToken, int matchId, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string messageText = ChatTranslator.RequireText(text);
        var submission = new MatchChatSubmission(matchId, messageText);
        Func<ChatMessageReceipt> sendMatchChatMessage = () => SendMatchChatMessageThroughApplication(token, submission);
        return TranslateChatFailures(nameof(SendMatchChatMessage), sendMatchChatMessage);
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

    private static TResult TranslateChatFailures<TResult>(string operationName, Func<TResult> operation)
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
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"The match repository could not be used. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
