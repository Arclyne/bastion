using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class ModeTileViewModel : ViewModel
{
    private const int NoMatches = 0;
    private const int OneMatch = 1;
    private const double FullPercentage = 100;

    public ModeTileViewModel(RankingGameMode gameMode, string titleKey)
    {
        ArgumentNullException.ThrowIfNull(titleKey);

        GameMode = gameMode;
        TitleKey = titleKey;
        EloText = string.Empty;
        SummaryText = string.Empty;
    }

    public RankingGameMode GameMode { get; }

    public string TitleKey { get; }

    public bool IsShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string EloText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string SummaryText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public void Show(ModeRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        EloText = record.EloRating.ToString(CultureInfo.CurrentCulture);
        SummaryText = DescribeMatches(record.Matches);
        IsShown = true;
    }

    public void Hide()
    {
        IsShown = false;
    }

    private static string DescribeMatches(MatchTally matches)
    {
        if (matches.Played == NoMatches)
        {
            return Strings.PlayerCardNoMatches;
        }

        double playedMatches = matches.Played;
        double winShare = matches.Won / playedMatches;
        double winPercentage = Math.Round(winShare * FullPercentage, MidpointRounding.AwayFromZero);
        if (matches.Played == OneMatch)
        {
            return string.Format(CultureInfo.CurrentCulture, Strings.PlayerCardOneMatchSummaryFormat, winPercentage);
        }

        return string.Format(
            CultureInfo.CurrentCulture,
            Strings.PlayerCardMatchSummaryFormat,
            matches.Played,
            winPercentage);
    }
}
