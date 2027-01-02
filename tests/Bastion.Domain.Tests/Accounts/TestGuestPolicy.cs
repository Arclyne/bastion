using System;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestGuestPolicy
{
    private const int GuestNumber = 4821;
    private const string GuestNickname = "Guest#4821";
    private const int ZeroGuestNumber = 0;
    private const int MinutesSinceOldestEntry = 10;
    private const int HalfMinuteSeconds = 30;
    private const int MinutesLeftAfterTen = 50;
    private const int MinutesSinceExpiredEntry = 61;
    private const int MinutesInWindow = 60;
    private const int NoMinutesLeft = 0;

    private static readonly DateTime _now = new(2026, 11, 30, 18, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreateNickname_GuestNumber_JoinsPrefixAndNumber()
    {
        string nickname = GuestPolicy.CreateNickname(GuestNumber);

        Assert.Equal(GuestNickname, nickname);
    }

    [Fact]
    public void CreateNickname_ZeroNumber_ThrowsArgumentOutOfRange()
    {
        Action createNickname = () => GuestPolicy.CreateNickname(ZeroGuestNumber);

        Assert.Throws<ArgumentOutOfRangeException>(createNickname);
    }

    [Fact]
    public void CreateNickname_GuestNumber_IsNotARegisteredNickname()
    {
        string nickname = GuestPolicy.CreateNickname(GuestNumber);

        Assert.False(AccountPolicy.IsValidNickname(nickname));
    }

    [Fact]
    public void ReadGuestNumber_GuestNickname_ReturnsNumber()
    {
        int guestNumber = GuestPolicy.ReadGuestNumber(GuestNickname);

        Assert.Equal(GuestNumber, guestNumber);
    }

    [Theory]
    [InlineData("pedro_peon")]
    [InlineData("Guest#")]
    [InlineData("Guest#0")]
    [InlineData("Guest#-3")]
    [InlineData("Guest#x")]
    [InlineData("Guest# 7")]
    [InlineData("Guest#7a")]
    [InlineData("guest#7")]
    [InlineData("Guest#007")]
    public void ReadGuestNumber_NotGuestNickname_ReturnsNoGuestNumber(string nickname)
    {
        int guestNumber = GuestPolicy.ReadGuestNumber(nickname);

        Assert.Equal(GuestPolicy.NoGuestNumber, guestNumber);
    }

    [Theory]
    [InlineData(GuestNickname, true)]
    [InlineData("pedro_peon", false)]
    public void IsGuestNickname_Nickname_TellsWhetherItIsReserved(string nickname, bool isExpectedGuest)
    {
        bool isGuestNickname = GuestPolicy.IsGuestNickname(nickname);

        Assert.Equal(isExpectedGuest, isGuestNickname);
    }

    [Fact]
    public void GetRemainingWaitMinutes_OldestEntryInsideWindow_ReturnsMinutesUntilItLeaves()
    {
        DateTime oldestEntryAt = _now.AddMinutes(-MinutesSinceOldestEntry);

        int remainingMinutes = GuestPolicy.GetRemainingWaitMinutes(oldestEntryAt, _now);

        Assert.Equal(MinutesLeftAfterTen, remainingMinutes);
    }

    [Fact]
    public void GetRemainingWaitMinutes_PartialMinuteLeft_RoundsUp()
    {
        DateTime oldestEntryAt = _now.AddMinutes(-MinutesSinceOldestEntry).AddSeconds(-HalfMinuteSeconds);

        int remainingMinutes = GuestPolicy.GetRemainingWaitMinutes(oldestEntryAt, _now);

        Assert.Equal(MinutesLeftAfterTen, remainingMinutes);
    }

    [Fact]
    public void GetRemainingWaitMinutes_OldestEntryOutsideWindow_ReturnsZero()
    {
        DateTime oldestEntryAt = _now.AddMinutes(-MinutesSinceExpiredEntry);

        int remainingMinutes = GuestPolicy.GetRemainingWaitMinutes(oldestEntryAt, _now);

        Assert.Equal(NoMinutesLeft, remainingMinutes);
    }

    [Fact]
    public void GetRemainingWaitMinutes_OldestEntryExactlyOneWindowAgo_ReturnsZero()
    {
        DateTime oldestEntryAt = _now.AddMinutes(-MinutesInWindow);

        int remainingMinutes = GuestPolicy.GetRemainingWaitMinutes(oldestEntryAt, _now);

        Assert.Equal(NoMinutesLeft, remainingMinutes);
    }
}
