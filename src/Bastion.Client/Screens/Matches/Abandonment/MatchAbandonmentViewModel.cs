using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Closure;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Matches.Abandonment;

public sealed class MatchAbandonmentViewModel : ViewModel, IDisposable
{
    private const int DepartureNoticeSeconds = 6;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchAbandonmentViewModel));
    private static readonly TimeSpan _departureNoticeDuration = TimeSpan.FromSeconds(DepartureNoticeSeconds);

    private readonly JoinedMatch _joinedMatch;
    private readonly MatchPlayViewModel _matchPlay;
    private readonly IMatchClient _matches;
    private readonly SynchronizationContext? _uiContext;
    private readonly List<PlayerLeftEventArgs> _departures = [];
    private readonly ITimer _departureNoticeTimer;
    private bool _isGameExitConfirmed;
    private int _previewRequestNumber;

    public MatchAbandonmentViewModel(
        JoinedMatch joinedMatch,
        MatchPlayViewModel matchPlayViewModel,
        IMatchClient matches,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(matchPlayViewModel);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _joinedMatch = joinedMatch;
        _matchPlay = matchPlayViewModel;
        _matches = matches;
        _uiContext = SynchronizationContext.Current;
        _departureNoticeTimer = timeProvider.CreateTimer(
            HandleDepartureNoticeTimer,
            state: null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        StatusText = string.Empty;
        PlayerLeftText = string.Empty;
        ConsequenceText = string.Empty;
        PreviewText = string.Empty;
        _matches.ParticipationEnded += HandleParticipationEnded;
        _matchPlay.Rejoined += HandleRejoined;
        _matchPlay.MatchEnded += HandleMatchEnded;
        _matchPlay.OwnParticipationEnded += HandleOwnParticipationEnded;
    }

    private bool IsAbandoning
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(IsAbandoning))]
    public bool CanAbandon => !IsAbandoning;

    public bool IsConfirming
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsClosingGame
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string ConsequenceText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string PreviewText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public AbandonmentPreviewTone PreviewTone
    {
        get => Get<AbandonmentPreviewTone>();
        private set => Set(value);
    }

    [DependsOn(nameof(PreviewTone))]
    public bool IsPreviewWaiting => PreviewTone == AbandonmentPreviewTone.Waiting;

    [DependsOn(nameof(PreviewTone))]
    public bool IsPreviewLoss => PreviewTone == AbandonmentPreviewTone.Loss;

    [DependsOn(nameof(PreviewTone))]
    public bool IsPreviewInformation => PreviewTone == AbandonmentPreviewTone.Information;

    public string StatusText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(StatusText))]
    public bool HasStatus => StatusText.Length > 0;

    public string PlayerLeftText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(PlayerLeftText))]
    public bool HasPlayerLeft => PlayerLeftText.Length > 0;

    public IReadOnlyList<PlayerLeftEventArgs> Departures => _departures;

    public event EventHandler? GameExitRequested;

    public event EventHandler<PlayerLeftEventArgs>? PlayerLeft;

    public async Task OpenConfirmation()
    {
        if (IsConfirming || IsAbandoning || _matchPlay.IsMatchOver)
        {
            return;
        }

        StatusText = string.Empty;
        ConsequenceText = AbandonmentText.DescribePendingConsequence(_joinedMatch);
        ShowPreviewNotice(Strings.MatchAbandonEloCalculating, AbandonmentPreviewTone.Waiting);
        IsConfirming = true;
        await LoadPreview();
    }

    public async Task OpenExitConfirmation()
    {
        IsClosingGame = true;
        await OpenConfirmation();
    }

    public void CancelConfirmation()
    {
        IsConfirming = false;
        IsClosingGame = false;
    }

    public async Task ConfirmAbandonment()
    {
        _isGameExitConfirmed = IsClosingGame;
        CancelConfirmation();
        await AbandonMatch();
        FinishClosingGame();
    }

    public async Task AbandonMatch()
    {
        if (IsAbandoning)
        {
            return;
        }

        IsAbandoning = true;
        StatusText = string.Empty;
        try
        {
            await LeaveJoinedMatch();
        }
        finally
        {
            IsAbandoning = false;
        }
    }

    public void Dispose()
    {
        _departureNoticeTimer.Dispose();
        _matches.ParticipationEnded -= HandleParticipationEnded;
        _matchPlay.Rejoined -= HandleRejoined;
        _matchPlay.MatchEnded -= HandleMatchEnded;
        _matchPlay.OwnParticipationEnded -= HandleOwnParticipationEnded;
    }

    private void HandleRejoined(object? sender, MatchRejoinedEventArgs e)
    {
        if (e.RejoinedMatch.Ending is not null)
        {
            return;
        }

        foreach (RejoinedPlayer player in e.RejoinedMatch.Players)
        {
            RecordMissedDeparture(player);
        }
    }

    private void RecordMissedDeparture(RejoinedPlayer player)
    {
        if (player.EndReason is null || player.TurnOrder == _joinedMatch.GetOwnTurnOrder())
        {
            return;
        }

        string nickname = FindNickname(player.TurnOrder);
        bool isKnown = _departures.Exists(departure => departure.Nickname == nickname);
        if (!isKnown)
        {
            RecordDeparture(nickname, player.EndReason.Value);
        }
    }

    private void RecordDeparture(string nickname, EndedMatchReason endReason)
    {
        var departure = new PlayerLeftEventArgs(nickname, endReason);
        _departures.Add(departure);
        OnPlayerLeft(departure);
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        CloseEverything();
    }

    private void CloseEverything()
    {
        CancelConfirmation();
        StatusText = string.Empty;
    }

    private void HandleOwnParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        CloseEverything();
    }

    private void HandleParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action announceDeparture = () => AnnounceDeparture(e.DepartingTurnOrder, e.EndReason);
        UiThread.Run(_uiContext, announceDeparture);
    }

    private void AnnounceDeparture(byte departingTurnOrder, EndedMatchReason endReason)
    {
        if (departingTurnOrder == _joinedMatch.GetOwnTurnOrder())
        {
            return;
        }

        string nickname = FindNickname(departingTurnOrder);
        string departureFormat = FindDepartureFormat(endReason);
        string playerName = PlayerNameText.Show(nickname);
        PlayerLeftText = string.Format(CultureInfo.CurrentCulture, departureFormat, playerName);
        _departureNoticeTimer.Change(_departureNoticeDuration, Timeout.InfiniteTimeSpan);
        RecordDeparture(nickname, endReason);
        if (IsConfirming)
        {
            _ = LoadPreview();
        }
    }

    private void HandleDepartureNoticeTimer(object? state)
    {
        UiThread.Run(_uiContext, HideDepartureNotice);
    }

    private void HideDepartureNotice()
    {
        PlayerLeftText = string.Empty;
    }

    private static string FindDepartureFormat(EndedMatchReason endReason)
    {
        return endReason switch
        {
            EndedMatchReason.Goal => Strings.MatchPlayerReachedGoalFormat,
            EndedMatchReason.Disconnection => Strings.MatchPlayerLostConnectionFormat,
            EndedMatchReason.Timeout => Strings.MatchPlayerRanOutOfTimeFormat,
            EndedMatchReason.Resignation or EndedMatchReason.Abandonment => Strings.MatchPlayerLeftFormat,
            EndedMatchReason.Draw => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, "A draw ends the whole match, so no single player leaves by it."),
            _ => throw new ArgumentOutOfRangeException(nameof(endReason), endReason, "Unsupported end reason."),
        };
    }

    private string FindNickname(byte turnOrder)
    {
        FoundMatchParticipant? participant = _joinedMatch.FoundMatch.Participants.FirstOrDefault(
            candidate => candidate.TurnOrder == turnOrder);
        string nickname = participant?.Nickname ?? string.Empty;
        return nickname;
    }

    private void OnPlayerLeft(PlayerLeftEventArgs e)
    {
        PlayerLeft?.Invoke(this, e);
    }

    private void ShowPreviewNotice(string text, AbandonmentPreviewTone tone)
    {
        PreviewText = text;
        PreviewTone = tone;
    }

    private async Task LoadPreview()
    {
        _previewRequestNumber++;
        int requestNumber = _previewRequestNumber;
        try
        {
            PreviewedAbandonment preview = await Task.Run(PreviewJoinedMatch);
            ShowPreview(preview, requestNumber);
        }
        catch (MatchNotJoinedException ex)
        {
            _logger.Warn("The server says the match is over for the player.", ex);
            CancelConfirmation();
            _matchPlay.RequestState();
        }
        catch (InvalidSessionException ex)
        {
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportPreviewFailure(ex, requestNumber);
        }
        catch (ConnectionLostException ex)
        {
            ReportPreviewFailure(ex, requestNumber);
        }
        catch (ServerErrorException ex)
        {
            ReportPreviewFailure(ex, requestNumber);
        }
    }

    private PreviewedAbandonment PreviewJoinedMatch()
    {
        return _matches.PreviewAbandonment(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId);
    }

    private void ShowPreview(PreviewedAbandonment preview, int requestNumber)
    {
        if (requestNumber != _previewRequestNumber)
        {
            return;
        }

        ConsequenceText = AbandonmentText.DescribeConsequence(_joinedMatch, preview);
        if (!preview.IsRanked)
        {
            ShowPreviewNotice(Strings.MatchEndPrivateNotice, AbandonmentPreviewTone.Information);
            return;
        }

        if (preview.InitialElo is null || preview.FinalElo is null)
        {
            ShowPreviewNotice(Strings.MatchAbandonEloUnknown, AbandonmentPreviewTone.Loss);
            return;
        }

        string eloChangeText = AbandonmentText.FormatEloChange(preview.InitialElo.Value, preview.FinalElo.Value);
        AbandonmentPreviewTone tone = preview.FinalElo.Value < preview.InitialElo.Value ? AbandonmentPreviewTone.Loss : AbandonmentPreviewTone.Information;
        ShowPreviewNotice(eloChangeText, tone);
    }

    private void ReportPreviewFailure(Exception cause, int requestNumber)
    {
        _logger.Warn("The cost of leaving the match could not be worked out.", cause);
        if (requestNumber != _previewRequestNumber)
        {
            return;
        }

        ShowPreviewNotice(Strings.MatchAbandonPreviewFailed, AbandonmentPreviewTone.Information);
    }

    private async Task LeaveJoinedMatch()
    {
        try
        {
            await Task.Run(AbandonJoinedMatch);
            AskForResult();
        }
        catch (MatchNotJoinedException ex)
        {
            _logger.Warn("The server says the match is over for the player.", ex);
            AskForResult();
        }
        catch (InvalidSessionException ex)
        {
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportAbandonFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportAbandonFailure(ex);
            AskForResult();
        }
        catch (ServerErrorException ex)
        {
            ReportAbandonFailure(ex);
            AskForResult();
        }
    }

    private void AbandonJoinedMatch()
    {
        _matches.AbandonMatch(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId);
    }

    private void ReportAbandonFailure(Exception cause)
    {
        _logger.Error("The player could not leave the match.", cause);
        if (_matchPlay.IsMatchOver)
        {
            return;
        }

        StatusText = Strings.MatchAbandonFailed;
    }

    private void AskForResult()
    {
        if (_isGameExitConfirmed)
        {
            return;
        }

        _matchPlay.RequestState();
    }

    private void EndSession(InvalidSessionException cause)
    {
        _logger.Warn("The player could not leave the match because the session is no longer valid.", cause);
        if (_isGameExitConfirmed)
        {
            return;
        }

        CancelConfirmation();
        _matchPlay.EndSession();
    }

    private void FinishClosingGame()
    {
        if (!_isGameExitConfirmed)
        {
            return;
        }

        GameExitRequested?.Invoke(this, EventArgs.Empty);
    }
}
