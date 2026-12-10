using System;
using System.Linq;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Domain.Matchmaking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Statistics;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Matchmaking;
using Bastion.Server.Application.Matchmaking.Creation;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matchmaking;

public sealed class TestRankedMatchCreator
{
    private const int FirstAccountId = 1;
    private const int SecondAccountId = 2;
    private const string FirstNickname = "marta_muros";
    private const string SecondNickname = "leo_peon";
    private const short FirstEloRating = 1210;
    private const int GeneratedMatchId = 42;
    private const string RepositoryFailureMessage = "The database is not reachable.";
    private const int ThirdAccountId = 3;
    private const int FourthAccountId = 4;
    private const string ThirdNickname = "ana_alfil";
    private const string FourthNickname = "rui_torre";
    private const byte TenMinutes = 10;
    private const int FourParticipants = 4;
    private const byte SecondIconId = 12;
    private const string SecondPhotoId = "leo-photo";

    private static readonly DateTime _startedAt = new(2026, 11, 5, 18, 0, 0, DateTimeKind.Utc);
    private static readonly ProfileAvatar _secondAvatar = new(SecondIconId, SecondPhotoId);

    private static readonly SearchChoice _classicChoice =
        new(GameModeCode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly FakeTurnOrderShuffler _turnOrderShuffler = new();
    private readonly FakeMatchmakingNotifier _matchmakingNotifier = new();
    private readonly RankedMatchCreator _rankedMatchCreator;
    private readonly MatchPairing _pairing;

    public TestRankedMatchCreator()
    {
        _rankedMatchCreator = new RankedMatchCreator(_matchRepository, _turnOrderShuffler, _matchmakingNotifier);
        _pairing = CreatePairing(FirstNickname);
    }

    [Fact]
    public void CreateMatch_ActiveGameMode_SavesOneMatch()
    {
        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        Assert.Single(_matchRepository.SavedMatches);
    }

    [Fact]
    public void CreateMatch_ActiveGameMode_NotifiesSavedMatchId()
    {
        _matchRepository.NextMatchId = GeneratedMatchId;

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        Assert.Equal(GeneratedMatchId, createdMatch.MatchId);
    }

    [Fact]
    public void CreateMatch_ShuffleReversesPlayers_GivesFirstTurnToSecondPlayer()
    {
        _turnOrderShuffler.ShouldReverseOrder = true;

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        CreatedMatchParticipant firstPlayer = FindParticipant(Match.FirstTurnOrder);
        Assert.Equal(SecondNickname, firstPlayer.Player.Nickname);
    }

    [Fact]
    public void CreateMatch_SearchWithAvatar_GivesParticipantSameAvatar()
    {
        _turnOrderShuffler.ShouldReverseOrder = true;

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        CreatedMatchParticipant firstPlayer = FindParticipant(Match.FirstTurnOrder);
        Assert.Equal(_secondAvatar, firstPlayer.Player.Avatar);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void CreateMatch_EnglishOrSpanishNickname_KeepsSameNickname(string nickname)
    {
        MatchPairing pairing = CreatePairing(nickname);

        _rankedMatchCreator.CreateMatch(pairing, _startedAt);

        CreatedMatchParticipant firstPlayer = FindParticipant(Match.FirstTurnOrder);
        Assert.Equal(nickname, firstPlayer.Player.Nickname);
    }

    [Fact]
    public void CreateMatch_PlayerWithStatistic_KeepsTheirElo()
    {
        _matchRepository.EloRatingsByAccountId[FirstAccountId] = FirstEloRating;

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        CreatedMatchParticipant firstPlayer = FindParticipant(Match.FirstTurnOrder);
        Assert.Equal(FirstEloRating, firstPlayer.EloRating);
    }

    [Fact]
    public void CreateMatch_PlayerWithoutStatistic_StartsAtDefaultElo()
    {
        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        CreatedMatchParticipant secondPlayer = FindParticipant(Match.SecondTurnOrder);
        Assert.Equal(ModeStatistic.DefaultEloRating, secondPlayer.EloRating);
    }

    [Fact]
    public void CreateMatch_InactiveGameMode_NotifiesMatchCreationFailed()
    {
        _matchRepository.ActiveGameMode = null;

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[FirstAccountId];
        Assert.Equal(SearchEndReason.MatchCreationFailed, reason);
    }

    [Fact]
    public void CreateMatch_FourSeatGameMode_NotifiesMatchCreationFailed()
    {
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateClassicWithFourSeats();

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[FirstAccountId];
        Assert.Equal(SearchEndReason.MatchCreationFailed, reason);
    }

    [Fact]
    public void CreateMatch_QuickTenMinutesPairing_UsesChosenModeAndClock()
    {
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateQuick();
        var quickChoice = new SearchChoice(GameModeCode.Quick, TenMinutes);
        MatchSearch[] players =
        [
            new(FirstAccountId, FirstNickname, ModeStatistic.DefaultEloRating, quickChoice, _startedAt),
            new(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, quickChoice, _startedAt),
        ];

        _rankedMatchCreator.CreateMatch(new MatchPairing(quickChoice, players), _startedAt);

        MatchFormat format = _matchmakingNotifier.CreatedMatches.Single().Format;
        Assert.Equal((GameModeCode.Quick, TenMinutes), (format.GameMode.Code, format.ClockMinutes));
    }

    [Fact]
    public void CreateMatch_FourPlayersPairing_SeatsFourParticipants()
    {
        _matchRepository.ActiveGameMode = GameModeSampleFactory.CreateFourPlayers();
        var fourPlayersChoice = new SearchChoice(GameModeCode.FourPlayers, MatchmakingPolicy.DefaultClockMinutes);
        MatchSearch[] players =
        [
            new(FirstAccountId, FirstNickname, ModeStatistic.DefaultEloRating, fourPlayersChoice, _startedAt),
            new(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, fourPlayersChoice, _startedAt),
            new(ThirdAccountId, ThirdNickname, ModeStatistic.DefaultEloRating, fourPlayersChoice, _startedAt),
            new(FourthAccountId, FourthNickname, ModeStatistic.DefaultEloRating, fourPlayersChoice, _startedAt),
        ];

        _rankedMatchCreator.CreateMatch(new MatchPairing(fourPlayersChoice, players), _startedAt);

        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        Assert.Equal(FourParticipants, createdMatch.Participants.Count);
    }

    [Fact]
    public void CreateMatch_RepositoryFails_NotifiesMatchCreationFailed()
    {
        var cause = new InvalidOperationException(RepositoryFailureMessage);
        _matchRepository.MatchSaveFailure = new MatchRepositoryException(cause);

        _rankedMatchCreator.CreateMatch(_pairing, _startedAt);

        SearchEndReason reason = _matchmakingNotifier.EndReasonsByAccountId[FirstAccountId];
        Assert.Equal(SearchEndReason.MatchCreationFailed, reason);
    }

    private static MatchPairing CreatePairing(string firstNickname)
    {
        var firstSearch = new MatchSearch(FirstAccountId, firstNickname, ModeStatistic.DefaultEloRating, _classicChoice, _startedAt);
        var secondSearch = new MatchSearch(SecondAccountId, SecondNickname, ModeStatistic.DefaultEloRating, _classicChoice, _startedAt)
        {
            Avatar = _secondAvatar,
        };
        MatchSearch[] players = [firstSearch, secondSearch];
        return new MatchPairing(_classicChoice, players);
    }

    private CreatedMatchParticipant FindParticipant(byte turnOrder)
    {
        CreatedMatch createdMatch = _matchmakingNotifier.CreatedMatches.Single();
        return createdMatch.Participants.First(participant => participant.TurnOrder == turnOrder);
    }
}
