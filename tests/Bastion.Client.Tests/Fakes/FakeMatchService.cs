using System;
using Bastion.Contracts.Matches;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeMatchService : IMatchService
{
    public Exception? Failure { get; set; }

    public void AbandonMatch(string? sessionToken, int matchId)
    {
        ThrowFailureIfSet();
    }

    public AbandonmentPreview PreviewAbandonment(string? sessionToken, int matchId)
    {
        ThrowFailureIfSet();
        return new AbandonmentPreview();
    }

    public void MovePawn(string? sessionToken, PawnMove? pawnMove)
    {
        ThrowFailureIfSet();
    }

    public void PlaceWall(string? sessionToken, WallPlacement? wall)
    {
        ThrowFailureIfSet();
    }

    public OngoingMatch FindOngoingMatch(string? sessionToken)
    {
        ThrowFailureIfSet();
        return new OngoingMatch();
    }

    public MatchSnapshot RejoinMatch(string? sessionToken, int matchId)
    {
        ThrowFailureIfSet();
        return new MatchSnapshot();
    }

    public void OfferDraw(string? sessionToken, int matchId)
    {
        ThrowFailureIfSet();
    }

    public void RespondToDraw(string? sessionToken, int matchId, bool isAccepted)
    {
        ThrowFailureIfSet();
    }

    private void ThrowFailureIfSet()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}
