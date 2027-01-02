using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Rooms;

public sealed class TestPrivateRoomTexts : IDisposable
{
    private const int FourSeats = 4;
    private const int FreeSeatsWithHostAlone = 3;
    private const int ThirdSeat = 2;
    private const int FourthSeat = 3;
    private const string ThirdNickname = "luis_quo";
    private const string FourthNickname = "ana_alfil";

    private static readonly PrivateRoom _readyRoom = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: true);
    private static readonly PrivateRoom _roomWithGuest = PrivateRoomSampleFactory.CreateWithGuest(isGuestReady: false);
    private static readonly PrivateRoomOptions _classicOptions = PrivateRoomSampleFactory.ClassicOptions;

    private readonly PrivateRoomBench _bench = new();

    public static TheoryData<PrivateRoom, string> HostWaits { get; } = new()
    {
        { PrivateRoomSampleFactory.CreateHostAlone(), Strings.RoomWaitingOneSeat },
        {
            PrivateRoomSampleFactory.CreateHostAlone() with { SeatCount = FourSeats },
            FormatText(Strings.RoomWaitingSeatsFormat, FreeSeatsWithHostAlone)
        },
        {
            PrivateRoomSampleFactory.CreateHostWithInvitee(),
            FormatText(Strings.RoomWaitingInviteeFormat, PrivateRoomSampleFactory.GuestNickname)
        },
        { _roomWithGuest, FormatText(Strings.RoomWaitingReadyFormat, PrivateRoomSampleFactory.GuestNickname) },
        { CreateFullFourPlayerRoom(), Strings.RoomWaitingManyReady },
        { _readyRoom, Strings.RoomAllReady },
    };

    public void Dispose()
    {
        _bench.Dispose();
    }

    [Theory]
    [MemberData(nameof(HostWaits), DisableDiscoveryEnumeration = true)]
    public async Task FooterText_Host_SaysWhatIsMissing(PrivateRoom room, string expectedText)
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(room);

        Assert.Equal(expectedText, host.FooterText);
    }

    [Fact]
    public async Task FooterText_GuestNotReady_AsksForTheMark()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);

        Assert.Equal((Strings.RoomReadyHint, false), (guest.FooterText, guest.IsFooterPositive));
    }

    [Fact]
    public async Task FooterText_GuestReady_SaysTheHostStarts()
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_readyRoom);

        string expectedText = FormatText(Strings.RoomReadyWaitingFormat, PrivateRoomSampleFactory.HostNickname);
        Assert.Equal((expectedText, true), (guest.FooterText, guest.IsFooterPositive));
    }

    [Fact]
    public async Task IsFooterPositive_HostWaitingForAGuest_IsFalse()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_roomWithGuest);

        Assert.False(host.IsFooterPositive);
    }

    [Theory]
    [InlineData(PrivateRoomGameMode.Quick, PrivateRoomSampleFactory.FiveMinutes, true, false)]
    [InlineData(PrivateRoomGameMode.Classic, PrivateRoomSampleFactory.ThreeMinutes, false, true)]
    public async Task RoomUpdated_TwoChangesOfSettings_KeepsTheFirstMark(
        PrivateRoomGameMode gameMode,
        byte clockMinutes,
        bool isModeExpected,
        bool isClockExpected)
    {
        PrivateRoomViewModel guest = await _bench.JoinRoomAsGuest(_roomWithGuest);
        PrivateRoomOptions firstChange = _classicOptions with { GameMode = gameMode, ClockMinutes = clockMinutes };
        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest with { Options = firstChange });
        PrivateRoomOptions secondChange = firstChange with { WallsPerPlayer = PrivateRoomSampleFactory.FewWalls };

        _bench.Rooms.RaiseRoomUpdated(_roomWithGuest with { Options = secondChange });

        Assert.Equal((isModeExpected, isClockExpected), (guest.IsModeChanged, guest.IsClockChanged));
    }

    [Fact]
    public async Task HasError_RoomJustOpened_IsFalse()
    {
        PrivateRoomViewModel host = await _bench.OpenRoomAsHost(_readyRoom);

        Assert.False(host.HasError);
    }

    private static string FormatText(string format, object value)
    {
        return string.Format(CultureInfo.CurrentCulture, format, value);
    }

    private static PrivateRoom CreateFullFourPlayerRoom()
    {
        IReadOnlyList<PrivateRoomMember> members =
        [
            .. _readyRoom.Members,
            CreateWaitingMember(ThirdNickname, ThirdSeat),
            CreateWaitingMember(FourthNickname, FourthSeat),
        ];
        return _readyRoom with { SeatCount = FourSeats, Members = members };
    }

    private static PrivateRoomMember CreateWaitingMember(string nickname, int seatIndex)
    {
        return new PrivateRoomMember
        {
            Nickname = nickname,
            SeatIndex = seatIndex,
            IsReady = false,
            IsHost = false,
        };
    }
}
