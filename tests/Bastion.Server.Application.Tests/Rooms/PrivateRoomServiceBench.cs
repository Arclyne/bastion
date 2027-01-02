using System;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Matchmaking.Pool;
using Bastion.Server.Application.Rooms;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;

namespace Bastion.Server.Application.Tests.Rooms;

public sealed class PrivateRoomServiceBench
{
    public const int HostAccountId = 7;
    public const string HostNickname = "marta_muros";
    public const string HostToken = "marta-token";
    public const int GuestAccountId = 8;
    public const string GuestNickname = "pedro_peon";
    public const string GuestToken = "pedro-token";
    public const string Code = "K7MTQ3";
    public const string WrongCode = "AAAAAA";

    private const byte FiveMinuteClock = 5;

    private readonly FakeRoomCodeGenerator _codeGenerator = new();

    public PrivateRoomServiceBench()
    {
        Registry = new RoomRegistry(_codeGenerator);
        var playerVerifier = new RoomPlayerVerifier(
            Sessions,
            Matches,
            MatchmakingNotifier,
            Pool,
            Registry,
            PlayingDevice);
        var matchCreator = new PrivateMatchCreator(Matches, Rooms, new FakeTurnOrderShuffler());
        Keeper = new RoomKeeper(Registry, Rooms, RoomNotifier, matchCreator, MatchmakingNotifier, Pool);
        var settingsValidator = new RoomSettingsValidator(Matches);
        Service = new PrivateRoomService(Sessions, playerVerifier, settingsValidator, Keeper, PlayingDevice);
    }

    public static DateTime Now { get; } = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);

    public FakeSessionVerifier Sessions { get; } = new();

    public FakeMatchRepository Matches { get; } = new();

    public FakeMatchmakingNotifier MatchmakingNotifier { get; } = new();

    public MatchmakingPool Pool { get; } = new();

    public FakePlayingDevice PlayingDevice { get; } = new();

    public FakeRoomRepository Rooms { get; } = new();

    public FakeRoomNotifier RoomNotifier { get; } = new();

    public RoomRegistry Registry { get; }

    public RoomKeeper Keeper { get; }

    public PrivateRoomService Service { get; }

    public RoomSnapshot OpenHostRoom()
    {
        AddPlayer(HostToken, HostAccountId, HostNickname);
        _codeGenerator.Codes.Enqueue(Code);
        RequestedRoomSettings settings = CreateClassicSettings();
        return Service.CreateRoom(HostToken, settings, Now);
    }

    public void OfferCode(string code)
    {
        _codeGenerator.Codes.Enqueue(code);
    }

    public RoomSnapshot OpenRoomWithGuest()
    {
        OpenHostRoom();
        AddGuest();
        return JoinGuest();
    }

    public RoomSnapshot OpenReadyRoom()
    {
        OpenRoomWithGuest();
        return Service.SetReady(GuestToken, isReady: true, Now);
    }

    public void AddGuest()
    {
        AddPlayer(GuestToken, GuestAccountId, GuestNickname);
    }

    public void AddPlayer(string sessionToken, int accountId, string nickname)
    {
        var player = new ConnectedPlayer(accountId, nickname);
        Sessions.Add(sessionToken, player);
        MatchmakingNotifier.SubscribedAccountIds.Add(accountId);
        PlayingDevice.Connect(accountId);
    }

    public RoomSnapshot JoinGuest()
    {
        return Service.JoinRoom(GuestToken, Code, Now);
    }

    public static RequestedRoomSettings CreateClassicSettings()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        return new RequestedRoomSettings(GameModeCode.Classic, classicMode.WallsPerPlayer, FiveMinuteClock);
    }
}
