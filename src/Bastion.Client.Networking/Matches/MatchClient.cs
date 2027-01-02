using System;
using System.ServiceModel;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Matches.Connection;
using Bastion.Client.Networking.Matches.Draws;
using Bastion.Client.Networking.Matches.Moves;
using Bastion.Client.Networking.Notifications;
using Bastion.Client.Networking.Notifications.Matches;
using Bastion.Contracts.Matches;

namespace Bastion.Client.Networking.Matches;

public sealed class MatchClient : IMatchClient
{
    private readonly IServiceChannel<IMatchService> _channel;
    private readonly INotificationClient _notificationClient;

    public MatchClient(IServiceChannel<IMatchService> channel, INotificationClient notificationClient)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(notificationClient);

        _channel = channel;
        _notificationClient = notificationClient;
    }

    public event EventHandler<ParticipationEndedEventArgs>? ParticipationEnded
    {
        add => _notificationClient.ParticipationEnded += value;
        remove => _notificationClient.ParticipationEnded -= value;
    }

    public event EventHandler<MatchEndedEventArgs>? MatchEnded
    {
        add => _notificationClient.MatchEnded += value;
        remove => _notificationClient.MatchEnded -= value;
    }

    public event EventHandler<PawnMovedEventArgs>? PawnMoved
    {
        add => _notificationClient.PawnMoved += value;
        remove => _notificationClient.PawnMoved -= value;
    }

    public event EventHandler<WallPlacedEventArgs>? WallPlaced
    {
        add => _notificationClient.WallPlaced += value;
        remove => _notificationClient.WallPlaced -= value;
    }

    public event EventHandler<OpponentConnectionEventArgs>? OpponentDisconnected
    {
        add => _notificationClient.OpponentDisconnected += value;
        remove => _notificationClient.OpponentDisconnected -= value;
    }

    public event EventHandler<OpponentConnectionEventArgs>? OpponentReconnected
    {
        add => _notificationClient.OpponentReconnected += value;
        remove => _notificationClient.OpponentReconnected -= value;
    }

    public event EventHandler? MatchTakenOver
    {
        add => _notificationClient.MatchTakenOver += value;
        remove => _notificationClient.MatchTakenOver -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawOffered
    {
        add => _notificationClient.DrawOffered += value;
        remove => _notificationClient.DrawOffered -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawRejected
    {
        add => _notificationClient.DrawRejected += value;
        remove => _notificationClient.DrawRejected -= value;
    }

    public event EventHandler<DrawEventArgs>? DrawOfferExpired
    {
        add => _notificationClient.DrawOfferExpired += value;
        remove => _notificationClient.DrawOfferExpired -= value;
    }

    public void AbandonMatch(string sessionToken, int matchId)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IMatchService> abandonMatch = service => service.AbandonMatch(sessionToken, matchId);
        Call(abandonMatch);
    }

    public PreviewedAbandonment PreviewAbandonment(string sessionToken, int matchId)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IMatchService, AbandonmentPreview> previewAbandonment = service => service.PreviewAbandonment(
            sessionToken,
            matchId);
        AbandonmentPreview preview = Call(previewAbandonment);
        return MatchContractTranslator.ToPreviewedAbandonment(preview);
    }

    public void MovePawn(string sessionToken, ChosenPawnMove chosenMove)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(chosenMove);

        var contractMove = MatchContractTranslator.ToPawnMove(chosenMove);
        Action<IMatchService> movePawn = service => service.MovePawn(sessionToken, contractMove);
        Call(movePawn);
    }

    public void PlaceWall(string sessionToken, ChosenWall wall)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);
        ArgumentNullException.ThrowIfNull(wall);

        var contractWall = MatchContractTranslator.ToWallPlacement(wall);
        Action<IMatchService> placeWall = service => service.PlaceWall(sessionToken, contractWall);
        Call(placeWall);
    }

    public FoundOngoingMatch FindOngoingMatch(string sessionToken)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IMatchService, OngoingMatch> findOngoingMatch = service => service.FindOngoingMatch(sessionToken);
        OngoingMatch ongoingMatch = Call(findOngoingMatch);
        return MatchSnapshotTranslator.ToOngoingMatch(ongoingMatch);
    }

    public RejoinedMatch RejoinMatch(string sessionToken, int matchId)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IMatchService, MatchSnapshot> rejoinMatch = service => service.RejoinMatch(sessionToken, matchId);
        MatchSnapshot snapshot = Call(rejoinMatch);
        return MatchSnapshotTranslator.ToRejoinedMatch(snapshot);
    }

    public RejoinedMatch ResumeMatch(string sessionToken, int matchId)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Func<IMatchService, MatchSnapshot> resumeMatch = service => service.ResumeMatch(sessionToken, matchId);
        MatchSnapshot snapshot = Call(resumeMatch);
        return MatchSnapshotTranslator.ToRejoinedMatch(snapshot);
    }

    public void OfferDraw(string sessionToken, int matchId)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IMatchService> offerDraw = service => service.OfferDraw(sessionToken, matchId);
        Call(offerDraw);
    }

    public void RespondToDraw(string sessionToken, int matchId, bool isAccepted)
    {
        ArgumentNullException.ThrowIfNull(sessionToken);

        Action<IMatchService> respondToDraw = service => service.RespondToDraw(sessionToken, matchId, isAccepted);
        Call(respondToDraw);
    }

    private void Call(Action<IMatchService> operation)
    {
        Func<IMatchService, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    private static bool CompleteOperation(Action<IMatchService> operation, IMatchService service)
    {
        operation(service);
        return true;
    }

    private TResult Call<TResult>(Func<IMatchService, TResult> operation)
    {
        try
        {
            return _channel.Call(operation);
        }
        catch (CommunicationException ex)
        {
            throw ToServiceCallException(ex);
        }
        catch (TimeoutException ex)
        {
            throw ToServiceCallException(ex);
        }
    }

    private static Exception ToServiceCallException(Exception cause)
    {
        Exception translated = cause switch
        {
            FaultException<MatchNotJoinedFault> => new MatchNotJoinedException(cause),
            FaultException<NotYourTurnFault> notYourTurn => ToNotYourTurnException(notYourTurn),
            FaultException<IllegalMoveFault> => new IllegalMoveException(cause),
            FaultException<IllegalWallFault> illegalWall => MatchContractTranslator.ToIllegalWallException(illegalWall),
            FaultException<DrawOfferRejectedFault> rejectedOffer => MatchContractTranslator.ToDrawOfferRejectedException(rejectedOffer),
            FaultException<DrawNotPendingFault> => new DrawNotPendingException(cause),
            _ => ServiceFailureTranslator.ToServiceCallException(cause),
        };
        return translated;
    }

    private static NotYourTurnException ToNotYourTurnException(FaultException<NotYourTurnFault> fault)
    {
        NotYourTurnFault detail = fault.Detail;
        return new NotYourTurnException(detail.CurrentTurnOrder, detail.NextMoveNumber, fault);
    }
}
