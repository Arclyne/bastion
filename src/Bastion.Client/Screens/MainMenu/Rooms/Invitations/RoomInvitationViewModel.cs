using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Networking.Sessions;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Rooms.Invitations;

public sealed class RoomInvitationViewModel : ViewModel, IDisposable
{
    public const int GoneNoticeSeconds = 3;
    private const int TickSeconds = 1;
    private const int AnswerPauseMilliseconds = 500;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(RoomInvitationViewModel));
    private static readonly TimeSpan _tickInterval = TimeSpan.FromSeconds(TickSeconds);
    private static readonly TimeSpan _goneNoticeTime = TimeSpan.FromSeconds(GoneNoticeSeconds);

    private readonly LoggedInSession _session;
    private readonly IRoomInvitationClient _invitations;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly List<ReceivedInvitation> _pendingInvitations = [];
    private readonly ITimer _tickTimer;
    private DateTimeOffset _goneNoticeEndsAt;
    private long _shownAt;

    public RoomInvitationViewModel(
        LoggedInSession session,
        IRoomInvitationClient invitations,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(invitations);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _invitations = invitations;
        _timeProvider = timeProvider;
        _tickTimer = timeProvider.CreateTimer(HandleTick, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        TitleText = string.Empty;
        DetailText = string.Empty;
        ErrorText = string.Empty;
        _invitations.InvitationStarted += HandleInvitationStarted;
        _invitations.InvitationEnded += HandleInvitationEnded;
    }

    public static TimeSpan PauseBeforeAnswer { get; } = TimeSpan.FromMilliseconds(AnswerPauseMilliseconds);

    public bool IsToastVisible
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string TitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DetailText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    public bool IsGone
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsAnswering
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsGone))]
    public bool AreActionsVisible => !IsGone;

    [DependsOn(nameof(IsGone))]
    [DependsOn(nameof(IsAnswering))]
    public bool CanAnswer => !IsGone && !IsAnswering;

    public event EventHandler<InvitationAcceptedEventArgs>? InvitationAccepted;

    public event EventHandler? AnswerLost;

    public event EventHandler? SessionEnded;

    public async Task Accept()
    {
        if (!CanAnswer || _pendingInvitations.Count == 0 || IsTooSoonToAnswer())
        {
            return;
        }

        string hostNickname = _pendingInvitations[0].HostNickname;
        IsAnswering = true;
        ErrorText = string.Empty;
        try
        {
            PrivateRoom room = await Task.Run(() => _invitations.AcceptInvitation(_session.Token, hostNickname));
            Dismiss();
            var acceptance = new InvitationAcceptedEventArgs(room);
            InvitationAccepted?.Invoke(this, acceptance);
        }
        catch (InvitationRejectedException ex)
        {
            _logger.Info($"The challenge could not be accepted. Rejection={ex.Rejection}");
            _pendingInvitations.RemoveAll(pending => pending.HostNickname == hostNickname);
            ShowGone();
        }
        catch (RoomRejectedException ex)
        {
            _logger.Info($"The server did not seat the player in the challenge room. Rejection={ex.Rejection}");
            ErrorText = RoomRejectionText.Describe(ex.Rejection);
        }
        catch (InvalidSessionException ex)
        {
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportLostAnswer(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportLostAnswer(ex);
        }
        finally
        {
            IsAnswering = false;
        }
    }

    public async Task Decline()
    {
        if (!CanAnswer || _pendingInvitations.Count == 0 || IsTooSoonToAnswer())
        {
            return;
        }

        string hostNickname = _pendingInvitations[0].HostNickname;
        IsAnswering = true;
        ErrorText = string.Empty;
        try
        {
            await Task.Run(() => _invitations.DeclineInvitation(_session.Token, hostNickname));
            ForgetAndShowNext(hostNickname);
        }
        catch (InvitationRejectedException ex)
        {
            _logger.Info($"The declined challenge had already ended. Rejection={ex.Rejection}");
            ForgetAndShowNext(hostNickname);
        }
        catch (InvalidSessionException ex)
        {
            EndSession(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(ex);
        }
        finally
        {
            IsAnswering = false;
        }
    }

    public void Dismiss()
    {
        _pendingInvitations.Clear();
        Hide();
    }

    public void Dispose()
    {
        _tickTimer.Dispose();
        _invitations.InvitationStarted -= HandleInvitationStarted;
        _invitations.InvitationEnded -= HandleInvitationEnded;
    }

    private bool IsTooSoonToAnswer()
    {
        return _timeProvider.GetElapsedTime(_shownAt) < PauseBeforeAnswer;
    }

    private void EndSession(InvalidSessionException cause)
    {
        _logger.Warn("The server turned down the answer to a challenge with an invalid session.", cause);
        SessionEnded?.Invoke(this, EventArgs.Empty);
    }

    private void ReportFailure(Exception cause)
    {
        _logger.Error("The challenge could not be answered.", cause);
        ErrorText = Strings.RoomInvitationFailed;
    }

    private void ReportLostAnswer(Exception cause)
    {
        ReportFailure(cause);
        AnswerLost?.Invoke(this, EventArgs.Empty);
    }

    private bool IsShowing(string hostNickname)
    {
        return IsToastVisible && !IsGone && _pendingInvitations.Count > 0
            && _pendingInvitations[0].HostNickname == hostNickname;
    }

    private void ForgetAndShowNext(string hostNickname)
    {
        _pendingInvitations.RemoveAll(pending => pending.HostNickname == hostNickname);
        ShowFirstPending();
    }

    private void ShowFirstPending()
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        _pendingInvitations.RemoveAll(pending => pending.ExpiresAt <= now);
        if (_pendingInvitations.Count == 0)
        {
            Hide();
            return;
        }

        ReceivedInvitation invitation = _pendingInvitations[0];
        TitleText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RoomInvitationTitleFormat,
            invitation.HostNickname);
        ShowCountdown(invitation, now);
        ErrorText = string.Empty;
        IsGone = false;
        IsToastVisible = true;
        _shownAt = _timeProvider.GetTimestamp();
        StartTicking();
    }

    private void ShowCountdown(ReceivedInvitation invitation, DateTimeOffset now)
    {
        string modeName = PrivateRoomModes.GetName(invitation.Options.GameMode);
        int remainingSeconds = RoomInvitationRejectionText.CountWholeSeconds(invitation.ExpiresAt - now);
        DetailText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RoomInvitationDetailFormat,
            modeName,
            invitation.Options.ClockMinutes,
            remainingSeconds);
    }

    private void ShowGone()
    {
        TitleText = Strings.RoomChallengeNoLongerValid;
        DetailText = string.Empty;
        ErrorText = string.Empty;
        IsGone = true;
        IsToastVisible = true;
        _goneNoticeEndsAt = _timeProvider.GetUtcNow() + _goneNoticeTime;
        StartTicking();
    }

    private void Hide()
    {
        StopTicking();
        IsToastVisible = false;
        IsGone = false;
        ErrorText = string.Empty;
    }

    private void StartTicking()
    {
        _tickTimer.Change(_tickInterval, _tickInterval);
    }

    private void StopTicking()
    {
        _tickTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void HandleTick(object? state)
    {
        UiThread.Run(_uiContext, Tick);
    }

    private void Tick()
    {
        if (!IsToastVisible)
        {
            StopTicking();
            return;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (IsGone)
        {
            if (now >= _goneNoticeEndsAt)
            {
                ShowFirstPending();
            }

            return;
        }

        if (_pendingInvitations.Count == 0)
        {
            Hide();
            return;
        }

        ReceivedInvitation invitation = _pendingInvitations[0];
        if (invitation.ExpiresAt <= now)
        {
            _pendingInvitations.RemoveAt(0);
            ShowGone();
            return;
        }

        ShowCountdown(invitation, now);
    }

    private void HandleInvitationStarted(object? sender, RoomInvitationStartedEventArgs e)
    {
        Action addInvitation = () => AddInvitation(e);
        UiThread.Run(_uiContext, addInvitation);
    }

    private void AddInvitation(RoomInvitationStartedEventArgs invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        bool isReplacingShown = IsShowing(invitation.HostNickname);
        _pendingInvitations.RemoveAll(pending => pending.HostNickname == invitation.HostNickname);
        DateTimeOffset expiresAt = _timeProvider.GetUtcNow() + invitation.RemainingTime;
        var receivedInvitation = new ReceivedInvitation(invitation.HostNickname, invitation.Options, expiresAt);
        _pendingInvitations.Add(receivedInvitation);
        if (!IsToastVisible || IsGone || isReplacingShown)
        {
            ShowFirstPending();
        }
    }

    private void HandleInvitationEnded(object? sender, RoomInvitationEndedEventArgs e)
    {
        Action endInvitation = () => EndInvitation(e);
        UiThread.Run(_uiContext, endInvitation);
    }

    private void EndInvitation(RoomInvitationEndedEventArgs endedInvitation)
    {
        ArgumentNullException.ThrowIfNull(endedInvitation);

        if (endedInvitation.InviteeNickname != _session.Nickname)
        {
            return;
        }

        bool isShown = IsShowing(endedInvitation.HostNickname);
        _pendingInvitations.RemoveAll(pending => pending.HostNickname == endedInvitation.HostNickname);
        if (isShown && !IsAnswering)
        {
            ShowGone();
        }
    }
}
