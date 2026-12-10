using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Chat;
using Bastion.Domain.Moderation;
using Bastion.Server.Application.Chat;
using Bastion.Server.Application.Chat.LobbyChat;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Xunit;

namespace Bastion.Server.Application.Tests.Chat;

public sealed class TestLobbyChatService
{
    private const int AccountId = 4;
    private const string Nickname = "marta_muros";
    private const string Token = "marta-token";
    private const int OtherAccountId = 3;
    private const string OtherNickname = "luis_quo";
    private const string OtherToken = "luis-token";
    private const string UnknownToken = "unknown-token";
    private const string GuestToken = "guest-token";
    private const string BannedTerm = "fool";
    private const int ListenerCount = 7;
    private const string CleanText = "hello";
    private const string PaddedText = "  hello  ";
    private const string BlankText = "   ";
    private const long FirstMessageId = 1;
    private const string ShoutedBannedText = "you are a FOOL";
    private const string RepeatedText = "again";
    private const string FirstText = "first";
    private const string SecondText = "second";
    private const char FillerCharacter = 'a';
    private const int SanctionDays = 1;
    private const int SecondsBeforeRefill = 1;
    private const int BurstAndOneLines = ChatPolicy.MessageBurstSize + 1;
    private const string ManyPlayersTokenPrefix = "player-";
    private const string ManyPlayersNicknamePrefix = "player_";

    private static readonly DateTime _now = new(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _muteEnd = _now.AddDays(SanctionDays);
    private static readonly DateTime _beforeRefill = _now.AddSeconds(SecondsBeforeRefill);
    private static readonly ConnectedPlayer _player = new(AccountId, Nickname);
    private static readonly ConnectedPlayer _otherPlayer = new(OtherAccountId, OtherNickname);

    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeChatBroadcaster _broadcaster = new();
    private readonly LobbyChatService _lobbyChatService;

    public TestLobbyChatService()
    {
        var moderator = new ChatModerator(_unitOfWork);
        var chatRateLimiter = new ChatRateLimiter();
        var chatRoom = new LobbyChatRoom(_broadcaster);
        _lobbyChatService = new LobbyChatService(_sessionVerifier, moderator, chatRateLimiter, chatRoom);
    }

    [Fact]
    public void SendMessage_InvalidSession_ThrowsInvalidSessionException()
    {
        Action send = () => _lobbyChatService.SendMessage(UnknownToken, CleanText, _now);

        Assert.Throws<InvalidSessionException>(send);
    }

    [Fact]
    public void SendMessage_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action send = () => _lobbyChatService.SendMessage(GuestToken, CleanText, _now);

        Assert.Throws<GuestAccountException>(send);
    }

    [Fact]
    public void SendMessage_BlankText_RejectsInvalidMessage()
    {
        _sessionVerifier.Add(Token, _player);
        Action send = () => _lobbyChatService.SendMessage(Token, BlankText, _now);

        Exception? exception = Record.Exception(send);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(ChatRejection.InvalidMessage, rejection?.Rejection);
    }

    [Fact]
    public void SendMessage_TooLongText_RejectsInvalidMessage()
    {
        _sessionVerifier.Add(Token, _player);
        const int TooLongLength = ChatPolicy.MaximumMessageLength + 1;
        string tooLongText = new(FillerCharacter, TooLongLength);
        Action send = () => _lobbyChatService.SendMessage(Token, tooLongText, _now);

        Exception? exception = Record.Exception(send);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(ChatRejection.InvalidMessage, rejection?.Rejection);
    }

    [Fact]
    public void SendMessage_PaddedText_BroadcastsTrimmedText()
    {
        _sessionVerifier.Add(Token, _player);

        _lobbyChatService.SendMessage(Token, PaddedText, _now);

        PostedChatLine broadcastLine = _broadcaster.Lines[0];
        Assert.Equal(CleanText, broadcastLine.Line.Text);
    }

    [Theory]
    [InlineData("Good game, well played!")]
    [InlineData("¿Otra partida? ¡Qué peón, Ñandú!")]
    public void SendMessage_EnglishOrSpanishText_BroadcastsSameText(string text)
    {
        _sessionVerifier.Add(Token, _player);

        _lobbyChatService.SendMessage(Token, text, _now);

        PostedChatLine broadcastLine = _broadcaster.Lines[0];
        Assert.Equal(text, broadcastLine.Line.Text);
    }

    [Fact]
    public void SendMessage_ValidText_BroadcastsSender()
    {
        _sessionVerifier.Add(Token, _player);

        _lobbyChatService.SendMessage(Token, CleanText, _now);

        PostedChatLine broadcastLine = _broadcaster.Lines[0];
        Assert.Equal(AccountId, broadcastLine.Line.Sender.AccountId);
    }

    [Fact]
    public void SendMessage_ValidText_ReturnsPostedLine()
    {
        _sessionVerifier.Add(Token, _player);
        var expectedLine = new ChatLine(_player, CleanText, _now);
        var expectedPostedLine = new PostedChatLine(FirstMessageId, expectedLine);

        PostedChatLine postedLine = _lobbyChatService.SendMessage(Token, CleanText, _now);

        Assert.Equal(expectedPostedLine, postedLine);
    }

    [Fact]
    public void SendMessage_TemporaryChatSanction_RejectsMuted()
    {
        _sessionVerifier.Add(Token, _player);
        AddSanction(SanctionScope.Chat, _muteEnd);
        Action send = () => _lobbyChatService.SendMessage(Token, CleanText, _now);

        Exception? exception = Record.Exception(send);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(ChatRejection.Muted, rejection?.Rejection);
    }

    [Fact]
    public void SendMessage_TemporaryChatSanction_ReportsMuteEnd()
    {
        _sessionVerifier.Add(Token, _player);
        AddSanction(SanctionScope.Chat, _muteEnd);
        Action send = () => _lobbyChatService.SendMessage(Token, CleanText, _now);

        Exception? exception = Record.Exception(send);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(_muteEnd, rejection?.MutedUntil);
    }

    [Fact]
    public void SendMessage_EndedChatSanction_BroadcastsMessage()
    {
        _sessionVerifier.Add(Token, _player);
        DateTime muteEnd = _now.AddDays(-SanctionDays);
        AddSanction(SanctionScope.Chat, muteEnd);

        _lobbyChatService.SendMessage(Token, CleanText, _now);

        Assert.Single(_broadcaster.Lines);
    }

    [Fact]
    public void SendMessage_AccountSanctionOnly_BroadcastsMessage()
    {
        _sessionVerifier.Add(Token, _player);
        AddSanction(SanctionScope.Account, endsAt: null);

        _lobbyChatService.SendMessage(Token, CleanText, _now);

        Assert.Single(_broadcaster.Lines);
    }

    [Fact]
    public void SendMessage_BannedTerm_RejectsBannedTerm()
    {
        AddPlayerWithBannedTerm();
        Action send = () => _lobbyChatService.SendMessage(Token, ShoutedBannedText, _now);

        Exception? exception = Record.Exception(send);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(ChatRejection.BannedTerm, rejection?.Rejection);
    }

    [Fact]
    public void SendMessage_BannedTerm_DoesNotBroadcast()
    {
        AddPlayerWithBannedTerm();
        Action send = () => _lobbyChatService.SendMessage(Token, BannedTerm, _now);

        _ = Record.Exception(send);

        Assert.Empty(_broadcaster.Lines);
    }

    [Fact]
    public void SendMessage_MessageAfterFullBurst_RejectsTooFast()
    {
        AddPlayerWithFullBurst();
        Action sendAgain = () => _lobbyChatService.SendMessage(Token, RepeatedText, _beforeRefill);

        Exception? exception = Record.Exception(sendAgain);

        var rejection = exception as ChatMessageRejectedException;
        Assert.Equal(ChatRejection.TooFast, rejection?.Rejection);
    }

    [Fact]
    public void SendMessage_MessageAtRefill_BroadcastsIt()
    {
        AddPlayerWithFullBurst();
        DateTime refillTime = _now.AddSeconds(ChatPolicy.MessageRefillSeconds);

        _lobbyChatService.SendMessage(Token, RepeatedText, refillTime);

        Assert.Equal(BurstAndOneLines, _broadcaster.Lines.Count);
    }

    [Fact]
    public void SendMessage_AfterRejectedMessage_AllowsFullBurst()
    {
        AddPlayerWithBannedTerm();
        Action sendBanned = () => _lobbyChatService.SendMessage(Token, BannedTerm, _now);
        _ = Record.Exception(sendBanned);

        SendFullBurst(Token);

        Assert.Equal(ChatPolicy.MessageBurstSize, _broadcaster.Lines.Count);
    }

    [Fact]
    public void SendMessage_OtherPlayerAfterFullBurst_BroadcastsIt()
    {
        AddBothPlayers();
        SendFullBurst(Token);

        _lobbyChatService.SendMessage(OtherToken, CleanText, _beforeRefill);

        Assert.Equal(BurstAndOneLines, _broadcaster.Lines.Count);
    }

    [Fact]
    public void OpenLobbyChat_InvalidSession_ThrowsInvalidSessionException()
    {
        Action open = () => _lobbyChatService.OpenLobbyChat(UnknownToken, _now);

        Assert.Throws<InvalidSessionException>(open);
    }

    [Fact]
    public void OpenLobbyChat_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        Action open = () => _lobbyChatService.OpenLobbyChat(GuestToken, _now);

        Assert.Throws<GuestAccountException>(open);
    }

    [Fact]
    public void OpenLobbyChat_AfterMessages_ReturnsThemInOrder()
    {
        AddBothPlayers();
        _lobbyChatService.SendMessage(Token, FirstText, _now);
        _lobbyChatService.SendMessage(OtherToken, SecondText, _now);
        string[] expectedTexts = [FirstText, SecondText];

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        IEnumerable<string> texts = history.Entries.Select(entry => entry.PostedLine.Line.Text);
        Assert.Equal(expectedTexts, texts);
    }

    [Fact]
    public void OpenLobbyChat_OwnMessage_MarksItAsOwn()
    {
        AddPlayerWithSentMessage();

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        ChatHistoryEntry entry = history.Entries[0];
        Assert.True(entry.IsOwn);
    }

    [Fact]
    public void OpenLobbyChat_OtherPlayerMessage_DoesNotMarkItAsOwn()
    {
        AddBothPlayers();
        _lobbyChatService.SendMessage(OtherToken, CleanText, _now);

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        ChatHistoryEntry entry = history.Entries[0];
        Assert.False(entry.IsOwn);
    }

    [Fact]
    public void OpenLobbyChat_ManyMessages_ReturnsOnlyRecentCount()
    {
        _sessionVerifier.Add(Token, _player);
        const int MessageCount = ChatPolicy.MaximumRecentMessages + 1;
        SendMessagesFromManyPlayers(MessageCount);

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        Assert.Equal(ChatPolicy.MaximumRecentMessages, history.Entries.Count);
    }

    [Fact]
    public void OpenLobbyChat_Always_ReturnsListenerCount()
    {
        _sessionVerifier.Add(Token, _player);
        _broadcaster.ListenerCount = ListenerCount;

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        Assert.Equal(ListenerCount, history.ConnectedPlayerCount);
    }

    [Fact]
    public void OpenLobbyChat_NoSanction_ReturnsNotMuted()
    {
        _sessionVerifier.Add(Token, _player);

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        Assert.False(history.MuteStatus.IsMuted);
    }

    [Fact]
    public void OpenLobbyChat_PermanentChatSanction_ReturnsMuteWithoutEnd()
    {
        _sessionVerifier.Add(Token, _player);
        AddSanction(SanctionScope.Chat, endsAt: null);
        var expectedMuteStatus = new ChatMuteStatus(IsMuted: true, EndsAt: null);

        LobbyChatHistory history = _lobbyChatService.OpenLobbyChat(Token, _now);

        Assert.Equal(expectedMuteStatus, history.MuteStatus);
    }

    private void AddSanction(SanctionScope scope, DateTime? endsAt)
    {
        var sanction = new Sanction(AccountId, scope, endsAt);
        _unitOfWork.SanctionRepository.AddSanction(sanction);
    }

    private void AddPlayerWithBannedTerm()
    {
        _sessionVerifier.Add(Token, _player);
        _unitOfWork.BannedWordRepository.ChatTerms.Add(BannedTerm);
    }

    private void AddPlayerWithSentMessage()
    {
        _sessionVerifier.Add(Token, _player);
        _lobbyChatService.SendMessage(Token, CleanText, _now);
    }

    private void AddPlayerWithFullBurst()
    {
        _sessionVerifier.Add(Token, _player);
        SendFullBurst(Token);
    }

    private void SendFullBurst(string token)
    {
        for (int message = 0; message < ChatPolicy.MessageBurstSize; message++)
        {
            _lobbyChatService.SendMessage(token, CleanText, _now);
        }
    }

    private void AddBothPlayers()
    {
        _sessionVerifier.Add(Token, _player);
        _sessionVerifier.Add(OtherToken, _otherPlayer);
    }

    private void SendMessagesFromManyPlayers(int count)
    {
        for (int playerIndex = 0; playerIndex < count; playerIndex++)
        {
            string token = $"{ManyPlayersTokenPrefix}{playerIndex}";
            string nickname = $"{ManyPlayersNicknamePrefix}{playerIndex}";
            var player = new ConnectedPlayer(playerIndex, nickname);
            _sessionVerifier.Add(token, player);
            _lobbyChatService.SendMessage(token, CleanText, _now);
        }
    }
}
