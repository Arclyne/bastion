using System;
using System.Data.Common;
using Bastion.Contracts.Matches;
using Bastion.Domain.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Abandonment;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Connection;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Matches.Moves;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Host.Sessions;
using CoreWCF;
using log4net;
using ContractMatchSnapshot = Bastion.Contracts.Matches.MatchSnapshot;
using DomainAbandonmentPreview = Bastion.Domain.Matches.AbandonmentPreview;
using DomainMatchSnapshot = Bastion.Server.Application.Matches.Connection.MatchSnapshot;

namespace Bastion.Server.Host.Matches;

/// <inheritdoc/>
[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Multiple)]
public sealed class MatchService : IMatchService
{
    private const string ServerFailureReason = "The server could not record the match change.";
    private const int NoMatchId = 0;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(MatchService));

    private readonly IMatchAbandonmentService _matchAbandonmentService;
    private readonly IMatchMoveService _matchMoveService;
    private readonly IMatchConnectionService _matchConnectionService;
    private readonly IMatchDrawService _matchDrawService;
    private readonly TimeProvider _timeProvider;
    private readonly IMatchGate _matchGate;

    public MatchService(
        IMatchAbandonmentService matchAbandonmentService,
        IMatchMoveService matchMoveService,
        IMatchConnectionService matchConnectionService,
        IMatchDrawService matchDrawService,
        TimeProvider timeProvider,
        IMatchGate matchGate)
    {
        ArgumentNullException.ThrowIfNull(matchAbandonmentService);
        ArgumentNullException.ThrowIfNull(matchMoveService);
        ArgumentNullException.ThrowIfNull(matchConnectionService);
        ArgumentNullException.ThrowIfNull(matchDrawService);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(matchGate);

        _matchAbandonmentService = matchAbandonmentService;
        _matchMoveService = matchMoveService;
        _matchConnectionService = matchConnectionService;
        _matchDrawService = matchDrawService;
        _timeProvider = timeProvider;
        _matchGate = matchGate;
    }

    /// <inheritdoc/>
    public void AbandonMatch(string? sessionToken, int matchId)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Action abandonMatch = () => _matchAbandonmentService.AbandonMatch(token, matchId, GetUtcNow());
        TranslateMatchFailures(nameof(AbandonMatch), matchId, abandonMatch);
    }

    /// <inheritdoc/>
    public AbandonmentPreview PreviewAbandonment(string? sessionToken, int matchId)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<AbandonmentPreview> previewAbandonment = () => PreviewAbandonmentThroughApplication(token, matchId);
        return TranslateMatchFailures(nameof(PreviewAbandonment), matchId, previewAbandonment);
    }

    /// <inheritdoc/>
    public void MovePawn(string? sessionToken, PawnMove? pawnMove)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        if (pawnMove is null)
        {
            _logger.Warn("A pawn move arrived without its data.");
            var missingMove = new IllegalMoveException();
            throw MatchTranslator.ToFault(missingMove);
        }

        var chosenMove = MatchTranslator.ToChosenPawnMove(pawnMove);
        Action movePawn = () => _matchMoveService.MovePawn(token, chosenMove, GetUtcNow());
        TranslateMatchFailures(nameof(MovePawn), pawnMove.MatchId, movePawn);
    }

    /// <inheritdoc/>
    public void PlaceWall(string? sessionToken, WallPlacement? wall)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        if (wall is null || !Enum.IsDefined(wall.Orientation))
        {
            _logger.Warn("A wall arrived without its data or with an unknown orientation.");
            throw MatchTranslator.CreateUnreadableWallFault();
        }

        var chosenWall = MatchTranslator.ToChosenWall(wall);
        Action placeWall = () => _matchMoveService.PlaceWall(token, chosenWall, GetUtcNow());
        TranslateMatchFailures(nameof(PlaceWall), wall.MatchId, placeWall);
    }

    /// <inheritdoc/>
    public OngoingMatch FindOngoingMatch(string? sessionToken)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<OngoingMatch> findOngoingMatch = () => FindOngoingMatchThroughApplication(token);
        return TranslateFailures(nameof(FindOngoingMatch), NoMatchId, findOngoingMatch);
    }

    /// <inheritdoc/>
    public ContractMatchSnapshot RejoinMatch(string? sessionToken, int matchId)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Func<ContractMatchSnapshot> rejoinMatch = () => RejoinMatchThroughApplication(token, matchId);
        return TranslateMatchFailures(nameof(RejoinMatch), matchId, rejoinMatch);
    }

    /// <inheritdoc/>
    public void OfferDraw(string? sessionToken, int matchId)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        Action offerDraw = () => _matchDrawService.OfferDraw(token, matchId, GetUtcNow());
        TranslateMatchFailures(nameof(OfferDraw), matchId, offerDraw);
    }

    /// <inheritdoc/>
    public void RespondToDraw(string? sessionToken, int matchId, bool isAccepted)
    {
        string token = SessionTranslator.RequireSessionToken(sessionToken);
        var response = new DrawResponse(matchId, isAccepted);
        Action respondToDraw = () => _matchDrawService.RespondToDraw(token, response, GetUtcNow());
        TranslateMatchFailures(nameof(RespondToDraw), matchId, respondToDraw);
    }

    private AbandonmentPreview PreviewAbandonmentThroughApplication(string token, int matchId)
    {
        DomainAbandonmentPreview preview = _matchAbandonmentService.PreviewAbandonment(token, matchId, GetUtcNow());
        return MatchTranslator.ToContractPreview(preview);
    }

    private OngoingMatch FindOngoingMatchThroughApplication(string token)
    {
        Lookup<DomainMatchSnapshot> foundSnapshot = _matchConnectionService.FindOngoingMatch(token, GetUtcNow());
        return MatchSnapshotTranslator.ToOngoingMatch(foundSnapshot);
    }

    private static TResult TranslateFailures<TResult>(string operationName, int matchId, Func<TResult> operation)
    {
        try
        {
            return operation();
        }
        catch (InvalidSessionException ex)
        {
            throw SessionTranslator.ToFault(ex);
        }
        catch (MatchNotJoinedException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (NotYourTurnException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (IllegalMoveException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (IllegalWallException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (DrawOfferRejectedException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (DrawNotPendingException ex)
        {
            throw MatchTranslator.ToFault(ex);
        }
        catch (MatchClosurePendingException ex)
        {
            _logger.Warn(
                "A match change was refused because the match closure is pending. "
                + $"Operation={operationName}; MatchId={matchId}; IncidentId={ex.IncidentId}");
            throw new FaultException($"{ServerFailureReason} IncidentId={ex.IncidentId}");
        }
        catch (MatchRepositoryException ex)
        {
            _logger.Error($"The match repository could not be used. Operation={operationName}; MatchId={matchId}", ex);
            throw new FaultException(ServerFailureReason);
        }
        catch (DbException ex)
        {
            _logger.Error($"A database command failed. Operation={operationName}; MatchId={matchId}", ex);
            throw new FaultException(ServerFailureReason);
        }
    }

    private ContractMatchSnapshot RejoinMatchThroughApplication(string token, int matchId)
    {
        DomainMatchSnapshot snapshot = _matchConnectionService.RejoinMatch(token, matchId, GetUtcNow());
        return MatchSnapshotTranslator.ToContractSnapshot(snapshot);
    }

    private TResult TranslateMatchFailures<TResult>(string operationName, int matchId, Func<TResult> operation)
    {
        Func<TResult> gatedOperation = () => _matchGate.Run(matchId, operation);
        return TranslateFailures(operationName, matchId, gatedOperation);
    }

    private void TranslateMatchFailures(string operationName, int matchId, Action operation)
    {
        Func<bool> completeOperation = () => CompleteOperation(operation);
        TranslateMatchFailures(operationName, matchId, completeOperation);
    }

    private static bool CompleteOperation(Action operation)
    {
        operation();
        return true;
    }

    private DateTime GetUtcNow()
    {
        return _timeProvider.GetUtcNow().UtcDateTime;
    }
}
