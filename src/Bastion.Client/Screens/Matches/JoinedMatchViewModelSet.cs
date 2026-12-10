using System;
using Bastion.Client.Screens.Matches.Abandonment;
using Bastion.Client.Screens.Matches.Connection;
using Bastion.Client.Screens.Matches.Draws;
using Bastion.Client.Screens.Reports;

namespace Bastion.Client.Screens.Matches;

public sealed record JoinedMatchViewModelSet
{
    public JoinedMatchViewModelSet(
        MatchChatViewModel chat,
        MatchAbandonmentViewModel abandonment,
        MatchPlayViewModel matchPlayViewModel,
        MatchConnectionViewModel connection,
        MatchDrawViewModel draw,
        ReportDialogViewModel reportDialog)
    {
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(abandonment);
        ArgumentNullException.ThrowIfNull(matchPlayViewModel);
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(reportDialog);

        Chat = chat;
        Abandonment = abandonment;
        MatchPlay = matchPlayViewModel;
        Connection = connection;
        Draw = draw;
        ReportDialog = reportDialog;
    }

    public MatchChatViewModel Chat { get; }

    public MatchAbandonmentViewModel Abandonment { get; }

    public MatchPlayViewModel MatchPlay { get; }

    public MatchConnectionViewModel Connection { get; }

    public MatchDrawViewModel Draw { get; }

    public ReportDialogViewModel ReportDialog { get; }
}
