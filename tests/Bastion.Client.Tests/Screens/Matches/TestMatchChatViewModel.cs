using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Chat;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Reports;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Screens.MainMenu.Chat.LobbyChat;
using Bastion.Client.Screens.Matches;
using Bastion.Client.Tests.Fakes;
using Bastion.Domain.Chat;
using Bastion.Domain.Matches;
using Xunit;

namespace Bastion.Client.Tests.Screens.Matches;

public sealed class TestMatchChatViewModel : IDisposable
{
    private const string MessageText = "Good luck";
    private const string BlankText = "   ";
    private const string RivalMessageText = "You too";
    private const string TooFastMessage = "The player is sending messages too fast.";
    private const int OtherMatchId = 40;
    private const int FirstMessageNumber = 1;
    private const int SecondMessageNumber = 2;
    private const int NoMessagesSent = 0;

    private static readonly DateTimeOffset _openedAt = new(2026, 11, 5, 18, 1, 0, TimeSpan.Zero);
    private static readonly DateTime _rivalSentAt = new(2026, 11, 5, 18, 1, 30, DateTimeKind.Utc);

    private readonly FakeChatClient _chatClient = new();
    private readonly MatchChatViewModel _viewModel;

    public TestMatchChatViewModel()
    {
        var timeProvider = new ManualTimeProvider(_openedAt);
        JoinedMatch joinedMatch = JoinedMatchSampleFactory.CreateWithOwnTurnOrder(Match.FirstTurnOrder);
        Func<MatchChatViewModel> createViewModel = () => new MatchChatViewModel(joinedMatch, _chatClient, timeProvider);
        _viewModel = InlineUiContext.CreateViewModel(createViewModel);
    }

    public void Dispose()
    {
        _viewModel.Dispose();
    }

    [Fact]
    public void SanctionApplied_ChatSanction_BlocksWriting()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, _rivalSentAt.AddDays(1));

        _chatClient.RaiseSanctionApplied(sanction);

        Assert.False(_viewModel.CanWrite);
    }

    [Fact]
    public void SanctionApplied_ChatSanction_ShowsTheMuteEnd()
    {
        DateTime mutedUntil = _rivalSentAt.AddDays(1);
        var timeProvider = new ManualTimeProvider(_openedAt);
        string localEnd = ChatTimeText.FormatMoment(mutedUntil, timeProvider);
        string expectedText = string.Format(CultureInfo.CurrentCulture, Strings.ChatMutedUntilFormat, localEnd);
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, mutedUntil);

        _chatClient.RaiseSanctionApplied(sanction);

        Assert.Equal(expectedText, _viewModel.StatusText);
    }

    [Fact]
    public void SanctionApplied_PermanentChatSanction_ShowsPermanentMute()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Chat, endsAt: null);

        _chatClient.RaiseSanctionApplied(sanction);

        Assert.Equal(Strings.ChatMutedPermanently, _viewModel.StatusText);
    }

    [Fact]
    public void SanctionApplied_AccountSanction_KeepsWriting()
    {
        var sanction = new SanctionAppliedEventArgs(SanctionReach.Account, _rivalSentAt.AddDays(7));

        _chatClient.RaiseSanctionApplied(sanction);

        Assert.True(_viewModel.CanWrite);
    }

    [Fact]
    public async Task SendMessage_ValidDraft_SendsToJoinedMatch()
    {
        _viewModel.Draft = MessageText;

        await _viewModel.SendMessage();

        Assert.Equal(JoinedMatchSampleFactory.MatchId, _chatClient.LastSentMatchId);
    }

    [Theory]
    [InlineData("Good luck, have fun!")]
    [InlineData("¡Suerte! ¿Quién mueve el peón, Ñandú?")]
    public async Task SendMessage_EnglishOrSpanishDraft_SendsSameText(string text)
    {
        _viewModel.Draft = text;

        await _viewModel.SendMessage();

        Assert.Equal(text, _chatClient.LastSentText);
    }

    [Fact]
    public async Task SendMessage_ValidDraft_ConfirmsOwnRow()
    {
        _viewModel.Draft = MessageText;

        await _viewModel.SendMessage();

        ChatMessageRowViewModel ownRow = _viewModel.Messages[0];
        Assert.False(ownRow.IsPending);
    }

    [Fact]
    public async Task SendMessage_ValidDraft_ClearsDraft()
    {
        _viewModel.Draft = MessageText;

        await _viewModel.SendMessage();

        Assert.Empty(_viewModel.Draft);
    }

    [Fact]
    public async Task SendMessage_BlankDraft_ShowsInvalidMessageStatus()
    {
        _viewModel.Draft = BlankText;
        string expectedStatus = ChatRejectionText.DescribeInvalidMessage();

        await _viewModel.SendMessage();

        Assert.Equal(expectedStatus, _viewModel.StatusText);
    }

    [Fact]
    public async Task SendMessage_BlankDraft_SendsNothing()
    {
        _viewModel.Draft = BlankText;

        await _viewModel.SendMessage();

        Assert.Equal(NoMessagesSent, _chatClient.MatchChatSendCount);
    }

    [Fact]
    public async Task Draft_ChangedAfterStatus_ClearsStatus()
    {
        _viewModel.Draft = BlankText;
        await _viewModel.SendMessage();

        _viewModel.Draft = MessageText;

        Assert.False(_viewModel.HasStatus);
    }

    [Fact]
    public async Task SendMessage_TooFast_ShowsRejectionOnRow()
    {
        var cause = new InvalidOperationException(TooFastMessage);
        _chatClient.MatchChatSendFailure = new ChatMessageRejectedException(ChatRejection.TooFast, mutedUntil: null, cause);
        _viewModel.Draft = MessageText;
        string expectedState = ChatRejectionText.Describe(ChatRejection.TooFast);

        await _viewModel.SendMessage();

        ChatMessageRowViewModel ownRow = _viewModel.Messages[0];
        Assert.Equal(expectedState, ownRow.StateText);
    }

    [Fact]
    public async Task SendMessage_ServerUnreachable_ShowsChatUnavailableOnRow()
    {
        _chatClient.MatchChatSendFailure = new ServerUnreachableException();
        _viewModel.Draft = MessageText;

        await _viewModel.SendMessage();

        ChatMessageRowViewModel ownRow = _viewModel.Messages[0];
        Assert.Equal(Strings.MatchChatUnavailable, ownRow.StateText);
    }

    [Fact]
    public void MatchChatMessageReceived_JoinedMatch_AddsRivalRow()
    {
        ChatMessage rivalMessage = CreateRivalMessage(RivalMessageText);

        _chatClient.RaiseMatchChatMessageReceived(JoinedMatchSampleFactory.MatchId, rivalMessage);

        ChatMessageRowViewModel rivalRow = _viewModel.Messages[0];
        Assert.Equal(RivalMessageText, rivalRow.Text);
    }

    [Theory]
    [InlineData("Good luck, have fun!")]
    [InlineData("¡Suerte! ¿Quién mueve el peón, Ñandú?")]
    public void MatchChatMessageReceived_EnglishOrSpanishText_ShowsSameText(string text)
    {
        ChatMessage rivalMessage = CreateRivalMessage(text);

        _chatClient.RaiseMatchChatMessageReceived(JoinedMatchSampleFactory.MatchId, rivalMessage);

        ChatMessageRowViewModel rivalRow = _viewModel.Messages[0];
        Assert.Equal(text, rivalRow.Text);
    }

    [Fact]
    public void MatchChatMessageReceived_OtherMatch_IgnoresMessage()
    {
        ChatMessage rivalMessage = CreateRivalMessage(RivalMessageText);

        _chatClient.RaiseMatchChatMessageReceived(OtherMatchId, rivalMessage);

        Assert.Empty(_viewModel.Messages);
    }

    [Fact]
    public void MatchChatMessageReceived_OverMaximumRecentMessages_DropsOldestMessage()
    {
        ReceiveMessagesUpToMaximum();
        ChatMessage overflowingMessage = CreateRivalMessage(RivalMessageText);
        string expectedOldestText = SecondMessageNumber.ToString(CultureInfo.InvariantCulture);

        _chatClient.RaiseMatchChatMessageReceived(JoinedMatchSampleFactory.MatchId, overflowingMessage);

        ChatMessageRowViewModel oldestRow = _viewModel.Messages[0];
        Assert.Equal(expectedOldestText, oldestRow.Text);
    }

    [Fact]
    public void Dispose_Subscribed_RemovesMessageHandler()
    {
        _viewModel.Dispose();

        bool hasSubscribers = _chatClient.HasMatchChatSubscribers();
        Assert.False(hasSubscribers);
    }

    private void ReceiveMessagesUpToMaximum()
    {
        for (int messageNumber = FirstMessageNumber; messageNumber <= ChatPolicy.MaximumRecentMessages; messageNumber++)
        {
            string text = messageNumber.ToString(CultureInfo.InvariantCulture);
            ChatMessage rivalMessage = CreateRivalMessage(text);
            _chatClient.RaiseMatchChatMessageReceived(JoinedMatchSampleFactory.MatchId, rivalMessage);
        }
    }

    private static ChatMessage CreateRivalMessage(string text)
    {
        var rival = new ChatAuthor(JoinedMatchSampleFactory.RivalNickname, isOwn: false);
        return new ChatMessage(rival, text, _rivalSentAt);
    }
}
