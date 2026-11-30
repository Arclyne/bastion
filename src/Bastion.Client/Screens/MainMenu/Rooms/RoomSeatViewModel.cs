using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed class RoomSeatViewModel : ViewModel
{
    public RoomSeatViewModel(int seatIndex)
    {
        SeatIndex = seatIndex;
        Nickname = string.Empty;
        NameText = string.Empty;
    }

    public int SeatIndex { get; }

    public string Nickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string NameText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool IsTaken
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsHost
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsReady
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsKickable
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsReportable
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsInvited
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsTaken))]
    public bool IsFree => !IsTaken;

    [DependsOn(nameof(IsTaken))]
    [DependsOn(nameof(IsReady))]
    [DependsOn(nameof(IsInvited))]
    public bool IsNotReady => IsTaken && !IsReady && !IsInvited;

    public void ShowMember(PrivateRoomMember member, string ownNickname, bool isHostView)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(ownNickname);

        bool isOwn = member.Nickname == ownNickname;
        string playerName = PlayerNameText.Show(member.Nickname);
        Nickname = member.Nickname;
        NameText = isOwn
            ? string.Format(CultureInfo.CurrentCulture, Strings.RoomOwnNameFormat, playerName)
            : playerName;
        IsHost = member.IsHost;
        IsReady = member.IsReady;
        IsKickable = isHostView && !isOwn;
        IsReportable = !isOwn;
        IsInvited = false;
        IsTaken = true;
    }

    public void ShowInvitee(PrivateRoomInvitee invitee)
    {
        ArgumentNullException.ThrowIfNull(invitee);

        Nickname = invitee.Nickname;
        NameText = PlayerNameText.Show(invitee.Nickname);
        IsHost = false;
        IsReady = false;
        IsKickable = false;
        IsReportable = false;
        IsInvited = true;
        IsTaken = true;
    }

    public void ShowFree()
    {
        Nickname = string.Empty;
        NameText = string.Empty;
        IsHost = false;
        IsReady = false;
        IsKickable = false;
        IsReportable = false;
        IsInvited = false;
        IsTaken = false;
    }
}
