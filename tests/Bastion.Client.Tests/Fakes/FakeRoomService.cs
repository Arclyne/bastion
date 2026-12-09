using System;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomService : IRoomService
{
    public RoomState RoomAnswer { get; set; } = new();

    public OwnRoomResult OwnRoomAnswer { get; set; } = new();

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public RoomOptions? ReceivedOptions { get; private set; }

    public string? ReceivedCode { get; private set; }

    public bool? ReceivedIsReady { get; private set; }

    public string? ReceivedNickname { get; private set; }

    public RoomState CreateRoom(string? sessionToken, RoomOptions? options)
    {
        ReceivedOptions = options;
        Receive(nameof(CreateRoom), sessionToken);
        return RoomAnswer;
    }

    public RoomState JoinRoom(string? sessionToken, string? code)
    {
        ReceivedCode = code;
        Receive(nameof(JoinRoom), sessionToken);
        return RoomAnswer;
    }

    public RoomState SetReady(string? sessionToken, bool isReady)
    {
        ReceivedIsReady = isReady;
        Receive(nameof(SetReady), sessionToken);
        return RoomAnswer;
    }

    public RoomState ChangeOptions(string? sessionToken, RoomOptions? options)
    {
        ReceivedOptions = options;
        Receive(nameof(ChangeOptions), sessionToken);
        return RoomAnswer;
    }

    public void StartMatch(string? sessionToken)
    {
        Receive(nameof(StartMatch), sessionToken);
    }

    public RoomState KickPlayer(string? sessionToken, string? nickname)
    {
        ReceivedNickname = nickname;
        Receive(nameof(KickPlayer), sessionToken);
        return RoomAnswer;
    }

    public void LeaveRoom(string? sessionToken)
    {
        Receive(nameof(LeaveRoom), sessionToken);
    }

    public OwnRoomResult FindOwnRoom(string? sessionToken)
    {
        Receive(nameof(FindOwnRoom), sessionToken);
        return OwnRoomAnswer;
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
