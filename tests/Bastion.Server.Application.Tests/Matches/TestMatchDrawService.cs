using System;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matches.Clock;
using Bastion.Server.Application.Matches.Closure;
using Bastion.Server.Application.Matches.Draws;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestMatchDrawService
{
    private const int MatchId = 51;
    private const int FirstAccountId = 12;
    private const int SecondAccountId = 13;
    private const int OutsiderAccountId = 5;
    private const string FirstToken = "first-token";
    private const string SecondToken = "second-token";
    private const string OutsiderToken = "outsider-token";
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;

    private static readonly DateTime _startedAt = new(2026, 11, 19, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _offeredAt = new(2026, 11, 19, 18, 1, 0, DateTimeKind.Utc);
    private static readonly DateTime _answeredAt = new(2026, 11, 19, 18, 1, 20, DateTimeKind.Utc);
    private static readonly DrawAnswer _acceptance = new(MatchId, IsAccepted: true);
    private static readonly DrawAnswer _rejection = new(MatchId, IsAccepted: false);

    private readonly FakeSessionVerifier _sessionVerifier = new();
    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeMatchEndNotifier _matchEndNotifier = new();
    private readonly MatchClosureStore _closureStore = new();
    private readonly MatchReviewLog _reviewLog = new();
    private readonly FakeMatchDrawNotifier _drawNotifier = new();
    private readonly MatchDrawService _drawService;

    public TestMatchDrawService()
    {
        var matchCloser = new MatchCloser(_matchRepository, _matchEndNotifier, _closureStore, _reviewLog);
        _drawService = new MatchDrawService(_sessionVerifier, _matchRepository, matchCloser, _drawNotifier);
        _sessionVerifier.Add(FirstToken, new ConnectedPlayer(FirstAccountId, "marta_muros"));
        _sessionVerifier.Add(SecondToken, new ConnectedPlayer(SecondAccountId, "pedro_peon"));
        _sessionVerifier.Add(OutsiderToken, new ConnectedPlayer(OutsiderAccountId, "nico_nuevo"));
    }

    [Fact]
    public void OfferDraw_TwoPlayers_SavesTheOffer()
    {
        AddMatch();

        _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Single(_matchRepository.MatchesSavedWithDrawOffer);
    }

    [Fact]
    public void OfferDraw_TwoPlayers_TellsOnlyTheRival()
    {
        AddMatch();
        int[] expectedRecipients = [SecondAccountId];

        _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Equal(expectedRecipients, _drawNotifier.OfferRecipients);
    }

    [Fact]
    public void OfferDraw_TwoPlayers_SaysWhoOffered()
    {
        AddMatch();

        _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Equal(Match.FirstTurnOrder, _drawNotifier.OffererTurnOrders.Single());
    }

    [Fact]
    public void OfferDraw_AlreadyOffered_ThrowsDrawOfferRejectedException()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        Action offerDraw = () => _drawService.OfferDraw(FirstToken, MatchId, _answeredAt);

        Assert.Throws<DrawOfferRejectedException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_RivalAlreadyOffered_ClosesTheMatch()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        _drawService.OfferDraw(SecondToken, MatchId, _answeredAt);

        Assert.Single(_matchRepository.ClosuresSavedWithoutMove);
    }

    [Fact]
    public void OfferDraw_Outsider_ThrowsMatchNotJoinedException()
    {
        AddMatch();

        Action offerDraw = () => _drawService.OfferDraw(OutsiderToken, MatchId, _offeredAt);

        Assert.Throws<MatchNotJoinedException>(offerDraw);
    }

    [Fact]
    public void RespondToDraw_Accepted_AnnouncesADraw()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        _drawService.RespondToDraw(SecondToken, _acceptance, _answeredAt);

        NotifiedMatchEnd notified = _matchEndNotifier.NotifiedMatchEnds.Single();
        Assert.Equal(MatchEndReason.Draw, notified.Notice.EndReason);
    }

    [Fact]
    public void RespondToDraw_Accepted_SavesTheElo()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        _drawService.RespondToDraw(SecondToken, _acceptance, _answeredAt);

        MatchClosure closure = _matchRepository.ClosuresSavedWithoutMove.Single();
        Assert.Equal(StartingElo, closure.Match.GetParticipation(FirstAccountId).FinalElo);
    }

    [Fact]
    public void RespondToDraw_Rejected_TellsTheOfferer()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);
        int[] expectedRecipients = [FirstAccountId];

        _drawService.RespondToDraw(SecondToken, _rejection, _answeredAt);

        Assert.Equal(expectedRecipients, _drawNotifier.RejectionRecipients);
    }

    [Fact]
    public void RespondToDraw_Rejected_KeepsTheMatchGoing()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        _drawService.RespondToDraw(SecondToken, _rejection, _answeredAt);

        Assert.False(match.IsFinished());
    }

    [Fact]
    public void RespondToDraw_NoOffer_ThrowsDrawNotPendingException()
    {
        AddMatch();

        Action respondToDraw = () => _drawService.RespondToDraw(SecondToken, _acceptance, _answeredAt);

        Assert.Throws<DrawNotPendingException>(respondToDraw);
    }

    [Fact]
    public void RespondToDraw_OwnOffer_ThrowsDrawNotPendingException()
    {
        Match match = AddMatch();
        match.OfferDraw(FirstAccountId, _offeredAt);

        Action respondToDraw = () => _drawService.RespondToDraw(FirstToken, _acceptance, _answeredAt);

        Assert.Throws<DrawNotPendingException>(respondToDraw);
    }

    [Fact]
    public void OfferDraw_RivalAwayTheWholeDelay_ThrowsMatchNotJoinedException()
    {
        Match match = AddMatch();
        match.Disconnect(SecondAccountId, _offeredAt - MatchConnectionPolicy.ReturnDelay);

        Action offerDraw = () => _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Throws<MatchNotJoinedException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_SavedButUnconfirmed_TellsTheRival()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        int[] expectedRecipients = [SecondAccountId];

        _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Equal(expectedRecipients, _drawNotifier.OfferRecipients);
    }

    [Fact]
    public void OfferDraw_NeverSaved_ThrowsTheFailure()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddMatchUnderItsOwnId;

        Action offerDraw = () => _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Throws<MatchRepositoryException>(offerDraw);
    }

    [Fact]
    public void RespondToDraw_RejectionSavedButUnconfirmed_TellsTheOfferer()
    {
        AddMatchWithOffer();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        int[] expectedRecipients = [FirstAccountId];

        _drawService.RespondToDraw(SecondToken, _rejection, _answeredAt);

        Assert.Equal(expectedRecipients, _drawNotifier.RejectionRecipients);
    }

    [Fact]
    public void RespondToDraw_RejectionNeverSaved_ThrowsTheFailure()
    {
        AddMatchWithOffer();
        _matchRepository.ChangeSaveFailure = new MatchRepositoryException();
        _matchRepository.SaveFailing = AddMatchWithOffer;

        Action respondToDraw = () => _drawService.RespondToDraw(SecondToken, _rejection, _answeredAt);

        Assert.Throws<MatchRepositoryException>(respondToDraw);
    }

    [Fact]
    public void OfferDraw_MatchNotStored_ThrowsMatchNotJoinedException()
    {
        Action offerDraw = () => _drawService.OfferDraw(FirstToken, MatchId, _offeredAt);

        Assert.Throws<MatchNotJoinedException>(offerDraw);
    }

    [Fact]
    public void OfferDraw_RivalAlreadyOffered_AnnouncesNoOffer()
    {
        AddMatchWithOffer();

        _drawService.OfferDraw(SecondToken, MatchId, _answeredAt);

        Assert.Empty(_drawNotifier.OfferRecipients);
    }

    private void AddMatchWithOffer()
    {
        AddMatchUnderItsOwnId();
        _matchRepository.MatchesById[MatchId].OfferDraw(FirstAccountId, _offeredAt);
    }

    private void AddMatchUnderItsOwnId()
    {
        Match match = AddMatch();
        _matchRepository.MatchesById[match.MatchId] = match;
    }

    private Match AddMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(FirstAccountId, StartingElo),
            new(SecondAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        _matchRepository.MatchesById[MatchId] = match;
        return match;
    }
}
