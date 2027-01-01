using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Networking.MatchHistory;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class MatchHistoryRowViewModel
{
    private const short NoChange = 0;

    public MatchHistoryRowViewModel(HistoryMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        RivalNicknames = [.. match.Lineup.Rivals.Select(rival => rival.Nickname)];
        ResultText = HistoryText.DescribeResult(match.Outcome);
        RivalsText = HistoryText.DescribeRivals(match.Lineup.Rivals);
        DetailText = HistoryText.DescribeDetail(match);
        EloText = HistoryText.DescribeElo(match.Outcome);
        IsWon = match.Outcome.Result == HistoryResult.Won;
        IsLost = match.Outcome.Result == HistoryResult.Lost;
        IsEloGained = match.Outcome.HasEloChange && match.Outcome.EloChange > NoChange;
        IsEloLost = match.Outcome.HasEloChange && match.Outcome.EloChange < NoChange;
    }

    public IReadOnlyList<string> RivalNicknames { get; }

    public string ResultText { get; }

    public string RivalsText { get; }

    public string DetailText { get; }

    public string EloText { get; }

    public bool IsWon { get; }

    public bool IsLost { get; }

    public bool IsEloGained { get; }

    public bool IsEloLost { get; }
}
