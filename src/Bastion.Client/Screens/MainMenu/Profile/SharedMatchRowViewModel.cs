using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Client.Screens.MainMenu.History;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class SharedMatchRowViewModel : ViewModel
{
    private const string EndDateFormat = "d MMM yyyy";
    private const string UnsupportedResultMessage = "Unsupported shared match result.";

    public SharedMatchRowViewModel()
    {
        ResultText = string.Empty;
        DetailText = string.Empty;
    }

    public bool IsShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string ResultText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DetailText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public void Show(SharedMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);

        ResultText = DescribeResult(match);
        string modeName = HistoryText.DescribeMode(match.GameMode);
        string endName = HistoryText.DescribeEnd(match.EndReason);
        DateTime localEndedAt = match.EndedAt.ToLocalTime();
        string endDate = localEndedAt.ToString(EndDateFormat, CultureInfo.CurrentCulture);
        DetailText = string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardSharedMatchDetailFormat,
            modeName,
            endName,
            endDate);
        IsShown = true;
    }

    public void Hide()
    {
        IsShown = false;
        ResultText = string.Empty;
        DetailText = string.Empty;
    }

    private static string DescribeResult(SharedMatch match)
    {
        return match.GameMode == RankingGameMode.FourPlayers
            ? DescribePlacement(match.Result)
            : DescribeWinner(match.Result);
    }

    private static string DescribeWinner(SharedMatchResult result)
    {
        return result switch
        {
            SharedMatchResult.ViewerWon => Strings.PlayerCardSharedMatchViewerWon,
            SharedMatchResult.ShownPlayerWon => Strings.PlayerCardSharedMatchViewerLost,
            SharedMatchResult.Draw => Strings.PlayerCardSharedMatchDraw,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, UnsupportedResultMessage),
        };
    }

    private static string DescribePlacement(SharedMatchResult result)
    {
        return result switch
        {
            SharedMatchResult.ViewerWon => Strings.PlayerCardSharedMatchPlacedHigher,
            SharedMatchResult.ShownPlayerWon => Strings.PlayerCardSharedMatchPlacedLower,
            SharedMatchResult.Draw => Strings.PlayerCardSharedMatchDraw,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, UnsupportedResultMessage),
        };
    }
}
