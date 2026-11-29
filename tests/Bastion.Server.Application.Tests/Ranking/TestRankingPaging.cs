using System;
using Bastion.Server.Application.Ranking;
using Xunit;

namespace Bastion.Server.Application.Tests.Ranking;

public sealed class TestRankingPaging
{
    private const int PageSize = 10;
    private const int FirstPage = 0;
    private const int QualifiedPlayerCount = 25;
    private const int NoPageSize = 0;
    private const int NegativeQualifiedPlayerCount = -1;

    [Theory]
    [InlineData(0, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    [InlineData(25, 3)]
    public void Create_QualifiedPlayerCount_CountsPages(int qualifiedPlayerCount, int expectedPageCount)
    {
        var paging = RankingPaging.Create(qualifiedPlayerCount, FirstPage, PageSize);

        Assert.Equal(expectedPageCount, paging.PageCount);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    [InlineData(7, 2)]
    public void Create_RequestedPageIndex_KeepsPageInRange(int requestedPageIndex, int expectedPageIndex)
    {
        var paging = RankingPaging.Create(QualifiedPlayerCount, requestedPageIndex, PageSize);

        Assert.Equal(expectedPageIndex, paging.PageIndex);
    }

    [Fact]
    public void Create_ZeroPageSize_ThrowsArgumentOutOfRangeException()
    {
        Action create = () => RankingPaging.Create(QualifiedPlayerCount, FirstPage, NoPageSize);

        Assert.Throws<ArgumentOutOfRangeException>(create);
    }

    [Fact]
    public void Create_NegativeQualifiedPlayerCount_ThrowsArgumentOutOfRangeException()
    {
        Action create = () => RankingPaging.Create(NegativeQualifiedPlayerCount, FirstPage, PageSize);

        Assert.Throws<ArgumentOutOfRangeException>(create);
    }
}
