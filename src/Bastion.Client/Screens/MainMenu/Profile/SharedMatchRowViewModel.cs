using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Screens.MainMenu.History;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class SharedMatchRowViewModel : ViewModel
{
    private const string EndDateFormat = "d MMM yyyy";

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

    public void Show(SharedMatch match, string shownNickname)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(shownNickname);

        ResultText = DescribeResult(match.Result, shownNickname);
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

    private static string DescribeResult(SharedMatchResult result, string shownNickname)
    {
        switch (result)
        {
            case SharedMatchResult.ViewerWon:
                return Strings.PlayerCardSharedMatchViewerWon;
            case SharedMatchResult.ShownPlayerWon:
                string shownName = PlayerNameText.Show(shownNickname);
                return string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.PlayerCardSharedMatchShownWonFormat,
                    shownName);
            case SharedMatchResult.Draw:
                return Strings.PlayerCardSharedMatchDraw;
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result, "Unsupported shared match result.");
        }
    }
}
