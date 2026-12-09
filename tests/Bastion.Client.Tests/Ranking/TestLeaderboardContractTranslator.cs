using System;
using System.Collections.Generic;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Ranking;
using Bastion.Contracts.Leaderboards;
using Xunit;

namespace Bastion.Client.Tests.Ranking;

public sealed class TestLeaderboardContractTranslator
{
    private const string Nickname = "marta_muros";
    private const string FriendCode = "MA3R7T";
    private const int SecondPage = 1;
    private const int ThirdPage = 2;
    private const int TwoPages = 2;
    private const int NoPages = 0;
    private const int NegativePageIndex = -1;
    private const int QualifiedPlayerCount = 12;
    private const int NegativeQualifiedPlayerCount = -1;
    private const int ThirdPosition = 3;
    private const short EloRating = 1036;
    private const int MatchesPlayed = 7;
    private const int OneEntry = 1;
    private const string SearchText = "mar";
    private const byte KnightIcon = 4;
    private const string PhotoId = "photo-7f3a";
    private const LeaderboardGameMode UnknownGameMode = (LeaderboardGameMode)99;

    private static readonly RankingPaging _secondOfTwoPages = new(SecondPage, TwoPages);

    private static readonly EloSummary _eloSummary = new(EloRating, MatchesPlayed);

    [Theory]
    [InlineData(RankingGameMode.Classic, LeaderboardGameMode.Classic)]
    [InlineData(RankingGameMode.FourPlayers, LeaderboardGameMode.FourPlayers)]
    [InlineData(RankingGameMode.Quick, LeaderboardGameMode.Quick)]
    public void ToLeaderboardSelection_AnyGameMode_MapsSameGameMode(
        RankingGameMode gameMode,
        LeaderboardGameMode expected)
    {
        var selection = new RankingSelection(gameMode, RankingScope.Global, SecondPage);

        var leaderboardSelection = LeaderboardContractTranslator.ToLeaderboardSelection(selection);

        Assert.Equal(expected, leaderboardSelection.GameMode);
    }

    [Theory]
    [InlineData(RankingScope.Global, LeaderboardScope.Global)]
    [InlineData(RankingScope.Friends, LeaderboardScope.Friends)]
    public void ToLeaderboardSelection_AnyScope_MapsSameScope(RankingScope scope, LeaderboardScope expected)
    {
        var selection = new RankingSelection(RankingGameMode.Classic, scope, SecondPage);

        var leaderboardSelection = LeaderboardContractTranslator.ToLeaderboardSelection(selection);

        Assert.Equal(expected, leaderboardSelection.Scope);
    }

    [Fact]
    public void ToLeaderboardSelection_AnyPage_KeepsPageIndex()
    {
        var selection = new RankingSelection(RankingGameMode.Classic, RankingScope.Global, SecondPage);

        var leaderboardSelection = LeaderboardContractTranslator.ToLeaderboardSelection(selection);

        Assert.Equal(SecondPage, leaderboardSelection.PageIndex);
    }

    [Theory]
    [InlineData(RankingGameMode.Classic, LeaderboardGameMode.Classic)]
    [InlineData(RankingGameMode.FourPlayers, LeaderboardGameMode.FourPlayers)]
    [InlineData(RankingGameMode.Quick, LeaderboardGameMode.Quick)]
    public void ToLeaderboardSearchTerm_AnyGameMode_MapsSameGameMode(
        RankingGameMode gameMode,
        LeaderboardGameMode expected)
    {
        var searchTerm = new RankingSearchTerm(gameMode, SearchText);

        var leaderboardSearchTerm = LeaderboardContractTranslator.ToLeaderboardSearchTerm(searchTerm);

        Assert.Equal(expected, leaderboardSearchTerm.GameMode);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ToLeaderboardSearchTerm_EnglishOrSpanishText_KeepsSameText(string text)
    {
        var searchTerm = new RankingSearchTerm(RankingGameMode.Classic, text);

        var leaderboardSearchTerm = LeaderboardContractTranslator.ToLeaderboardSearchTerm(searchTerm);

        Assert.Equal(text, leaderboardSearchTerm.Text);
    }

    [Fact]
    public void ToRankingPage_ValidPage_MapsPaging()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);

        var rankingPage = LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Equal(_secondOfTwoPages, rankingPage.Paging);
    }

    [Fact]
    public void ToRankingPage_UnqualifiedOwnEntry_KeepsNoPosition()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, LeaderboardEntry.NoPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);

        var rankingPage = LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Equal(RankingEntry.NoPosition, rankingPage.OwnEntry.Position);
    }

    [Theory]
    [InlineData("rival_one")]
    [InlineData("peón_ñandú")]
    public void ToRankingPage_EnglishOrSpanishNickname_KeepsSameNickname(string nickname)
    {
        LeaderboardEntry ownEntry = CreateEntry(nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);

        var rankingPage = LeaderboardContractTranslator.ToRankingPage(page);

        RankingEntry first = rankingPage.Entries[0];
        Assert.Equal(nickname, first.Player.Nickname);
    }

    [Fact]
    public void ToRankingPage_NullEntries_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);
        page.Entries = null;
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingPage_NullOwnEntry_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);
        page.OwnEntry = null;
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingPage_PageIndexAtPageCount_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, ThirdPage, TwoPages);
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingPage_NegativePageIndex_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, NegativePageIndex, TwoPages);
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingPage_NoPages_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, NoPages);
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingPage_NegativeQualifiedPlayerCount_ThrowsServerErrorException()
    {
        LeaderboardEntry ownEntry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardPage page = CreatePage(ownEntry, SecondPage, TwoPages);
        page.QualifiedPlayerCount = NegativeQualifiedPlayerCount;
        Action translate = () => LeaderboardContractTranslator.ToRankingPage(page);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingEntries_NullEntries_ThrowsServerErrorException()
    {
        Action translate = () => LeaderboardContractTranslator.ToRankingEntries(entries: null);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingEntries_NullEntry_ThrowsServerErrorException()
    {
        var leaderboardEntries = new LeaderboardEntry[OneEntry];
        Action translate = () => LeaderboardContractTranslator.ToRankingEntries(leaderboardEntries);

        Assert.Throws<ServerErrorException>(translate);
    }

    [Fact]
    public void ToRankingEntries_AnyEntry_MapsEloSummary()
    {
        LeaderboardEntry entry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardEntry[] leaderboardEntries = [entry];

        IReadOnlyList<RankingEntry> entries = LeaderboardContractTranslator.ToRankingEntries(leaderboardEntries);

        RankingEntry first = entries[0];
        Assert.Equal(_eloSummary, first.EloSummary);
    }

    [Fact]
    public void ToRankingEntries_AnyEntry_MapsAvatar()
    {
        LeaderboardEntry entry = CreateEntry(Nickname, ThirdPosition);
        entry.IconId = KnightIcon;
        entry.PhotoId = PhotoId;
        LeaderboardEntry[] leaderboardEntries = [entry];

        IReadOnlyList<RankingEntry> entries = LeaderboardContractTranslator.ToRankingEntries(leaderboardEntries);

        Assert.Equal(new PlayerAvatar(KnightIcon, PhotoId), entries[0].Avatar);
    }

    [Fact]
    public void ToRankingEntries_EntryWithoutPhoto_HasEmptyPhoto()
    {
        LeaderboardEntry entry = CreateEntry(Nickname, ThirdPosition);
        LeaderboardEntry[] leaderboardEntries = [entry];

        IReadOnlyList<RankingEntry> entries = LeaderboardContractTranslator.ToRankingEntries(leaderboardEntries);

        Assert.Equal(string.Empty, entries[0].Avatar.PhotoId);
    }

    [Theory]
    [InlineData(LeaderboardGameMode.Classic, RankingGameMode.Classic)]
    [InlineData(LeaderboardGameMode.FourPlayers, RankingGameMode.FourPlayers)]
    [InlineData(LeaderboardGameMode.Quick, RankingGameMode.Quick)]
    public void ToRankingGameMode_AnyGameMode_MapsSameGameMode(LeaderboardGameMode gameMode, RankingGameMode expected)
    {
        var rankingGameMode = LeaderboardContractTranslator.ToRankingGameMode(gameMode);

        Assert.Equal(expected, rankingGameMode);
    }

    [Fact]
    public void ToRankingGameMode_UnknownGameMode_ThrowsArgumentOutOfRange()
    {
        Action translate = () => LeaderboardContractTranslator.ToRankingGameMode(UnknownGameMode);

        Assert.Throws<ArgumentOutOfRangeException>(translate);
    }

    private static LeaderboardEntry CreateEntry(string nickname, int position)
    {
        return new LeaderboardEntry
        {
            Nickname = nickname,
            FriendCode = FriendCode,
            Position = position,
            EloRating = EloRating,
            MatchesPlayed = MatchesPlayed,
        };
    }

    private static LeaderboardPage CreatePage(LeaderboardEntry ownEntry, int pageIndex, int pageCount)
    {
        LeaderboardEntry[] entries = [ownEntry];
        return new LeaderboardPage
        {
            Entries = entries,
            PageIndex = pageIndex,
            PageCount = pageCount,
            QualifiedPlayerCount = QualifiedPlayerCount,
            OwnEntry = ownEntry,
        };
    }
}
