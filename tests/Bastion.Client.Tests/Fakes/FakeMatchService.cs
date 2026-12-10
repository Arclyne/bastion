using System;
using Bastion.Contracts.Matches;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchService : IMatchService
{
    public AbandonmentPreview PreviewAnswer { get; set; } = new();

    public OngoingMatch OngoingMatchAnswer { get; set; } = new();

    public MatchSnapshot SnapshotAnswer { get; set; } = new();

    public Exception? Failure { get; set; }

    public string? ReceivedOperation { get; private set; }

    public string? ReceivedSessionToken { get; private set; }

    public int? ReceivedMatchId { get; private set; }

    public PawnMove? ReceivedPawnMove { get; private set; }

    public WallPlacement? ReceivedWall { get; private set; }

    public bool? ReceivedIsAccepted { get; private set; }

    public void AbandonMatch(string? sessionToken, int matchId)
    {
        ReceiveMatch(nameof(AbandonMatch), sessionToken, matchId);
    }

    public AbandonmentPreview PreviewAbandonment(string? sessionToken, int matchId)
    {
        ReceiveMatch(nameof(PreviewAbandonment), sessionToken, matchId);
        return PreviewAnswer;
    }

    public void MovePawn(string? sessionToken, PawnMove? pawnMove)
    {
        ReceivedPawnMove = pawnMove;
        Receive(nameof(MovePawn), sessionToken);
    }

    public void PlaceWall(string? sessionToken, WallPlacement? wall)
    {
        ReceivedWall = wall;
        Receive(nameof(PlaceWall), sessionToken);
    }

    public OngoingMatch FindOngoingMatch(string? sessionToken)
    {
        Receive(nameof(FindOngoingMatch), sessionToken);
        return OngoingMatchAnswer;
    }

    public MatchSnapshot RejoinMatch(string? sessionToken, int matchId)
    {
        ReceiveMatch(nameof(RejoinMatch), sessionToken, matchId);
        return SnapshotAnswer;
    }

    public void OfferDraw(string? sessionToken, int matchId)
    {
        ReceiveMatch(nameof(OfferDraw), sessionToken, matchId);
    }

    public void RespondToDraw(string? sessionToken, int matchId, bool isAccepted)
    {
        ReceivedIsAccepted = isAccepted;
        ReceiveMatch(nameof(RespondToDraw), sessionToken, matchId);
    }

    private void ReceiveMatch(string operation, string? sessionToken, int matchId)
    {
        ReceivedMatchId = matchId;
        Receive(operation, sessionToken);
    }

    private void Receive(string operation, string? sessionToken)
    {
        ReceivedOperation = operation;
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }
}
