using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Rooms;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class TestPrivateRoomSettings
{
    private const byte OtherWallCount = 4;
    private const byte TenMinuteClock = 10;
    private const int OtherGuestAccountId = 9;
    private const string OtherGuestToken = "ana-token";
    private const string OtherGuestNickname = "ana_alfil";

    private static readonly RequestedRoomSettings _otherSettings =
        new(GameModeCode.Classic, OtherWallCount, TenMinuteClock);

    private static readonly RequestedRoomSettings _fourPlayerSettings =
        new(GameModeCode.FourPlayers, OtherWallCount, TenMinuteClock);

    private readonly PrivateRoomServiceBench _bench = new();

    [Fact]
    public void ChangeSettings_CannotBeSaved_KeepsPreviousSettings()
    {
        RoomSnapshot room = _bench.OpenRoomWithGuest();
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        RecordChange();

        Assert.Equal(room.Settings, FindRoom().Settings);
    }

    [Fact]
    public void ChangeSettings_CannotBeSaved_ThrowsRepositoryException()
    {
        _bench.OpenRoomWithGuest();
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        Exception? failure = RecordChange();

        Assert.Same(_bench.Rooms.SettingsSaveFailure, failure);
    }

    [Fact]
    public void ChangeSettings_CannotBeSaved_ShowsTheRestoredRoomToTheGuest()
    {
        RoomSnapshot room = _bench.OpenRoomWithGuest();
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        RecordChange();

        Assert.Equal(room.Settings, _bench.RoomNotifier.UpdatedRooms[^1].Room.Settings);
    }

    [Fact]
    public void ChangeSettings_CannotBeSaved_AsksTheGuestToBeReadyAgain()
    {
        _bench.OpenReadyRoom();
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        RecordChange();

        Assert.False(_bench.RoomNotifier.UpdatedRooms[^1].Room.Members[^1].IsReady);
    }

    [Fact]
    public void ChangeSettings_HostLeftWhileSaving_ReportsTheFailedSave()
    {
        _bench.OpenRoomWithGuest();
        _bench.Rooms.SettingsArrived = LeaveAsHost;
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        Exception? failure = RecordChange();

        Assert.Same(_bench.Rooms.SettingsSaveFailure, failure);
    }

    [Fact]
    public void ChangeSettings_CannotBeSavedNorRestored_SavesTheNewSettingsAgain()
    {
        RoomSnapshot room = _bench.OpenRoomWithGuest();
        _bench.Matches.ActiveGameMode = GameModeSampleFactory.CreateFourPlayers();
        _bench.Rooms.SettingsArrived = SeatAnotherGuest;
        _bench.Rooms.SettingsSaveFailure = new RoomRepositoryException();

        RecordChange(_fourPlayerSettings);

        RoomSettings savedSettings = _bench.Rooms.ChangedSettingsByRoomId[room.Identity.RoomId];
        Assert.Equal(FindRoom().Settings, savedSettings);
    }

    private void SeatAnotherGuest()
    {
        _bench.Rooms.SettingsArrived = RecoverRepository;
        _bench.AddPlayer(OtherGuestToken, OtherGuestAccountId, OtherGuestNickname);
        _bench.Service.JoinRoom(OtherGuestToken, PrivateRoomServiceBench.Code, PrivateRoomServiceBench.Now);
    }

    private void RecoverRepository()
    {
        _bench.Rooms.SettingsSaveFailure = null;
    }

    private void LeaveAsHost()
    {
        _bench.Service.LeaveRoom(PrivateRoomServiceBench.HostToken, PrivateRoomServiceBench.Now);
    }

    private RoomSnapshot FindRoom()
    {
        return _bench.Registry.FindRoomOf(PrivateRoomServiceBench.HostAccountId).GetValue();
    }

    private Exception? RecordChange()
    {
        return RecordChange(_otherSettings);
    }

    private Exception? RecordChange(RequestedRoomSettings settings)
    {
        Action changeSettings = () => _bench.Service.ChangeSettings(
            PrivateRoomServiceBench.HostToken,
            settings,
            PrivateRoomServiceBench.Now);
        return Record.Exception(changeSettings);
    }
}
