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
        Func<IReadOnlyList<ConversationSummary>> listConversations =
            () => _privateChatService.ListConversations(token, GetUtcNow());
        IReadOnlyList<ConversationSummary> summaries = TranslateConversationFailures(listConversations);
        return PrivateChatTranslator.ToConversationEntries(summaries);
    }

    /// <inheritdoc/>
    public PrivateConversationLog OpenConversation(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string partnerCode = RequireFriendCode(friendCode);
        Func<PrivateConversation> openConversation =
            () => _privateChatService.OpenConversation(token, partnerCode, GetUtcNow());
        PrivateConversation conversation = TranslateConversationFailures(openConversation);
        return PrivateChatTranslator.ToConversationLog(conversation);
    }

    /// <inheritdoc/>
    public ChatMessageReceipt SendPrivateMessage(string? sessionToken, string? friendCode, string? text)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string recipientCode = RequireFriendCode(friendCode);
        string messageText = ChatTranslator.RequireText(text);
        var draft = new PrivateMessageDraft(recipientCode, messageText);
        Func<Message> sendPrivateMessage = () => _privateChatService.SendPrivateMessage(token, draft, GetUtcNow());
        Message message = TranslateConversationFailures(sendPrivateMessage);
        return PrivateChatTranslator.ToReceipt(message);
    }

    /// <inheritdoc/>
    public void MarkConversationRead(string? sessionToken, string? friendCode)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        string partnerCode = RequireFriendCode(friendCode);
        Action markConversationRead = () => _privateChatService.MarkConversationRead(token, partnerCode, GetUtcNow());
        TranslateConversationFailures(markConversationRead);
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
