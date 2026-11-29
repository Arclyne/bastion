using System;
using Bastion.Domain.GameModes;
using Bastion.Domain.Matches;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Tests.GameModes;

namespace Bastion.Server.Application.Tests.Matches;

public static class PendingMatchClosureSampleFactory
{
    public const int LeaverAccountId = 12;

    private const int WinnerAccountId = 13;
    private const short StartingElo = 1000;
    private const byte ClockMinutes = 5;
    private const string IncidentId = "incident";

    private static readonly DateTime _startedAt = new DateTime(2026, 11, 29, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _endedAt = new DateTime(2026, 11, 29, 18, 7, 0, DateTimeKind.Utc);

    public static PendingMatchClosure CreateAbandoned(DateTime nextAttemptAt)
    {
        GameMode classicMode = GameModeSampleFactory.CreateClassic();
        var format = new MatchFormat(classicMode, ClockMinutes);
        MatchEntrant[] entrants =
        [
            new MatchEntrant(LeaverAccountId, StartingElo),
            new MatchEntrant(WinnerAccountId, StartingElo),
        ];
        var match = Match.StartRanked(format, entrants, _startedAt);
        match.Abandon(LeaverAccountId, _endedAt);
        return new PendingMatchClosure
        {
            Ending = new MatchEnding
            {
                FinishedMatch = match,
                ClosureKind = MatchClosureKind.WithoutMove,
                DecidingAccountId = LeaverAccountId,
            },
            IncidentId = IncidentId,
            FailedAttemptCount = MatchClosurePolicy.FirstFailedAttemptCount,
            NextAttemptAt = nextAttemptAt,
        };
    }
}
