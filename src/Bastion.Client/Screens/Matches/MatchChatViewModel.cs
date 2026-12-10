using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Chat;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Chat.LobbyChat;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Matches;

public sealed class MatchChatViewModel : ChatComposerViewModel, IDisposable
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchChatViewModel));

    private readonly JoinedMatch _joinedMatch;
    private readonly IChatClient _chat;
    private readonly SynchronizationContext? _uiContext;

    public MatchChatViewModel(JoinedMatch joinedMatch, IChatClient chat, TimeProvider timeProvider)
        : base(timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(chat);

        _joinedMatch = joinedMatch;
        _chat = chat;
        _uiContext = SynchronizationContext.Current;
        Messages = [];
        _chat.MatchChatMessagePosted += HandleMatchChatMessagePosted;
        _chat.SanctionApplied += HandleSanctionApplied;
    }

    public ObservableCollection<ChatMessageRowViewModel> Messages { get; }

    public bool IsMuted
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsMuted))]
    public override bool CanWrite => !IsMuted;

    [DependsOn(nameof(IsSending))]
    [DependsOn(nameof(IsMuted))]
    public override bool CanSend => !IsSending && !IsMuted;

    public async Task SendMessage()
    {
        if (IsSending)
        {
            return;
        }

        string trimmedText = TakeValidDraft();
        if (trimmedText.Length == 0)
        {
            return;
        }

        DateTime createdAt = GetUtcNow();
        var row = ChatMessageRowViewModel.CreatePending(trimmedText, createdAt, TimeProvider);
        AddRecentMessage(Messages, row);
        Draft = string.Empty;
        IsSending = true;
        try
        {
            DateTime sentAt = await Task.Run(() => SendInJoinedMatch(trimmedText));
            row.Confirm(sentAt);
        }
        catch (ChatMessageRejectedException ex)
        {
            _logger.Warn($"The server turned down a match chat message. Rejection={ex.Rejection}", ex);
            row.Fail(ChatRejectionText.Describe(ex.Rejection));
        }
        catch (ChatChannelForbiddenException ex)
        {
            _logger.Warn(
                "The server turned down the match chat message because the player has no unfinished participation "
                + "in that match.",
                ex);
            row.Fail(Strings.MatchChatUnavailable);
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The match chat message could not be sent because the session is no longer valid.", ex);
            row.Fail(Strings.MatchChatUnavailable);
        }
        catch (ServerUnreachableException ex)
        {
            ReportSendMessageFailure(row, ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportSendMessageFailure(row, ex);
        }
        catch (ServerErrorException ex)
        {
            ReportSendMessageFailure(row, ex);
        }
        finally
        {
            IsSending = false;
        }
    }

    public void Dispose()
    {
        _chat.MatchChatMessagePosted -= HandleMatchChatMessagePosted;
        _chat.SanctionApplied -= HandleSanctionApplied;
    }

    private void HandleSanctionApplied(object? sender, SanctionAppliedEventArgs e)
    {
        if (e.Reach != SanctionReach.Chat)
        {
            return;
        }

        Action showChatSanction = () => ShowChatSanction(e.EndsAt);
        UiThread.Run(_uiContext, showChatSanction);
    }

    private void ShowChatSanction(DateTime? endsAt)
    {
        var muteStatus = new ChatMuteStatus(IsMuted: true, endsAt);
        IsMuted = true;
        Draft = string.Empty;
        StatusText = ChatRejectionText.DescribeMuteStatus(muteStatus, TimeProvider);
    }

    private void HandleMatchChatMessagePosted(object? sender, MatchChatMessagePostedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        var row = new ChatMessageRowViewModel(e.Message, TimeProvider);
        Action addRecentMessage = () => AddRecentMessage(Messages, row);
        UiThread.Run(_uiContext, addRecentMessage);
    }

    private DateTime SendInJoinedMatch(string text)
    {
        return _chat.SendMatchChatMessage(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId, text);
    }

    private static void ReportSendMessageFailure(ChatMessageRowViewModel row, Exception cause)
    {
        _logger.Error("A match chat message could not be sent.", cause);
        row.Fail(Strings.MatchChatUnavailable);
    }
}
