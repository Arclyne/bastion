using System;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.MatchHistory;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class MatchHistoryRowViewModel
{
    private const short NoChange = 0;

    public MatchHistoryRowViewModel(HistoryMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        ResultText = HistoryText.DescribeResult(match.Outcome);
        RivalsText = HistoryText.DescribeRivals(match.Lineup.Rivals);
        DetailText = HistoryText.DescribeDetail(match);
        EloText = HistoryText.DescribeElo(match);
        IsWon = match.Outcome.Result == StandingResult.Won;
        IsLost = match.Outcome.Result == StandingResult.Lost;
        IsEloGained = match.Lineup.IsRanked && match.Outcome.EloChange > NoChange;
        IsEloLost = match.Lineup.IsRanked && match.Outcome.EloChange < NoChange;
    }

    public string ResultText { get; }

    public string RivalsText { get; }

    public string DetailText { get; }

    public string EloText { get; }

    public bool IsWon { get; }

    public bool IsLost { get; }

    public bool IsEloGained { get; }

    public bool IsEloLost { get; }
}
