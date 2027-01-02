using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Domain.Rooms;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed class JoinRoomDialogViewModel : ViewModel, IDisposable
{
    private static readonly TimeSpan _tick = TimeSpan.FromSeconds(1);
    private static readonly char[] _wordSeparators = [' ', ':', '\t', '\r', '\n'];
    private static readonly char[] _punctuationMarks = ['-', ',', '.', ';', '/', '_'];

    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _retryTimer;
    private DateTimeOffset _retryAt;

    public JoinRoomDialogViewModel(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
        _retryTimer = timeProvider.CreateTimer(HandleRetryTick, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        CodeText = string.Empty;
        ErrorText = string.Empty;
    }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string CodeText
    {
        get => Get<string>();
        set => ShowTypedCode(NormalizeCode(value));
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsSending
    {
        get => Get<bool>();
        set => Set(value);
    }

    public bool IsWaitingRetry
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    [DependsOn(nameof(ErrorText))]
    public bool IsHintShown => !HasError;

    [DependsOn(nameof(IsSending))]
    public string EnterKey => IsSending ? nameof(Strings.RoomJoinEntering) : nameof(Strings.RoomJoinEnter);

    [DependsOn(nameof(IsSending))]
    public bool CanCancel => !IsSending;

    [DependsOn(nameof(CodeText))]
    [DependsOn(nameof(IsSending))]
    [DependsOn(nameof(IsWaitingRetry))]
    public bool CanEnter => CodeText.Length == RoomPolicy.CodeLength && !IsSending && !IsWaitingRetry;

    public void Open()
    {
        CodeText = string.Empty;
        if (!IsWaitingRetry)
        {
            ErrorText = string.Empty;
        }

        IsSending = false;
        IsOpen = true;
    }

    public void Cancel()
    {
        if (!CanCancel)
        {
            return;
        }

        Close();
    }

    public void Close()
    {
        IsOpen = false;
    }

    public bool AcceptCode()
    {
        if (RoomPolicy.IsValidCode(CodeText))
        {
            ErrorText = string.Empty;
            return true;
        }

        ErrorText = Strings.RoomJoinInvalid;
        return false;
    }

    public void ShowRejection(RoomRejection rejection, TimeSpan retryDelay)
    {
        if (rejection == RoomRejection.TooManyAttempts)
        {
            StartRetryWait(retryDelay);
            return;
        }

        ErrorText = RoomRejectionText.DescribeJoin(rejection);
    }

    public void ShowError(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ErrorText = text;
    }

    public void Dispose()
    {
        _retryTimer.Dispose();
    }

    private static string NormalizeCode(string? typedText)
    {
        string text = typedText ?? string.Empty;
        string letters = KeepLetters(text);
        return letters.Length > RoomPolicy.CodeLength ? FindCode(text, letters) : letters;
    }

    private static string FindCode(string text, string letters)
    {
        List<string> codeWords = ListCodeWords(text);
        string foundWord = codeWords.LastOrDefault(IsWrittenLikeCode)
            ?? codeWords.LastOrDefault()
            ?? letters[..RoomPolicy.CodeLength];
        string foundCode = KeepLetters(foundWord);
        return foundCode;
    }

    private static List<string> ListCodeWords(string text)
    {
        string[] words = text.Split(_wordSeparators);
        IEnumerable<string> pieces = words.SelectMany(word => word.Split(_punctuationMarks));
        IEnumerable<string> candidates = pieces.Concat(words);
        return [.. candidates.Where(IsCodeWord)];
    }

    private static bool IsCodeWord(string word)
    {
        string letters = KeepLetters(word);
        return RoomPolicy.IsValidCode(letters);
    }

    private static bool IsWrittenLikeCode(string word)
    {
        return word.Any(char.IsAsciiDigit) || !word.Any(char.IsAsciiLetterLower);
    }

    private static string KeepLetters(string text)
    {
        IEnumerable<char> keptCharacters = text.Where(char.IsAsciiLetterOrDigit);
        string letters = string.Concat(keptCharacters);
        return letters.ToUpper(CultureInfo.InvariantCulture);
    }

    private void ShowTypedCode(string code)
    {
        bool isCodeChanged = code != CodeText;
        Set(code, nameof(CodeText));
        if (isCodeChanged && !IsWaitingRetry)
        {
            ErrorText = string.Empty;
        }
    }

    private void StartRetryWait(TimeSpan retryDelay)
    {
        _retryAt = _timeProvider.GetUtcNow() + retryDelay;
        IsWaitingRetry = true;
        ErrorText = Strings.RoomJoinTooMany;
        _retryTimer.Change(_tick, _tick);
        EndRetryWaitWhenDue();
    }

    private void EndRetryWaitWhenDue()
    {
        if (_timeProvider.GetUtcNow() < _retryAt)
        {
            return;
        }

        _retryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        IsWaitingRetry = false;
        ErrorText = string.Empty;
    }

    private void HandleRetryTick(object? state)
    {
        UiThread.Run(_uiContext, EndRetryWaitWhenDue);
    }
}
