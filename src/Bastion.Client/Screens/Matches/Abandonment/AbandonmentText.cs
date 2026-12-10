using System;
using System.Globalization;
using System.Linq;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matches;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Domain.Matches;

namespace Bastion.Client.Screens.Matches.Abandonment;

public static class AbandonmentText
{
    private const int NoActivePlayers = 0;

    public static string DescribePendingConsequence(JoinedMatch joinedMatch)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);

        if (joinedMatch.FoundMatch.Participants.Count != Match.TwoPlayerCount)
        {
            return Strings.MatchAbandonConfirmPending;
        }

        return DescribeDuelConsequence(joinedMatch);
    }

    public static string DescribeConsequence(JoinedMatch joinedMatch, PreviewedAbandonment preview)
    {
        ArgumentNullException.ThrowIfNull(joinedMatch);
        ArgumentNullException.ThrowIfNull(preview);

        if (preview.Placement is null)
        {
            return DescribeDuelConsequence(joinedMatch);
        }

        if (preview.ActivePlayerCount == NoActivePlayers)
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.MatchAbandonConfirmGroupEndFormat, PlacementText.Show(preview.Placement.Value));
        }

        return string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchAbandonConfirmGroupFormat,
            PlacementText.Show(preview.Placement.Value),
            preview.ActivePlayerCount);
    }

    public static string FormatEloChange(short initialElo, short finalElo)
    {
        if (finalElo == initialElo)
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.MatchAbandonEloSameFormat, initialElo);
        }

        bool isLoss = finalElo < initialElo;
        string format = isLoss ? Strings.MatchAbandonEloLossFormat : Strings.MatchAbandonEloGainFormat;
        int eloDifference = Math.Abs(finalElo - initialElo);
        return string.Format(CultureInfo.CurrentCulture, format, eloDifference, initialElo, finalElo);
    }

    private static string DescribeDuelConsequence(JoinedMatch joinedMatch)
    {
        FoundMatchParticipant? rival = joinedMatch.FoundMatch.Participants.FirstOrDefault(
            participant => !joinedMatch.IsOwnParticipant(participant));
        string rivalNickname = rival is null ? string.Empty : rival.Nickname;
        string rivalName = PlayerNameText.Show(rivalNickname);
        return string.Format(CultureInfo.CurrentCulture, Strings.MatchAbandonConfirmDuelFormat, rivalName);
    }
}
