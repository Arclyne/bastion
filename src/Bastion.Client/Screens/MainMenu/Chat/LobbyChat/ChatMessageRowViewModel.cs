using System;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Chat;

namespace Bastion.Client.Screens.MainMenu.Chat.LobbyChat;

public sealed class ChatMessageRowViewModel : MessageRowViewModel
{
    public ChatMessageRowViewModel(ChatMessage message, TimeProvider timeProvider)
        : base(timeProvider)
    {
        ArgumentNullException.ThrowIfNull(message);

        IsOwn = message.Author.IsOwn;
        AuthorNickname = message.Author.Nickname;
        Text = message.Text;
        AuthorText = IsOwn ? Strings.ChatOwnAuthor : PlayerNameText.Show(message.Author.Nickname);
        ShowSentTime(message.SentAt);
    }

    public string AuthorNickname { get; }

    public string AuthorText { get; }

    public static ChatMessageRowViewModel CreatePending(string text, DateTime createdAt, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var author = new ChatAuthor(string.Empty, isOwn: true);
        var message = new ChatMessage(author, text, createdAt);
        var row = new ChatMessageRowViewModel(message, timeProvider);
        row.MarkPending();
        return row;
    }
}
