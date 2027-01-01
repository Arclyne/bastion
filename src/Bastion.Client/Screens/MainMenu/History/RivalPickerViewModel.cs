using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Screens.MainMenu.Profile;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class RivalPickerViewModel : ViewModel
{
    private const int MaximumRivalCount = 3;
    private const int OnlyRivalIndex = 0;
    private const int OneRival = 1;
    private const int NoRivals = 0;

    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _nextAnswerTime;

    public RivalPickerViewModel(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        _timeProvider = timeProvider;
        Options = CreateOptions();
    }

    public event EventHandler<ProfileRequestedEventArgs>? ProfileRequested;

    public static TimeSpan PauseBeforeAnswer { get; } = TimeSpan.FromMilliseconds(500);

    public IReadOnlyList<RivalOptionViewModel> Options { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public void Pick(IReadOnlyList<string> nicknames)
    {
        ArgumentNullException.ThrowIfNull(nicknames);

        if (nicknames.Count == NoRivals)
        {
            return;
        }

        if (nicknames.Count == OneRival)
        {
            RequestProfile(nicknames[OnlyRivalIndex]);
            return;
        }

        ShowOptions(nicknames);
        _nextAnswerTime = _timeProvider.GetUtcNow() + PauseBeforeAnswer;
        IsOpen = true;
    }

    public void Choose(RivalOptionViewModel option)
    {
        ArgumentNullException.ThrowIfNull(option);

        if (IsTooSoonToAnswer())
        {
            return;
        }

        IsOpen = false;
        RequestProfile(option.Nickname);
    }

    public void Cancel()
    {
        if (IsTooSoonToAnswer())
        {
            return;
        }

        Close();
    }

    public void Close()
    {
        IsOpen = false;
    }

    private static List<RivalOptionViewModel> CreateOptions()
    {
        List<RivalOptionViewModel> options = [];
        for (int optionIndex = 0; optionIndex < MaximumRivalCount; optionIndex++)
        {
            options.Add(new RivalOptionViewModel());
        }

        return options;
    }

    private bool IsTooSoonToAnswer()
    {
        return _timeProvider.GetUtcNow() < _nextAnswerTime;
    }

    private void ShowOptions(IReadOnlyList<string> nicknames)
    {
        for (int optionIndex = 0; optionIndex < MaximumRivalCount; optionIndex++)
        {
            string nickname = nicknames.ElementAtOrDefault(optionIndex) ?? string.Empty;
            Options[optionIndex].Show(nickname);
        }
    }

    private void RequestProfile(string nickname)
    {
        var profileRequest = new ProfileRequestedEventArgs(nickname);
        ProfileRequested?.Invoke(this, profileRequest);
    }
}
