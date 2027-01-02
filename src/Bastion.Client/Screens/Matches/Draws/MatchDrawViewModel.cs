using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Draws;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Client.Networking.Sessions;
using Bastion.Domain.Matches;
using Bastion.Domain.Matches.Draws;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.Matches.Draws;

public sealed class MatchDrawViewModel : ViewModel, IDisposable
{
    private const int ToastSeconds = 3;
    private const int NoMovesLeft = 0;
    private const int OneMoveLeft = 1;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchDrawViewModel));

    private readonly JoinedMatch _joinedMatch;
    private readonly MatchPlayViewModel _matchPlay;
    private readonly IMatchClient _matches;
    private readonly AnswerPause _answerPause;
    private readonly SynchronizationContext? _uiContext;
    private readonly byte _ownTurnOrder;
    private readonly string _ownNickname;
    private readonly ITimer _toastTimer;
    private DrawRequest _unansweredRequest;

    public MatchDrawViewModel(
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
        _answerPause = new AnswerPause(timeProvider);
        _toastTimer = timeProvider.CreateTimer(HandleToastTimer, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        _ownTurnOrder = joinedMatch.GetOwnTurnOrder();
        _ownNickname = joinedMatch.Session.Nickname;
        IsAvailable = joinedMatch.FoundMatch.Participants.Count == Match.TwoPlayerCount;
        RivalOfferTitleText = string.Empty;
        ToastText = string.Empty;
        _matches.DrawOffered += HandleDrawOffered;
        _matches.DrawRejected += HandleDrawRejected;
        _matches.DrawOfferExpired += HandleDrawOfferExpired;
        _matches.PawnMoved += HandlePawnMoved;
        _matches.WallPlaced += HandleWallPlaced;
        _matchPlay.Rejoined += HandleRejoined;
        _matchPlay.MatchEnded += HandleMatchEnded;
        _matchPlay.OwnParticipationEnded += HandleOwnParticipationEnded;
    }

    public bool IsAvailable
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsOwnOfferPending
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public int MovesLeft
    {
        get => Get<int>();
        private set => Set(value);
    }

    public bool IsSending
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsMatchOver
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsAvailable))]
    [DependsOn(nameof(IsMatchOver))]
    public bool IsOfferButtonShown => IsAvailable && !IsMatchOver;

    [DependsOn(nameof(IsAvailable))]
    [DependsOn(nameof(IsOwnOfferPending))]
    [DependsOn(nameof(MovesLeft))]
    [DependsOn(nameof(IsSending))]
    [DependsOn(nameof(IsMatchOver))]
    public bool CanOfferDraw => IsAvailable && !IsOwnOfferPending && MovesLeft == NoMovesLeft && !IsSending && !IsMatchOver;

    [DependsOn(nameof(IsOwnOfferPending))]
    [DependsOn(nameof(MovesLeft))]
    public string OfferButtonText => DescribeOfferButton();

    public bool HasRivalOffer
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string RivalOfferTitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsSending))]
    public bool CanAnswer => !IsSending;

    public string ToastText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ToastText))]
    public bool HasToast => ToastText.Length > 0;

    public event EventHandler? OwnOfferChanged;

    public async Task OfferDraw()
    {
        if (!CanOfferDraw)
        {
            return;
        }

        IsSending = true;
        MarkOwnOffer();
        try
        {
            await Task.Run(OfferDrawInJoinedMatch);
        }
        catch (DrawOfferRejectedException ex)
        {
            ApplyOfferRefusal(ex);
        }
        catch (MatchNotJoinedException ex)
        {
            WithdrawOwnOffer();
            AskForResult(ex);
        }
        catch (InvalidSessionException ex)
        {
            WithdrawOwnOffer();
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            WithdrawOwnOffer();
            ReportFailure(ex, Strings.DrawOfferFailed);
        }
        catch (ConnectionLostException ex)
        {
            WithdrawOwnOffer();
            FindOutWhatHappened(ex, DrawRequest.Offer);
        }
        catch (ServerErrorException ex)
        {
            WithdrawOwnOffer();
            FindOutWhatHappened(ex, DrawRequest.Offer);
        }
        finally
        {
            IsSending = false;
        }
    }

    public Task AcceptDraw()
    {
        return AnswerDraw(isAccepted: true);
    }

    public Task RejectDraw()
    {
        return AnswerDraw(isAccepted: false);
    }

    public void Dispose()
    {
        _toastTimer.Dispose();
        _matches.DrawOffered -= HandleDrawOffered;
        _matches.DrawRejected -= HandleDrawRejected;
        _matches.DrawOfferExpired -= HandleDrawOfferExpired;
        _matches.PawnMoved -= HandlePawnMoved;
        _matches.WallPlaced -= HandleWallPlaced;
        _matchPlay.Rejoined -= HandleRejoined;
        _matchPlay.MatchEnded -= HandleMatchEnded;
        _matchPlay.OwnParticipationEnded -= HandleOwnParticipationEnded;
    }

    private string DescribeOfferButton()
    {
        if (IsOwnOfferPending)
        {
            return Strings.DrawOfferedButton;
        }

        string buttonText = MovesLeft switch
        {
            <= NoMovesLeft => Strings.DrawOfferButton,
            OneMoveLeft => Strings.DrawOfferInOneMove,
            > OneMoveLeft => string.Format(CultureInfo.CurrentCulture, Strings.DrawOfferInMovesFormat, MovesLeft),
        };
        return buttonText;
    }

    private void MarkOwnOffer()
    {
        MovesLeft = MatchDrawPolicy.OwnMovesBetweenOffers;
        SetOwnOfferPending(isPending: true);
    }

    private void WithdrawOwnOffer()
    {
        MovesLeft = NoMovesLeft;
        SetOwnOfferPending(isPending: false);
    }

    private void OfferDrawInJoinedMatch()
    {
        _matches.OfferDraw(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId);
    }

    private void SetOwnOfferPending(bool isPending)
    {
        IsOwnOfferPending = isPending;
        OwnOfferChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyOfferRefusal(DrawOfferRejectedException refusal)
    {
        _logger.Info($"The server turned down the draw offer. Refusal={refusal.Refusal}; MovesLeft={refusal.MovesLeft}");
        switch (refusal.Refusal)
        {
            case DrawOfferRefusal.TooSoon:
                WithdrawOwnOffer();
                MovesLeft = refusal.MovesLeft;
                break;
            case DrawOfferRefusal.AlreadyOffered:
                break;
            case DrawOfferRefusal.NotTwoPlayers:
                WithdrawOwnOffer();
                IsAvailable = false;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(refusal), refusal.Refusal, "Unsupported draw offer refusal.");
        }
    }

    private void AskForResult(MatchNotJoinedException cause)
    {
        _logger.Warn("The server says the match is over for the player; its state is asked for.", cause);
        _matchPlay.RequestState();
    }

    private void EndSession(InvalidSessionException cause)
    {
        _logger.Warn("The draw request could not be sent because the session is no longer valid.", cause);
        _matchPlay.EndSession();
    }

    private void FindOutWhatHappened(Exception cause, DrawRequest unansweredRequest)
    {
        _logger.Warn(
            $"The draw request got no answer; the state of the match is asked for. Request={unansweredRequest}",
            cause);
        _unansweredRequest = unansweredRequest;
        _matchPlay.RequestState();
    }

    private void AskForEndAfterAccepting(bool isAccepted)
    {
        if (isAccepted)
        {
            _matchPlay.RequestState();
        }
    }

    private void ReportFailure(Exception cause, string text)
    {
        _logger.Error("The draw request could not be sent.", cause);
        ShowToast(text);
    }

    private void ShowToast(string text)
    {
        ToastText = text;
        var duration = TimeSpan.FromSeconds(ToastSeconds);
        _toastTimer.Change(duration, Timeout.InfiniteTimeSpan);
    }

    private void HandleToastTimer(object? state)
    {
        UiThread.Run(_uiContext, HideToast);
    }

    private void HideToast()
    {
        _toastTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        ToastText = string.Empty;
    }

    private async Task AnswerDraw(bool isAccepted)
    {
        if (!HasRivalOffer || IsSending || !_answerPause.IsOver())
        {
            return;
        }

        IsSending = true;
        try
        {
            await Task.Run(() => RespondInJoinedMatch(isAccepted));
            HasRivalOffer = false;
            AskForEndAfterAccepting(isAccepted);
        }
        catch (DrawNotPendingException ex)
        {
            _logger.Info("The draw offer was no longer pending when it was answered.", ex);
            HasRivalOffer = false;
        }
        catch (MatchNotJoinedException ex)
        {
            HasRivalOffer = false;
            AskForResult(ex);
        }
        catch (InvalidSessionException ex)
        {
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex, Strings.DrawAnswerFailed);
        }
        catch (ConnectionLostException ex)
        {
            FindOutWhatHappened(ex, DrawRequest.Answer);
        }
        catch (ServerErrorException ex)
        {
            FindOutWhatHappened(ex, DrawRequest.Answer);
        }
        finally
        {
            IsSending = false;
        }
    }

    private void RespondInJoinedMatch(bool isAccepted)
    {
        _matches.RespondToDraw(_joinedMatch.Session.Token, _joinedMatch.FoundMatch.MatchId, isAccepted);
    }

    private void HandleDrawOffered(object? sender, DrawEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId) || e.OffererTurnOrder == _ownTurnOrder)
        {
            return;
        }

        Action showRivalOffer = () => ShowRivalOffer(e.OffererTurnOrder);
        UiThread.Run(_uiContext, showRivalOffer);
    }

    private void ShowRivalOffer(byte offererTurnOrder)
    {
        string offererName = PlayerNameText.Show(FindNickname(offererTurnOrder));
        RivalOfferTitleText = string.Format(CultureInfo.CurrentCulture, Strings.DrawOfferTitleFormat, offererName);
        _answerPause.Start();
        HasRivalOffer = true;
    }

    private string FindNickname(byte turnOrder)
    {
        FoundMatchParticipant? participant = _joinedMatch.FoundMatch.Participants.FirstOrDefault(
            candidate => candidate.TurnOrder == turnOrder);
        string nickname = participant?.Nickname ?? string.Empty;
        return nickname;
    }

    private void HandleDrawRejected(object? sender, DrawEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        UiThread.Run(_uiContext, CloseRejectedOffer);
    }

    private void CloseRejectedOffer()
    {
        SetOwnOfferPending(isPending: false);
        string rivalName = PlayerNameText.Show(FindRivalNickname());
        ShowToast(string.Format(CultureInfo.CurrentCulture, Strings.DrawRejectedFormat, rivalName));
    }

    private string FindRivalNickname()
    {
        FoundMatchParticipant? rival = _joinedMatch.FoundMatch.Participants.FirstOrDefault(
            participant => participant.TurnOrder != _ownTurnOrder);
        string nickname = rival?.Nickname ?? string.Empty;
        return nickname;
    }

    private void HandleDrawOfferExpired(object? sender, DrawEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        UiThread.Run(_uiContext, CloseExpiredOffer);
    }

    private void CloseExpiredOffer()
    {
        HasRivalOffer = false;
        if (!IsOwnOfferPending)
        {
            return;
        }

        SetOwnOfferPending(isPending: false);
        string rivalName = PlayerNameText.Show(FindRivalNickname());
        ShowToast(string.Format(CultureInfo.CurrentCulture, Strings.DrawExpiredFormat, rivalName));
    }

    private void HandlePawnMoved(object? sender, PawnMovedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action countMove = () => CountMove(e.MoverNickname);
        UiThread.Run(_uiContext, countMove);
    }

    private void CountMove(string moverNickname)
    {
        if (string.Equals(moverNickname, _ownNickname, StringComparison.Ordinal) && MovesLeft > NoMovesLeft)
        {
            MovesLeft--;
        }
    }

    private void HandleWallPlaced(object? sender, WallPlacedEventArgs e)
    {
        if (!_joinedMatch.IsJoinedMatch(e.MatchId))
        {
            return;
        }

        Action countMove = () => CountMove(e.PlacerNickname);
        UiThread.Run(_uiContext, countMove);
    }

    private void HandleRejoined(object? sender, MatchRejoinedEventArgs e)
    {
        RejoinedMatch rejoinedMatch = e.RejoinedMatch;
        MovesLeft = rejoinedMatch.DrawMovesLeft;
        byte offererTurnOrder = rejoinedMatch.PendingDrawOffererTurnOrder;
        SetOwnOfferPending(offererTurnOrder == _ownTurnOrder);
        HasRivalOffer = false;
        if (offererTurnOrder != 0 && offererTurnOrder != _ownTurnOrder)
        {
            ShowRivalOffer(offererTurnOrder);
        }

        SettleUnansweredRequest();
    }

    private void SettleUnansweredRequest()
    {
        DrawRequest unansweredRequest = _unansweredRequest;
        _unansweredRequest = DrawRequest.None;
        if (unansweredRequest == DrawRequest.Offer && CanOfferAfterRejoining())
        {
            ShowToast(Strings.DrawOfferFailed);
        }

        if (unansweredRequest == DrawRequest.Answer && HasRivalOffer)
        {
            ShowToast(Strings.DrawAnswerFailed);
        }
    }

    private bool CanOfferAfterRejoining()
    {
        return !IsOwnOfferPending && MovesLeft == NoMovesLeft;
    }

    private void HandleMatchEnded(object? sender, MatchEndedEventArgs e)
    {
        CloseEverything();
    }

    private void CloseEverything()
    {
        IsMatchOver = true;
        HasRivalOffer = false;
        SetOwnOfferPending(isPending: false);
        HideToast();
    }

    private void HandleOwnParticipationEnded(object? sender, ParticipationEndedEventArgs e)
    {
        CloseEverything();
    }
}
