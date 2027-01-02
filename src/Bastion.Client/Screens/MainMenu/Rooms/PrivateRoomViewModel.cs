using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Friends;
using Bastion.Client.Networking.Notifications.Rooms;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Profile;
using Bastion.Client.Screens.MainMenu.Rooms.Invitations;
using Bastion.Client.Screens.MainMenu.Rooms.Settings;
using Bastion.Domain.Common;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed class PrivateRoomViewModel : ViewModel, IDisposable
{
    public const int CopiedSeconds = 2;
    public const int MaximumSeatCount = 4;

    private const int ReadyPauseMilliseconds = 500;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(PrivateRoomViewModel));

    private readonly LoggedInSession _session;
    private readonly IRoomClient _rooms;
    private readonly IRoomInvitationClient _invitations;
    private readonly IClipboard _clipboard;
    private readonly ProfilePhotoCache _photos;
    private readonly TimeProvider _timeProvider;
    private readonly SynchronizationContext? _uiContext;
    private readonly ITimer _copiedTimer;
    private PrivateRoom? _room;
    private string _pendingKickNickname = string.Empty;
    private PlayerTag? _challengedFriend;
    private long _readyChangedAt;

    public PrivateRoomViewModel(
        LoggedInSession session,
        IRoomClient rooms,
        IRoomInvitationClient invitations,
        IClipboard clipboard,
        ProfilePhotoCache photos,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(invitations);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _session = session;
        _rooms = rooms;
        _invitations = invitations;
        _clipboard = clipboard;
        _photos = photos;
        _timeProvider = timeProvider;
        _copiedTimer = timeProvider.CreateTimer(HandleCopiedTimer, state: null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _uiContext = SynchronizationContext.Current;
        Sheet = new RoomSettingsSheetViewModel();
        JoinDialog = new JoinRoomDialogViewModel(timeProvider);
        Invitation = new RoomInvitationViewModel(session, invitations, timeProvider);
        IEnumerable<RoomSeatViewModel> seats = Enumerable.Range(0, MaximumSeatCount)
            .Select(seatIndex => new RoomSeatViewModel(seatIndex));
        Seats = [.. seats];
        Code = string.Empty;
        HostNickname = string.Empty;
        ModeText = string.Empty;
        WallsText = string.Empty;
        ClockText = string.Empty;
        PlayersText = string.Empty;
        FooterText = string.Empty;
        ErrorText = string.Empty;
        NoticeText = string.Empty;
        SettingsNoticeText = string.Empty;
        KickTitleText = string.Empty;
        _rooms.RoomUpdated += HandleRoomUpdated;
        _rooms.RoomClosed += HandleRoomClosed;
        _rooms.MatchTakenOver += HandleMatchTakenOver;
        _rooms.Disconnected += HandleDisconnected;
        _invitations.InvitationEnded += HandleInvitationEnded;
        Invitation.InvitationAccepted += HandleInvitationAccepted;
    }

    public static TimeSpan PauseBeforeReadyChange { get; } = TimeSpan.FromMilliseconds(ReadyPauseMilliseconds);

    public RoomSettingsSheetViewModel Sheet { get; }

    public JoinRoomDialogViewModel JoinDialog { get; }

    public RoomInvitationViewModel Invitation { get; }

    public IReadOnlyList<RoomSeatViewModel> Seats { get; }

    public bool IsInRoom
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsHost
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string Code
    {
        get => Get<string>();
        private set => Set(value);
    }

    private string HostNickname
    {
        get => Get<string>();
        set => Set(value);
    }

    public string ModeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string WallsText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ClockText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsModeChanged
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsWallsChanged
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsClockChanged
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public int SeatCount
    {
        get => Get<int>();
        private set => Set(value);
    }

    [DependsOn(nameof(SeatCount))]
    public bool IsFourSeatLayout => SeatCount > PrivateRoomModes.GetSeatCount(PrivateRoomGameMode.Classic);

    [DependsOn(nameof(SeatCount))]
    public bool IsTwoSeatLayout => !IsFourSeatLayout;

    public string PlayersText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsOwnReady
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsRoomFilledAndReady
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsStarting
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsSending
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string FooterText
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

    [DependsOn(nameof(IsHost))]
    public bool IsStartShown => IsHost;

    [DependsOn(nameof(IsHost))]
    [DependsOn(nameof(IsRoomFilledAndReady))]
    [DependsOn(nameof(IsStarting))]
    public bool CanStart => IsHost && IsRoomFilledAndReady && !IsStarting;

    [DependsOn(nameof(IsStarting))]
    public string StartButtonKey => IsStarting ? nameof(Strings.RoomStarting) : nameof(Strings.RoomStartMatch);

    [DependsOn(nameof(IsHost))]
    [DependsOn(nameof(IsOwnReady))]
    public bool IsReadyShown => !IsHost && !IsOwnReady;

    [DependsOn(nameof(IsHost))]
    [DependsOn(nameof(IsOwnReady))]
    public bool IsNotReadyShown => !IsHost && IsOwnReady;

    [DependsOn(nameof(IsSending))]
    public bool CanSend => !IsSending;

    [DependsOn(nameof(IsFooterPositive))]
    public bool IsFooterNeutral => !IsFooterPositive;

    public bool IsFooterPositive
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsHost))]
    public string LeaveButtonKey => IsHost ? nameof(Strings.RoomCloseRoom) : nameof(Strings.RoomLeaveRoom);

    public bool IsCodeCopied
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsCodeCopied))]
    public string CopyButtonKey => IsCodeCopied ? nameof(Strings.RoomCodeCopied) : nameof(Strings.RoomCopyCode);

    public string NoticeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(NoticeText))]
    public bool HasNotice => NoticeText.Length > 0;

    public string SettingsNoticeText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(SettingsNoticeText))]
    [DependsOn(nameof(IsInRoom))]
    public bool HasSettingsNotice => IsInRoom && SettingsNoticeText.Length > 0;

    public bool IsKickDialogOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string KickTitleText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsKicking
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsKicking))]
    public bool CanCancelKick => !IsKicking;

    public bool HasOpenDialog => IsKickDialogOpen || Sheet.IsOpen || JoinDialog.IsOpen;

    [DependsOn(nameof(IsInRoom))]
    public bool IsMenuShown => !IsInRoom;

    public void OpenCreateSheet()
    {
        if (IsInRoom)
        {
            return;
        }

        NoticeText = string.Empty;
        Sheet.OpenToCreate();
    }

    public void OpenChangeSheet()
    {
        if (_room is null || !IsHost)
        {
            return;
        }

        Sheet.OpenToEdit(_room.Options, _room.Members.Count + _room.Invitees.Count);
    }

    public async Task ConfirmSheet()
    {
        if (!Sheet.IsOpen || !Sheet.CanConfirm)
        {
            return;
        }

        PrivateRoomOptions options = Sheet.GetOptions();
        Func<PrivateRoom> roomChange = CreateSheetChange(options);
        Sheet.IsSending = true;
        Lookup<PrivateRoom> changedRoom = await ChangeRoom(roomChange, Sheet.ShowError);
        Sheet.IsSending = false;
        if (!changedRoom.IsFound)
        {
            return;
        }

        Sheet.Close();
        ShowRoom(changedRoom.GetValue());
    }

    public async Task ChallengeFriend(PlayerTag friend)
    {
        ArgumentNullException.ThrowIfNull(friend);

        NoticeText = string.Empty;
        if (_room is null)
        {
            _challengedFriend = friend;
            JoinDialog.Close();
            Sheet.OpenToChallenge(friend.Nickname);
            return;
        }

        if (!IsHost)
        {
            NoticeText = Strings.RoomChallengeOnlyHost;
            return;
        }

        if (_room.Members.Count + _room.Invitees.Count >= _room.SeatCount)
        {
            NoticeText = Strings.RoomChallengeRoomFull;
            return;
        }

        if (IsSending)
        {
            return;
        }

        PrivateRoomOptions options = _room.Options;
        IsSending = true;
        Lookup<PrivateRoom> changedRoom = await ChangeRoom(
            () => _invitations.InviteFriend(_session.Token, friend.FriendCode, options),
            ShowError);
        IsSending = false;
        if (changedRoom.IsFound)
        {
            ShowRoom(changedRoom.GetValue());
        }
    }

    public void OpenJoinDialog()
    {
        if (IsInRoom)
        {
            return;
        }

        NoticeText = string.Empty;
        JoinDialog.Open();
    }

    public async Task JoinWithCode()
    {
        if (!JoinDialog.IsOpen || !JoinDialog.CanEnter || !JoinDialog.AcceptCode())
        {
            return;
        }

        string code = JoinDialog.CodeText;
        JoinDialog.IsSending = true;
        try
        {
            PrivateRoom room = await Task.Run(() => _rooms.JoinRoom(_session.Token, code));
            JoinDialog.Close();
            ShowRoom(room);
        }
        catch (RoomRejectedException ex)
        {
            _logger.Info($"The server turned down the room code. Rejection={ex.Rejection}");
            JoinDialog.ShowRejection(ex.Rejection, ex.RetryDelay);
        }
        catch (InvalidSessionException ex)
        {
            ReportFailure(ex, JoinDialog.ShowError);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex, JoinDialog.ShowError);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(ex, JoinDialog.ShowError);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(ex, JoinDialog.ShowError);
        }
        finally
        {
            JoinDialog.IsSending = false;
        }
    }

    public async Task ToggleReady()
    {
        if (!IsInRoom || IsHost || IsSending || IsTooSoonToChangeReady())
        {
            return;
        }

        bool isReady = !IsOwnReady;
        IsSending = true;
        Lookup<PrivateRoom> changedRoom = await ChangeRoom(() => _rooms.SetReady(_session.Token, isReady), ShowError);
        IsSending = false;
        if (changedRoom.IsFound)
        {
            ShowRoom(changedRoom.GetValue());
        }
    }

    public async Task StartMatch()
    {
        if (!CanStart)
        {
            return;
        }

        ErrorText = string.Empty;
        IsStarting = true;
        try
        {
            await Task.Run(() => _rooms.StartMatch(_session.Token));
        }
        catch (RoomRejectedException ex)
        {
            _logger.Info($"The server did not start the room match. Rejection={ex.Rejection}");
            ErrorText = RoomRejectionText.Describe(ex.Rejection);
        }
        catch (InvalidSessionException ex)
        {
            ReportFailure(ex, ShowError);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex, ShowError);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(ex, ShowError);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(ex, ShowError);
        }
        finally
        {
            IsStarting = false;
        }
    }

    public void AskToKick(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (!IsHost || nickname.Length == 0)
        {
            return;
        }

        string playerName = PlayerNameText.Show(nickname);
        _pendingKickNickname = nickname;
        KickTitleText = string.Format(CultureInfo.CurrentCulture, Strings.RoomKickTitleFormat, playerName);
        IsKickDialogOpen = true;
    }

    public void CancelKick()
    {
        if (!CanCancelKick)
        {
            return;
        }

        CloseKickDialog();
    }

    public async Task ConfirmKick()
    {
        if (!IsKickDialogOpen || IsSending)
        {
            return;
        }

        string nickname = _pendingKickNickname;
        IsSending = true;
        IsKicking = true;
        Lookup<PrivateRoom> changedRoom = await ChangeRoom(
            () => _rooms.KickPlayer(_session.Token, nickname),
            ShowError);
        IsSending = false;
        IsKicking = false;
        CloseKickDialog();
        if (changedRoom.IsFound)
        {
            ShowRoom(changedRoom.GetValue());
        }
    }

    public async Task Leave()
    {
        if (!IsInRoom)
        {
            return;
        }

        ClearRoom();
        try
        {
            await Task.Run(() => _rooms.LeaveRoom(_session.Token));
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Warn("The server did not hear that the player left the room.", ex);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Warn("The server did not hear that the player left the room.", ex);
        }
        catch (ServerErrorException ex)
        {
            _logger.Warn("The server did not hear that the player left the room.", ex);
        }
    }

    public void CopyCode()
    {
        if (!_clipboard.CanCopyText)
        {
            _logger.Warn("The room code could not be copied because there is no clipboard.");
            return;
        }

        _clipboard.CopyText(Code);
        IsCodeCopied = true;
        var duration = TimeSpan.FromSeconds(CopiedSeconds);
        _copiedTimer.Change(duration, Timeout.InfiniteTimeSpan);
    }

    public void DismissNotice()
    {
        NoticeText = string.Empty;
    }

    public void DismissSettingsNotice()
    {
        SettingsNoticeText = string.Empty;
    }

    public Task AcceptOpenDialog()
    {
        if (IsKickDialogOpen)
        {
            return ConfirmKick();
        }

        if (Sheet.IsOpen)
        {
            return ConfirmSheet();
        }

        return JoinWithCode();
    }

    public bool CloseOpenDialog()
    {
        if (IsKickDialogOpen)
        {
            CancelKick();
            return true;
        }

        if (Sheet.IsOpen)
        {
            Sheet.Cancel();
            return true;
        }

        if (JoinDialog.IsOpen)
        {
            JoinDialog.Cancel();
            return true;
        }

        return false;
    }

    public async Task RestoreOwnRoom()
    {
        try
        {
            OwnRoom ownRoom = await Task.Run(() => _rooms.FindOwnRoom(_session.Token));
            if (ownRoom.IsInRoom)
            {
                ShowRoom(ownRoom.GetRoom());
            }
        }
        catch (InvalidSessionException ex)
        {
            _logger.Warn("The own room could not be looked up because the session is not valid.", ex);
        }
        catch (ServerUnreachableException ex)
        {
            _logger.Warn("The own room could not be looked up.", ex);
        }
        catch (ConnectionLostException ex)
        {
            _logger.Warn("The own room could not be looked up.", ex);
        }
        catch (ServerErrorException ex)
        {
            _logger.Warn("The own room could not be looked up.", ex);
        }
    }

    public void Dispose()
    {
        _copiedTimer.Dispose();
        JoinDialog.Dispose();
        Invitation.InvitationAccepted -= HandleInvitationAccepted;
        Invitation.Dispose();
        _invitations.InvitationEnded -= HandleInvitationEnded;
        _rooms.RoomUpdated -= HandleRoomUpdated;
        _rooms.RoomClosed -= HandleRoomClosed;
        _rooms.MatchTakenOver -= HandleMatchTakenOver;
        _rooms.Disconnected -= HandleDisconnected;
    }

    private static async Task<Lookup<PrivateRoom>> ChangeRoom(Func<PrivateRoom> roomChange, Action<string> reportError)
    {
        try
        {
            PrivateRoom room = await Task.Run(roomChange);
            return Lookup.Found(room);
        }
        catch (RoomRejectedException ex)
        {
            _logger.Info($"The server turned down the room request. Rejection={ex.Rejection}");
            reportError(RoomRejectionText.Describe(ex.Rejection));
        }
        catch (InvitationRejectedException ex)
        {
            _logger.Info($"The server turned down the challenge. Rejection={ex.Rejection}");
            reportError(RoomInvitationRejectionText.Describe(ex.Rejection, ex.RemainingTime));
        }
        catch (InvalidSessionException ex)
        {
            ReportFailure(ex, reportError);
        }
        catch (ServerUnreachableException ex)
        {
            ReportFailure(ex, reportError);
        }
        catch (ConnectionLostException ex)
        {
            ReportFailure(ex, reportError);
        }
        catch (ServerErrorException ex)
        {
            ReportFailure(ex, reportError);
        }

        return Lookup.Missing<PrivateRoom>("The room request failed.");
    }

    private static void ReportFailure(Exception cause, Action<string> reportError)
    {
        _logger.Error("The room request could not be completed.", cause);
        reportError(Strings.RoomRequestFailed);
    }

    private Func<PrivateRoom> CreateSheetChange(PrivateRoomOptions options)
    {
        switch (Sheet.Purpose)
        {
            case RoomSheetPurpose.Create:
                return () => _rooms.CreateRoom(_session.Token, options);
            case RoomSheetPurpose.Edit:
                return () => _rooms.ChangeOptions(_session.Token, options);
            case RoomSheetPurpose.Challenge:
                string friendCode = _challengedFriend?.FriendCode ?? string.Empty;
                return () => _invitations.InviteFriend(_session.Token, friendCode, options);
            default:
                throw new InvalidOperationException($"Unsupported room sheet purpose. Purpose={Sheet.Purpose}");
        }
    }

    private bool IsTooSoonToChangeReady()
    {
        return _timeProvider.GetElapsedTime(_readyChangedAt) < PauseBeforeReadyChange;
    }

    private void CloseKickDialog()
    {
        _pendingKickNickname = string.Empty;
        IsKickDialogOpen = false;
    }

    private void ShowRoom(PrivateRoom room)
    {
        PrivateRoomMember host = room.Members.First(member => member.IsHost);
        PrivateRoomMember? own = room.Members.FirstOrDefault(member => member.Nickname == _session.Nickname);
        bool isOwnReady = own?.IsReady ?? false;
        if (!IsInRoom || isOwnReady != IsOwnReady)
        {
            _readyChangedAt = _timeProvider.GetTimestamp();
        }

        _room = room;
        Code = room.Code;
        HostNickname = host.Nickname;
        IsHost = own?.IsHost ?? false;
        IsOwnReady = isOwnReady;
        SeatCount = room.SeatCount;
        ShowSettings(room.Options);
        ShowSeats(room);
        ShowFooter(room);
        ErrorText = string.Empty;
        IsInRoom = true;
        if (IsOwnReady && !IsHost)
        {
            ForgetChangedSettings();
        }
    }

    private void ShowSettings(PrivateRoomOptions options)
    {
        string modeName = PrivateRoomModes.GetName(options.GameMode);
        int seatCount = PrivateRoomModes.GetSeatCount(options.GameMode);
        int boardSize = PrivateRoomModes.GetBoardSize(options.GameMode);
        ModeText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RoomModeValueFormat,
            modeName,
            seatCount,
            boardSize);
        WallsText = options.WallsPerPlayer.ToString(CultureInfo.CurrentCulture);
        ClockText = string.Format(CultureInfo.CurrentCulture, Strings.RoomClockFormat, options.ClockMinutes);
    }

    private void ShowSeats(PrivateRoom room)
    {
        var invitees = new Queue<PrivateRoomInvitee>(room.Invitees);
        foreach (RoomSeatViewModel seat in Seats)
        {
            PrivateRoomMember? member = room.Members.FirstOrDefault(candidate => candidate.SeatIndex == seat.SeatIndex);
            if (member is not null)
            {
                seat.ShowMember(member, _session.Nickname, IsHost);
                continue;
            }

            bool isSeatInRoom = seat.SeatIndex < room.SeatCount;
            if (isSeatInRoom && invitees.TryDequeue(out PrivateRoomInvitee? invitee))
            {
                seat.ShowInvitee(invitee);
                continue;
            }

            seat.ShowFree();
        }

        PlayersText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.RoomPlayersFormat,
            room.Members.Count,
            room.SeatCount);
        _ = ShowSeatPhotos();
    }

    private async Task ShowSeatPhotos()
    {
        List<RoomSeatViewModel> seatsWithPhoto = [.. Seats.Where(seat => seat.Avatar.HasPhoto)];
        foreach (RoomSeatViewModel seat in seatsWithPhoto)
        {
            PlayerAvatar avatar = seat.Avatar;
            byte[] photo = await _photos.ReadPhoto(seat.Nickname, avatar);
            seat.ShowPhoto(avatar, photo);
        }
    }

    private void ShowFooter(PrivateRoom room)
    {
        int openSeatCount = room.SeatCount - room.Members.Count;
        List<PrivateRoomMember> waitingMembers = [.. room.Members.Where(member => !member.IsReady)];
        IsRoomFilledAndReady = openSeatCount == 0 && waitingMembers.Count == 0;
        IsFooterPositive = IsHost ? IsRoomFilledAndReady : IsOwnReady;
        FooterText = IsHost ? DescribeHostWait(room, waitingMembers) : DescribeGuestWait();
    }

    private static string DescribeHostWait(PrivateRoom room, List<PrivateRoomMember> waitingMembers)
    {
        int freeSeatCount = room.SeatCount - room.Members.Count - room.Invitees.Count;
        if (freeSeatCount == 1)
        {
            return Strings.RoomWaitingOneSeat;
        }

        if (freeSeatCount > 1)
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.RoomWaitingSeatsFormat, freeSeatCount);
        }

        if (room.Invitees.Count > 0)
        {
            string inviteeName = PlayerNameText.Show(room.Invitees[0].Nickname);
            return string.Format(CultureInfo.CurrentCulture, Strings.RoomWaitingInviteeFormat, inviteeName);
        }

        if (waitingMembers.Count == 1)
        {
            string waitingName = PlayerNameText.Show(waitingMembers[0].Nickname);
            return string.Format(CultureInfo.CurrentCulture, Strings.RoomWaitingReadyFormat, waitingName);
        }

        return waitingMembers.Count > 1 ? Strings.RoomWaitingManyReady : Strings.RoomAllReady;
    }

    private string DescribeGuestWait()
    {
        if (!IsOwnReady)
        {
            return Strings.RoomReadyHint;
        }

        string hostName = PlayerNameText.Show(HostNickname);
        return string.Format(CultureInfo.CurrentCulture, Strings.RoomReadyWaitingFormat, hostName);
    }

    private void ForgetChangedSettings()
    {
        IsModeChanged = false;
        IsWallsChanged = false;
        IsClockChanged = false;
        SettingsNoticeText = string.Empty;
    }

    private void ShowError(string text)
    {
        ErrorText = text;
    }

    private void HandleCopiedTimer(object? state)
    {
        UiThread.Run(_uiContext, HideCopied);
    }

    private void HideCopied()
    {
        _copiedTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        IsCodeCopied = false;
    }

    private void ClearRoom()
    {
        _room = null;
        IsInRoom = false;
        IsHost = false;
        IsOwnReady = false;
        CloseKickDialog();
        ErrorText = string.Empty;
        ForgetChangedSettings();
        Sheet.Close();
    }

    private void HandleRoomUpdated(object? sender, RoomUpdatedEventArgs e)
    {
        Action applyUpdate = () => ApplyUpdate(e.Room);
        UiThread.Run(_uiContext, applyUpdate);
    }

    private void ApplyUpdate(PrivateRoom room)
    {
        if (_room is null || room.Code != _room.Code)
        {
            return;
        }

        if (!IsHost)
        {
            MarkChangedSettings(_room.Options, room.Options);
        }

        ShowRoom(room);
    }

    private void MarkChangedSettings(PrivateRoomOptions previous, PrivateRoomOptions current)
    {
        if (previous == current)
        {
            return;
        }

        IsModeChanged = IsModeChanged || previous.GameMode != current.GameMode;
        IsWallsChanged = IsWallsChanged || previous.WallsPerPlayer != current.WallsPerPlayer;
        IsClockChanged = IsClockChanged || previous.ClockMinutes != current.ClockMinutes;
        string hostName = PlayerNameText.Show(HostNickname);
        SettingsNoticeText = string.Format(CultureInfo.CurrentCulture, Strings.RoomChangedNoticeFormat, hostName);
    }

    private void HandleRoomClosed(object? sender, RoomClosedEventArgs e)
    {
        Action closeRoom = () => CloseRoom(e);
        UiThread.Run(_uiContext, closeRoom);
    }

    private void CloseRoom(RoomClosedEventArgs closing)
    {
        if (_room is null || closing.Code != _room.Code)
        {
            return;
        }

        string hostName = PlayerNameText.Show(HostNickname);
        ClearRoom();
        string format = closing.Reason == RoomCloseReason.Kicked
            ? Strings.RoomKickedNoticeFormat
            : Strings.RoomClosedNoticeFormat;
        NoticeText = string.Format(CultureInfo.CurrentCulture, format, hostName);
    }

    private void HandleInvitationAccepted(object? sender, InvitationAcceptedEventArgs e)
    {
        NoticeText = string.Empty;
        Sheet.Close();
        JoinDialog.Close();
        ShowRoom(e.Room);
    }

    private void HandleInvitationEnded(object? sender, RoomInvitationEndedEventArgs e)
    {
        Action showEndedChallenge = () => ShowEndedChallenge(e);
        UiThread.Run(_uiContext, showEndedChallenge);
    }

    private void ShowEndedChallenge(RoomInvitationEndedEventArgs endedInvitation)
    {
        if (endedInvitation.HostNickname != _session.Nickname)
        {
            return;
        }

        string inviteeName = PlayerNameText.Show(endedInvitation.InviteeNickname);
        switch (endedInvitation.Reason)
        {
            case InvitationEndReason.Declined:
                NoticeText = string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.RoomChallengeDeclinedFormat,
                    inviteeName);
                break;
            case InvitationEndReason.Expired:
                NoticeText = string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.RoomChallengeExpiredFormat,
                    inviteeName);
                break;
            case InvitationEndReason.Withdrawn:
            case InvitationEndReason.Accepted:
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(endedInvitation),
                    endedInvitation.Reason,
                    "Unsupported invitation end reason.");
        }
    }

    private void HandleMatchTakenOver(object? sender, EventArgs e)
    {
        Action leaveRoomView = () => LeaveRoomView(Strings.MatchTakenOverTitle);
        UiThread.Run(_uiContext, leaveRoomView);
    }

    private void HandleDisconnected(object? sender, EventArgs e)
    {
        Action leaveRoomView = () => LeaveRoomView(Strings.RoomLostConnectionNotice);
        UiThread.Run(_uiContext, leaveRoomView);
    }

    private void LeaveRoomView(string notice)
    {
        if (!IsInRoom)
        {
            return;
        }

        ClearRoom();
        NoticeText = notice;
    }
}
