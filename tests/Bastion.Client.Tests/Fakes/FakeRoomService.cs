using System;
using Bastion.Contracts.Rooms;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeRoomService : IRoomService
{
    public Exception? Failure { get; set; }

    public RoomState CreateRoom(string? sessionToken, RoomOptions? options)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public RoomState JoinRoom(string? sessionToken, string? code)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public RoomState SetReady(string? sessionToken, bool isReady)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public RoomState ChangeOptions(string? sessionToken, RoomOptions? options)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public void StartMatch(string? sessionToken)
    {
        ThrowFailureIfSet();
    }

    public RoomState KickPlayer(string? sessionToken, string? nickname)
    {
        ThrowFailureIfSet();
        return new RoomState();
    }

    public void LeaveRoom(string? sessionToken)
    {
        ThrowFailureIfSet();
    }

    public OwnRoomResult FindOwnRoom(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new OwnRoomResult();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
