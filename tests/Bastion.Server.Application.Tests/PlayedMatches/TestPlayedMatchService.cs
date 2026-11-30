using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.PlayedMatches;
using Bastion.Server.Application.Sessions;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.PlayedMatches;

public sealed class TestPlayedMatchService
{
    private const string ClosedSessionToken = "closed-session-token";
    private const string GuestToken = "guest-token";
    private const int OwnAccountId = 7;
    private const int RivalAccountId = 9;
    private const string OwnNickname = "luis_quo";
    private const string OwnFriendCode = "LUQ8T2";
    private const string RivalNickname = "mar_rt";
    private const string RivalFriendCode = "MRT4KQ";
    private const byte ClockMinutes = 5;
    private const short StartingElo = 1000;
    private const int FirstPageIndex = 0;
    private const int SecondPageIndex = 1;
    private const int TwentyOneMatches = 21;
    private const int ThreePages = 3;
    private const int OnePage = 1;

    private static readonly DateTime _now = new DateTime(2026, 11, 29, 22, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _startedAt = new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);

    private readonly FakeUnitOfWork _unitOfWork = new FakeUnitOfWork();
    private readonly FakeSessionVerifier _sessionVerifier = new FakeSessionVerifier();
    private readonly PlayedMatchService _playedMatchService;
    private readonly GameMode _classicMode = GameModeSampleFactory.CreateClassic();
    private readonly GameMode _quickMode = GameModeSampleFactory.CreateQuick();

    public TestPlayedMatchService()
    {
        _playedMatchService = new PlayedMatchService(_unitOfWork, _sessionVerifier);
        _unitOfWork.GameModeRepository.GameModes.Add(_classicMode);
        _unitOfWork.GameModeRepository.GameModes.Add(_quickMode);
        var player = new PlayerIdentity(OwnAccountId, OwnNickname, OwnFriendCode);
        _sessionVerifier.Add(FakeSessionTokenGenerator.Token, player);
    }

    [Fact]
    public void ListPlayedMatches_AnyGameMode_FiltersNoGameMode()
    {
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Empty(_unitOfWork.PlayedMatchRepository.LastFilter.GameModeIds);
    }

    [Fact]
    public void ListPlayedMatches_QuickGameMode_FiltersByItsId()
    {
        var selection = new PlayedMatchSelection([GameModeCode.Quick], [], FirstPageIndex);

        _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        byte[] expectedGameModeIds = [_quickMode.GameModeId];
        Assert.Equal(expectedGameModeIds, _unitOfWork.PlayedMatchRepository.LastFilter.GameModeIds);
    }

    [Fact]
    public void ListPlayedMatches_EndReasons_FiltersByThem()
    {
        MatchEndReason[] endReasons = [MatchEndReason.Abandonment, MatchEndReason.Resignation];
        var selection = new PlayedMatchSelection([], endReasons, FirstPageIndex);

        _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(endReasons, _unitOfWork.PlayedMatchRepository.LastFilter.EndReasons);
    }

    [Fact]
    public void ListPlayedMatches_OwnSession_FiltersByOwnAccount()
    {
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(OwnAccountId, _unitOfWork.PlayedMatchRepository.LastFilter.AccountId);
    }

    [Fact]
    public void ListPlayedMatches_GameModeNotInDatabase_ReturnsNoEntries()
    {
        AddPlayedMatch(_classicMode);
        var selection = new PlayedMatchSelection([GameModeCode.FourPlayers], [], FirstPageIndex);

        PlayedMatchPage page = _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Empty(page.Entries);
    }

    [Fact]
    public void ListPlayedMatches_TwentyOneMatches_CountsThreePages()
    {
        _unitOfWork.PlayedMatchRepository.FinishedCount = TwentyOneMatches;
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        PlayedMatchPage page = _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(ThreePages, page.PageCount);
    }

    [Fact]
    public void ListPlayedMatches_NoMatches_CountsOnePage()
    {
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        PlayedMatchPage page = _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(OnePage, page.PageCount);
    }

    [Fact]
    public void ListPlayedMatches_SecondPage_SkipsTheFirstPage()
    {
        var selection = new PlayedMatchSelection([], [], SecondPageIndex);

        _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(PlayedMatchService.PageSize, _unitOfWork.PlayedMatchRepository.LastSkippedCount);
    }

    [Fact]
    public void ListPlayedMatches_PlayedMatch_TagsItsGameMode()
    {
        AddPlayedMatch(_quickMode);
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        PlayedMatchPage page = _playedMatchService.ListPlayedMatches(FakeSessionTokenGenerator.Token, selection, _now);

        Assert.Equal(GameModeCode.Quick, page.Entries[FirstPageIndex].GameModeCode);
    }

    [Fact]
    public void ListPlayedMatches_ClosedSession_ThrowsInvalidSessionException()
    {
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);
        Action listPlayedMatches = () => _playedMatchService.ListPlayedMatches(
            ClosedSessionToken,
            selection,
            _now);

        Assert.Throws<InvalidSessionException>(listPlayedMatches);
    }

    [Fact]
    public void ListPlayedMatches_GuestSession_ThrowsGuestAccountException()
    {
        _sessionVerifier.AddGuest(GuestToken);
        var selection = new PlayedMatchSelection([], [], FirstPageIndex);

        Action listPlayedMatches = () => _playedMatchService.ListPlayedMatches(
            GuestToken,
            selection,
            _now);

        Assert.Throws<GuestAccountException>(listPlayedMatches);
    }

    private void AddPlayedMatch(GameMode gameMode)
    {
        var format = new MatchFormat(gameMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new MatchEntrant(OwnAccountId, StartingElo),
            new MatchEntrant(RivalAccountId, StartingElo),
        ];
        var match = Match.StartPrivate(format, entrants, _startedAt);
        Participation ownParticipation = match.GetParticipation(OwnAccountId);
        var rival = new PlayerIdentity(RivalAccountId, RivalNickname, RivalFriendCode);
        var playedMatch = new PlayedMatch(match, ownParticipation, [rival]);
        _unitOfWork.PlayedMatchRepository.PlayedMatches.Add(playedMatch);
    }
}
