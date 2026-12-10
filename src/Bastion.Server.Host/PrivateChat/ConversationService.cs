using System;
using System.Collections.Generic;
using Bastion.Contracts.Chat;
using Bastion.Contracts.PrivateChat;
using Bastion.Domain.Chat;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.PrivateChat;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Chat;
using Bastion.Server.Host.Sessions;
using CoreWCF;

namespace Bastion.Server.Host.PrivateChat;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class ConversationService : IConversationService
{
    private readonly IPrivateChatService _privateChatService;
    private readonly TimeProvider _timeProvider;

    public ConversationService(IPrivateChatService privateChatService, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(privateChatService);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _privateChatService = privateChatService;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc/>
    public ConversationEntry[] ListConversations(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<ConversationEntry[]> listConversations = () => ListConversationsThroughApplication(token);
        return TranslateConversationFailures(listConversations);
    }

    /// <inheritdoc/>
    public PrivateConversationLog OpenConversation(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string partnerCode = RequireFriendCode(friendCode);
        Func<PrivateConversationLog> openConversation = () => OpenConversationThroughApplication(token, partnerCode);
        return TranslateConversationFailures(openConversation);
    }

    /// <inheritdoc/>
    public ChatMessageReceipt SendPrivateMessage(string? sessionToken, string? friendCode, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(friendCode);
        string messageText = ChatTranslator.RequireText(text);
        var draft = new PrivateMessageDraft(recipientCode, messageText);
        Func<ChatMessageReceipt> sendPrivateMessage = () => SendPrivateMessageThroughApplication(token, draft);
        return TranslateConversationFailures(sendPrivateMessage);
    }

    /// <inheritdoc/>
    public void MarkConversationRead(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string partnerCode = RequireFriendCode(friendCode);
        Action markConversationRead = () => _privateChatService.MarkConversationRead(token, partnerCode, GetUtcNow());
        TranslateConversationFailures(markConversationRead);
    }

    private ConversationEntry[] ListConversationsThroughApplication(string token)
    {
        IReadOnlyList<ConversationSummary> summaries = _privateChatService.ListConversations(token, GetUtcNow());
        return PrivateChatTranslator.ToConversationEntries(summaries);
    }

    private static string RequireFriendCode(string? friendCode)
    {
        if (friendCode is null)
        {
            var missingFriendCode = new ChatMessageRejectedException(ChatRejection.PlayerNotFound);
            throw ChatTranslator.ToFault(missingFriendCode);
        }

        return friendCode;
    }

    private PrivateConversationLog OpenConversationThroughApplication(string token, string partnerCode)
    {
        PrivateConversation conversation = _privateChatService.OpenConversation(token, partnerCode, GetUtcNow());
        return PrivateChatTranslator.ToConversationLog(conversation);
    }

    private ChatMessageReceipt SendPrivateMessageThroughApplication(string token, PrivateMessageDraft draft)
    {
        Message message = _privateChatService.SendPrivateMessage(token, draft, GetUtcNow());
        return PrivateChatTranslator.ToReceipt(message);
    }

    private static TResult TranslateConversationFailures<TResult>(Func<TResult> operation)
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
        catch (ChatMessageRejectedException ex)
        {
            throw ChatTranslator.ToFault(ex);
        }
    }

    private static void TranslateConversationFailures(Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateConversationFailures(completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
