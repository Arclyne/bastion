using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Domain.Profiles;
using Bastion.Domain.Statistics;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Leaderboard;

public sealed class LeaderboardRowViewModel : ViewModel
{
    private const int LastHighlightedPosition = 3;
    private const int OneMissingMatch = 1;

    public LeaderboardRowViewModel(RankingEntry entry, string ownNickname)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(ownNickname);

        Nickname = entry.Player.Nickname;
        Avatar = entry.Avatar;
        PhotoBytes = [];
        IsQualified = HasPosition(entry);
        IsTopThree = IsQualified && entry.Position <= LastHighlightedPosition;
        IsOwn = string.Equals(Nickname, ownNickname, StringComparison.Ordinal);
        PositionText = DescribePosition(entry);
        EloText = DescribeElo(entry);
        DetailText = DescribeDetail(entry);
        HasDetail = DetailText.Length > 0;
    }

    private LeaderboardRowViewModel(string ownNickname)
    {
        Nickname = ownNickname;
        Avatar = new PlayerAvatar(ProfilePolicy.FirstIconId, string.Empty);
        PhotoBytes = [];
        IsOwn = true;
        PositionText = Strings.LeaderboardNoValue;
        EloText = Strings.LeaderboardNoValue;
        DetailText = string.Empty;
    }

    public string Nickname { get; }

    public PlayerAvatar Avatar { get; }

    public byte[] PhotoBytes
    {
        get => Get<byte[]>();
        private set => Set(value);
    }

    public bool IsQualified { get; }

    public bool IsTopThree { get; }

    public bool IsOwn { get; }

    public string PositionText { get; }

    public string EloText { get; }

    public string DetailText { get; }

    public bool HasDetail { get; }

    public static LeaderboardRowViewModel CreatePending(string ownNickname)
    {
        ArgumentNullException.ThrowIfNull(ownNickname);

        return new LeaderboardRowViewModel(ownNickname);
    }

    public void ShowPhoto(byte[] photo)
    {
        ArgumentNullException.ThrowIfNull(photo);

        PhotoBytes = photo;
    }

    private static bool HasPosition(RankingEntry entry)
    {
        return entry.Position != RankingEntry.NoPosition;
    }

    private static string DescribePosition(RankingEntry entry)
    {
        if (!HasPosition(entry))
        {
            return Strings.LeaderboardNoValue;
        }

        int position = entry.Position;
        return position.ToString(CultureInfo.CurrentCulture);
    }

    private static string DescribeElo(RankingEntry entry)
    {
        if (!HasPosition(entry))
        {
            return Strings.LeaderboardNoValue;
        }

        short eloRating = entry.EloSummary.EloRating;
        return eloRating.ToString(CultureInfo.CurrentCulture);
    }

    private static string DescribeDetail(RankingEntry entry)
    {
        if (HasPosition(entry))
        {
            return string.Empty;
        }

        int missingMatches = RankingPolicy.CountMissingMatches(entry.EloSummary.MatchesPlayed);
        if (missingMatches == OneMissingMatch)
        {
            return Strings.LeaderboardUnqualifiedOneMatch;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.LeaderboardUnqualifiedFormat, missingMatches);
    }
}
