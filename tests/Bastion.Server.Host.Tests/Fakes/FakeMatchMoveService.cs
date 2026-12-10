using System;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Moves;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeMatchMoveService : IMatchMoveService
{
    private const int NoMatchId = 0;
    private const short NoMoveNumber = 0;

    public Exception? Failure { get; set; }

    public string ReceivedSessionToken { get; private set; } = string.Empty;

    public ChosenPawnMove ReceivedPawnMove { get; private set; } = new(NoMatchId, NoMoveNumber, string.Empty);

    public ChosenWall ReceivedWall { get; private set; } = new()
    {
        MatchId = NoMatchId,
        MoveNumber = NoMoveNumber,
        Groove = string.Empty,
        Orientation = WallOrientation.Horizontal,
    };

    public DateTime ReceivedNow { get; private set; }

    public int PawnCallCount { get; private set; }

    public int WallCallCount { get; private set; }

    public void MovePawn(string sessionToken, ChosenPawnMove chosenMove, DateTime now)
    {
        PawnCallCount++;
        ReceivedPawnMove = chosenMove;
        RecordRequest(sessionToken, now);
    }

    public void PlaceWall(string sessionToken, ChosenWall chosenWall, DateTime now)
    {
        WallCallCount++;
        ReceivedWall = chosenWall;
        RecordRequest(sessionToken, now);
    }

    private void RecordRequest(string sessionToken, DateTime now)
    {
        ReceivedSessionToken = sessionToken;
        ReceivedNow = now;
        FakeFailure.ThrowIfSet(Failure);
    }
}
