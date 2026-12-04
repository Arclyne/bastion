using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Domain.Rooms;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public sealed class RoomSettingsSheetViewModel : ViewModel
{
    public const byte DefaultClockMinutes = 5;
    private const string UnsupportedPurposeMessage = "Unsupported room sheet purpose.";

    private static readonly byte[] _clockMinuteOptions = [3, 5, 10];

    public RoomSettingsSheetViewModel()
    {
        IEnumerable<RoomModeOptionViewModel> modes = PrivateRoomModes.All.Select(
            mode => new RoomModeOptionViewModel(mode));
        Modes = [.. modes];
        IEnumerable<RoomClockOptionViewModel> clocks = _clockMinuteOptions.Select(
            minutes => new RoomClockOptionViewModel(minutes));
        Clocks = [.. clocks];
        ErrorText = string.Empty;
        ChallengedNickname = string.Empty;
        ShowOptions(PrivateRoomGameMode.Classic, PrivateRoomModes.GetProposedWalls(PrivateRoomGameMode.Classic));
        SelectClock(DefaultClockMinutes);
    }

    public IReadOnlyList<RoomModeOptionViewModel> Modes { get; }

    public IReadOnlyList<RoomClockOptionViewModel> Clocks { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public RoomSheetPurpose Purpose
    {
        get => Get<RoomSheetPurpose>();
        private set => Set(value);
    }

    [DependsOn(nameof(Purpose))]
    public bool IsEditing => Purpose == RoomSheetPurpose.Edit;

    [DependsOn(nameof(Purpose))]
    public bool IsChallenging => Purpose == RoomSheetPurpose.Challenge;

    public string ChallengedNickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ChallengedNickname))]
    public string ChallengeHintText => string.Format(
        CultureInfo.CurrentCulture,
        Strings.RoomChallengeHintFormat,
        ChallengedNickname);

    public PrivateRoomGameMode Mode
    {
        get => Get<PrivateRoomGameMode>();
        private set => Set(value);
    }

    public byte Walls
    {
        get => Get<byte>();
        private set => Set(value);
    }

    public byte ClockMinutes
    {
        get => Get<byte>();
        private set => Set(value);
    }

    public int MemberCount
    {
        get => Get<int>();
        private set => Set(value);
    }

    public bool IsSending
    {
        get => Get<bool>();
        set => Set(value);
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    [DependsOn(nameof(Purpose))]
    public string TitleKey => DescribeTitleKey(Purpose);

    [DependsOn(nameof(Purpose))]
    public string ConfirmKey => DescribeConfirmKey(Purpose);

    [DependsOn(nameof(Walls))]
    public string WallsText => Walls.ToString(CultureInfo.CurrentCulture);

    [DependsOn(nameof(Mode))]
    public string WallsHintText => string.Format(
        CultureInfo.CurrentCulture,
        Strings.RoomWallsHintFormat,
        PrivateRoomModes.GetName(Mode),
        PrivateRoomModes.GetProposedWalls(Mode));

    [DependsOn(nameof(Walls))]
    [DependsOn(nameof(IsSending))]
    public bool CanDecreaseWalls => Walls > RoomPolicy.MinimumWallsPerPlayer && !IsSending;

    [DependsOn(nameof(Walls))]
    [DependsOn(nameof(IsSending))]
    public bool CanIncreaseWalls => Walls < RoomPolicy.MaximumWallsPerPlayer && !IsSending;

    [DependsOn(nameof(IsEditing))]
    [DependsOn(nameof(MemberCount))]
    public bool HasMembersNotice => IsEditing && MemberCount > 1;

    [DependsOn(nameof(IsSending))]
    public bool CanConfirm => !IsSending;

    public void OpenToCreate()
    {
        OpenWithDefaults(RoomSheetPurpose.Create);
    }

    public void OpenToChallenge(string friendNickname)
    {
        ArgumentNullException.ThrowIfNull(friendNickname);

        ChallengedNickname = friendNickname;
        OpenWithDefaults(RoomSheetPurpose.Challenge);
    }

    public void OpenToEdit(PrivateRoomOptions options, int memberCount)
    {
        ArgumentNullException.ThrowIfNull(options);

        Purpose = RoomSheetPurpose.Edit;
        MemberCount = memberCount;
        ShowMemberCount();
        ShowOptions(options.GameMode, options.WallsPerPlayer);
        SelectClock(options.ClockMinutes);
        Open();
    }

    public void SelectMode(PrivateRoomGameMode mode)
    {
        RoomModeOptionViewModel option = Modes.First(candidate => candidate.Mode == mode);
        if (!option.IsAvailable || IsSending)
        {
            return;
        }

        ShowOptions(mode, PrivateRoomModes.GetProposedWalls(mode));
    }

    public void DecreaseWalls()
    {
        if (CanDecreaseWalls)
        {
            Walls--;
        }
    }

    public void IncreaseWalls()
    {
        if (CanIncreaseWalls)
        {
            Walls++;
        }
    }

    public void SelectClock(byte minutes)
    {
        ClockMinutes = minutes;
        foreach (RoomClockOptionViewModel clock in Clocks)
        {
            clock.IsSelected = clock.Minutes == minutes;
        }
    }

    public PrivateRoomOptions GetOptions()
    {
        return new PrivateRoomOptions(Mode, Walls, ClockMinutes);
    }

    public void ShowError(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ErrorText = text;
    }

    public void Close()
    {
        IsOpen = false;
        IsSending = false;
    }

    private static string DescribeTitleKey(RoomSheetPurpose purpose)
    {
        switch (purpose)
        {
            case RoomSheetPurpose.Create:
                return nameof(Strings.RoomCreateTitle);
            case RoomSheetPurpose.Edit:
                return nameof(Strings.RoomEditTitle);
            case RoomSheetPurpose.Challenge:
                return nameof(Strings.RoomChallengeTitle);
            default:
                throw new ArgumentOutOfRangeException(nameof(purpose), purpose, UnsupportedPurposeMessage);
        }
    }

    private static string DescribeConfirmKey(RoomSheetPurpose purpose)
    {
        switch (purpose)
        {
            case RoomSheetPurpose.Create:
                return nameof(Strings.RoomOpen);
            case RoomSheetPurpose.Edit:
                return nameof(Strings.RoomSave);
            case RoomSheetPurpose.Challenge:
                return nameof(Strings.RoomChallengeSend);
            default:
                throw new ArgumentOutOfRangeException(nameof(purpose), purpose, UnsupportedPurposeMessage);
        }
    }

    private void OpenWithDefaults(RoomSheetPurpose purpose)
    {
        Purpose = purpose;
        MemberCount = 1;
        ShowMemberCount();
        ShowOptions(PrivateRoomGameMode.Classic, PrivateRoomModes.GetProposedWalls(PrivateRoomGameMode.Classic));
        SelectClock(DefaultClockMinutes);
        Open();
    }

    private void ShowOptions(PrivateRoomGameMode mode, byte walls)
    {
        Mode = mode;
        Walls = walls;
        foreach (RoomModeOptionViewModel option in Modes)
        {
            option.IsSelected = option.Mode == mode;
        }
    }

    private void ShowMemberCount()
    {
        foreach (RoomModeOptionViewModel option in Modes)
        {
            option.ShowMemberCount(MemberCount);
        }
    }

    private void Open()
    {
        ErrorText = string.Empty;
        IsSending = false;
        IsOpen = true;
    }
}
