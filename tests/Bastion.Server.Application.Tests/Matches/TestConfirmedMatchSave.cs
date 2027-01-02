using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Tests.Fakes;
using Bastion.Server.Application.Tests.GameModes;
using Xunit;

namespace Bastion.Server.Application.Tests.Matches;

public sealed class TestConfirmedMatchSave
{
    private const int MatchId = 61;
    private const int LeaverAccountId = 12;
    private const int RivalAccountId = 13;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;

    private static readonly DateTime _startedAt = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _leftAt = new(2027, 1, 1, 18, 3, 0, DateTimeKind.Utc);

    private readonly FakeMatchRepository _matchRepository = new();
    private readonly MatchRepositoryException _failure = new();
    private readonly ConfirmedMatchSave _confirmedSave;

    public TestConfirmedMatchSave()
    {
        _confirmedSave = new ConfirmedMatchSave(_matchRepository);
    }

    [Fact]
    public void Run_Confirmed_DoesNotReadTheMatchAgain()
    {
        _matchRepository.MatchReadFailure = new MatchRepositoryException();
        Action save = () => _confirmedSave.Run(MatchId, SaveWithoutFailing, IsFinished);

        Exception? failure = Record.Exception(save);

        Assert.Null(failure);
    }

    [Fact]
    public void Run_UnconfirmedButStored_ThrowsNothing()
    {
        StoreMatch().Abandon(LeaverAccountId, _leftAt);
        Action save = () => _confirmedSave.Run(MatchId, FailToSave, IsFinished);

        Exception? failure = Record.Exception(save);

        Assert.Null(failure);
    }

    [Fact]
    public void Run_UnconfirmedAndNotStored_ThrowsTheSameFailure()
    {
        StoreMatch();
        Action save = () => _confirmedSave.Run(MatchId, FailToSave, IsFinished);

        Exception? failure = Record.Exception(save);

        Assert.Same(_failure, failure);
    }

    [Fact]
    public void Run_UnconfirmedAndMatchMissing_ThrowsTheSameFailure()
    {
        Action save = () => _confirmedSave.Run(MatchId, FailToSave, IsFinished);

        Exception? failure = Record.Exception(save);

        Assert.Same(_failure, failure);
    }

    [Fact]
    public void Run_DatabaseStillDown_ThrowsMatchRepositoryException()
    {
        _matchRepository.MatchReadFailure = new MatchRepositoryException();

        Action save = () => _confirmedSave.Run(MatchId, FailToSave, IsFinished);

        Assert.Throws<MatchRepositoryException>(save);
    }

    private static void SaveWithoutFailing()
    {
    }

    private void FailToSave()
    {
        throw _failure;
    }

    private static bool IsFinished(Match match)
    {
        return match.IsFinished();
    }

    private Match StoreMatch()
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new(LeaverAccountId, StartingElo),
            new(RivalAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        _matchRepository.MatchesById[MatchId] = match;
        return match;
    }
}
