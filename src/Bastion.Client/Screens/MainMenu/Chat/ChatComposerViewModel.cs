using System;
using System.Collections.ObjectModel;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Domain.Chat;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Chat;

public abstract class ChatComposerViewModel : ViewModel
{
    private const int CounterWarningMargin = 20;
    private const int CounterVisibleFromLength = ChatPolicy.MaximumMessageLength - CounterWarningMargin;
    private const int OldestMessageIndex = 0;

    protected ChatComposerViewModel(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        TimeProvider = timeProvider;
        Draft = string.Empty;
        CounterText = string.Empty;
        StatusText = string.Empty;
    }

    protected TimeProvider TimeProvider { get; }

    public string Draft
    {
        get => Get<string>();
        set
        {
            if (value is null || !Set(value))
            {
                return;
            }

            StatusText = string.Empty;
            UpdateCounter();
        }
    }

    public string CounterText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsCounterVisible
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string StatusText
    {
        get => Get<string>();
        protected set => Set(value);
    }

    [DependsOn(nameof(StatusText))]
    public bool HasStatus => StatusText.Length > 0;

    protected bool IsSending
    {
        get => Get<bool>();
        set => Set(value);
    }

    public abstract bool CanWrite { get; }

    public abstract bool CanSend { get; }

    protected static TimeProvider GetTimeProvider(ChatContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.TimeProvider;
    }

    protected static string FormatText(string format, params object[] arguments)
    {
        ArgumentNullException.ThrowIfNull(format);
        ArgumentNullException.ThrowIfNull(arguments);

        return string.Format(CultureInfo.CurrentCulture, format, arguments);
    }

    protected static void AddRecentMessage<TRow>(ObservableCollection<TRow> messages, TRow row)
    {
        ArgumentNullException.ThrowIfNull(messages);
        ArgumentNullException.ThrowIfNull(row);

        messages.Add(row);
        if (messages.Count > ChatPolicy.MaximumRecentMessages)
        {
            messages.RemoveAt(OldestMessageIndex);
        }
    }

    protected DateTime GetUtcNow()
    {
        DateTimeOffset now = TimeProvider.GetUtcNow();
        return now.UtcDateTime;
    }

    protected DateTime GetLocalToday()
    {
        return ChatTimeText.GetLocalToday(TimeProvider);
    }

    protected string TakeValidDraft()
    {
        string text = Draft;
        if (!ChatPolicy.IsValidMessage(text))
        {
            StatusText = ChatRejectionText.DescribeInvalidMessage();
            return string.Empty;
        }

        string trimmedText = text.Trim();
        return trimmedText;
    }

    private void UpdateCounter()
    {
        int length = Draft.Length;
        IsCounterVisible = length >= CounterVisibleFromLength;
        CounterText = FormatText(Strings.ChatCounterFormat, length, ChatPolicy.MaximumMessageLength);
    }
}
