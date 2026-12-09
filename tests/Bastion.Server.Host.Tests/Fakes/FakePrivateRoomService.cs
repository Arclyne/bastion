using System;
using Bastion.Domain.Common;
using Bastion.Domain.GameModes;
using Bastion.Server.Application.Rooms;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakePrivateRoomService : IPrivateRoomService
{
    private const string NoRoomKey = "no-room";
    private const int NoMatchId = 0;
    private const byte NoWalls = 0;
    private const byte NoClock = 0;

    public RoomSnapshot RoomAnswer { get; set; } = FakeRooms.CreateEmpty();

    public int MatchIdAnswer { get; set; } = NoMatchId;

    public Lookup<RoomSnapshot> OwnRoomAnswer { get; set; } = Lookup.Missing<RoomSnapshot>(NoRoomKey);

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public RequestedRoomSettings ReceivedSettings { get; private set; } = new(GameModeCode.Classic, NoWalls, NoClock);

    public string ReceivedCode { get; private set; } = string.Empty;

    public bool ReceivedIsReady { get; private set; }

    public string ReceivedNickname { get; private set; } = string.Empty;

    public DateTime ReceivedNow { get; private set; }

    public int CreateCallCount { get; private set; }

    public int JoinCallCount { get; private set; }

    public int SetReadyCallCount { get; private set; }

    public int ChangeSettingsCallCount { get; private set; }

    public int KickCallCount { get; private set; }

    public int StartCallCount { get; private set; }

    public int LeaveCallCount { get; private set; }

    public int FindCallCount { get; private set; }

    public RoomSnapshot CreateRoom(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now)
    {
        CreateCallCount++;
        ReceivedSettings = requestedSettings;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public RoomSnapshot JoinRoom(string sessionToken, string code, DateTime now)
    {
        JoinCallCount++;
        ReceivedCode = code;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public RoomSnapshot SetReady(string sessionToken, bool isReady, DateTime now)
    {
        SetReadyCallCount++;
        ReceivedIsReady = isReady;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public RoomSnapshot ChangeSettings(string sessionToken, RequestedRoomSettings requestedSettings, DateTime now)
    {
        ChangeSettingsCallCount++;
        ReceivedSettings = requestedSettings;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public RoomSnapshot KickPlayer(string sessionToken, string nickname, DateTime now)
    {
        KickCallCount++;
        ReceivedNickname = nickname;
        RecordRequest(sessionToken, now);
        return RoomAnswer;
    }

    public int StartMatch(string sessionToken, DateTime now)
    {
        StartCallCount++;
        RecordRequest(sessionToken, now);
        return MatchIdAnswer;
    }

    public void LeaveRoom(string sessionToken, DateTime now)
    {
        LeaveCallCount++;
        RecordRequest(sessionToken, now);
    }

    public Lookup<RoomSnapshot> FindOwnRoom(string sessionToken, DateTime now)
    {
        FindCallCount++;
        RecordRequest(sessionToken, now);
        return OwnRoomAnswer;
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
