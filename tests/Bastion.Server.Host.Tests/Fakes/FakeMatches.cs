using System;
using System.Collections.Generic;
using System.Reflection;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches.Connection;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeMatches
{
    private const int FirstAccountId = 1;
    private const int SecondAccountId = 2;
    private const byte NoClock = 0;

    public static void AssignMatchId(Match match, int matchId)
    {
        ArgumentNullException.ThrowIfNull(match);

        PropertyInfo? idProperty = typeof(Match).GetProperty(nameof(Match.MatchId));
        idProperty?.SetValue(match, matchId);
    }

    public static MatchSnapshot CreateEmptySnapshot()
    {
        var format = new MatchFormat(FakeGameModes.CreateClassic(), NoClock);
        MatchEntrant[] entrants = [new(FirstAccountId, EloRating: null), new(SecondAccountId, EloRating: null)];
        var match = Match.StartPrivate(format, entrants, DateTime.MinValue);
        return new MatchSnapshot
        {
            Match = match,
            BoardSize = FakeGameModes.ClassicBoardSize,
            NicknamesByAccountId = new Dictionary<int, string>(),
            TakenAt = DateTime.MinValue,
            RequestingAccountId = FirstAccountId,
        };
    }
}
