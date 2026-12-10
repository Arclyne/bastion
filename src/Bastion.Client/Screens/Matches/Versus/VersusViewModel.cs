using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Domain.Matches;
using Gum.Mvvm;

namespace Bastion.Client.Screens.Matches.Versus;

public sealed class VersusViewModel : ViewModel, IDisposable
{
    public const int CountdownSeconds = MatchClockPolicy.OpeningDelaySeconds;

    private const int CountdownTickSeconds = 1;
    private const int OneRival = 1;

    private static readonly TimeSpan _countdownTick = TimeSpan.FromSeconds(CountdownTickSeconds);

    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _countdownTimer;
    private bool _isCountingDown = true;
    private int _secondsLeft = CountdownSeconds;

    public VersusViewModel(JoinedMatch joinedMatch, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _uiContext = SynchronizationContext.Current;
        FoundMatchFormat format = joinedMatch.FoundMatch.Format;
        Own = ToVersusPlayer(joinedMatch.FindOwnParticipant());
        IEnumerable<VersusPlayer> orderedRivals = joinedMatch.FoundMatch.Participants
            .Where(participant => !joinedMatch.IsOwnParticipant(participant))
            .OrderBy(participant => participant.TurnOrder)
            .Select(ToVersusPlayer);
        Rivals = [.. orderedRivals];
        int seatCount = joinedMatch.FoundMatch.Participants.Count;
        IsFreeForAll = Rivals.Count > OneRival;
        ModeText = DescribeMode(seatCount, format, IsFreeForAll);
        CountdownText = FormatCountdown(_secondsLeft);
        _countdownTimer = timeProvider.CreateTimer(HandleCountdownTick, state: null, _countdownTick, _countdownTick);
    }

    public VersusPlayer Own { get; }

    public IReadOnlyList<VersusPlayer> Rivals { get; }

    public string ModeText { get; }

    public bool IsFreeForAll { get; }

    public string CountdownText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public event EventHandler? CountdownFinished;

    public async Task ShowPhotos(ProfilePhotoCache photos)
    {
        ArgumentNullException.ThrowIfNull(photos);

        List<VersusPlayer> players = [Own, .. Rivals];
        foreach (VersusPlayer player in players.Where(candidate => candidate.Avatar.HasPhoto))
        {
            byte[] photo = await photos.ReadPhoto(player.Nickname, player.Avatar);
            player.ShowPhoto(photo);
        }
    }

    public void SkipCountdown()
    {
        if (!_isCountingDown)
        {
            return;
        }

        FinishCountdown();
    }

    public void Dispose()
    {
        StopCountdown();
        _countdownTimer.Dispose();
    }

    private static VersusPlayer ToVersusPlayer(FoundMatchParticipant participant)
    {
        string eloText = MatchScreenText.FormatElo(participant.EloRating);
        PawnSymbol pawnSymbol = Participation.GetPawnSymbol(participant.TurnOrder);
        return new VersusPlayer(participant.Nickname, eloText, pawnSymbol, participant.Avatar);
    }

    private static string DescribeMode(int seatCount, FoundMatchFormat format, bool isFreeForAll)
    {
        string modeText = MatchScreenText.FormatMode(seatCount, format.BoardSize, format.WallsPerPlayer);
        if (!isFreeForAll)
        {
            return modeText;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.VersusFreeForAllFormat, modeText);
    }

    private static string FormatCountdown(int secondsLeft)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.VersusStartsInFormat, secondsLeft);
    }

    private void HandleCountdownTick(object? state)
    {
        UiThread.Run(_uiContext, AdvanceCountdown);
    }

    private void AdvanceCountdown()
    {
        if (!_isCountingDown)
        {
            return;
        }

        _secondsLeft--;
        if (_secondsLeft > 0)
        {
            CountdownText = FormatCountdown(_secondsLeft);
            return;
        }

        FinishCountdown();
    }

    private void FinishCountdown()
    {
        StopCountdown();
        OnCountdownFinished();
    }

    private void StopCountdown()
    {
        _isCountingDown = false;
        _countdownTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void OnCountdownFinished()
    {
        CountdownFinished?.Invoke(this, EventArgs.Empty);
    }
}
