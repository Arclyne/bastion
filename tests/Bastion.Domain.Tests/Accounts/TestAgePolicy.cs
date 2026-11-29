using System;
using Bastion.Domain.Accounts;
using Xunit;

namespace Bastion.Domain.Tests.Accounts;

public sealed class TestAgePolicy
{
    private static readonly DateOnly _birthDate = new DateOnly(2018, 11, 23);
    private static readonly DateOnly _eighthBirthday = new DateOnly(2026, 11, 23);
    private static readonly DateOnly _dayBeforeEighthBirthday = new DateOnly(2026, 11, 22);
    private static readonly DateOnly _today = new DateOnly(2026, 11, 27);
    private static readonly DateOnly _birthDateTurning120Today = new DateOnly(1906, 11, 27);
    private static readonly DateOnly _birthDateTurning120Tomorrow = new DateOnly(1906, 11, 28);

    [Fact]
    public void IsOldEnough_EighthBirthday_ReturnsTrue()
    {
        bool isOldEnough = AgePolicy.IsOldEnough(_birthDate, _eighthBirthday);

        Assert.True(isOldEnough);
    }

    [Fact]
    public void IsOldEnough_DayBeforeEighthBirthday_ReturnsFalse()
    {
        bool isOldEnough = AgePolicy.IsOldEnough(_birthDate, _dayBeforeEighthBirthday);

        Assert.False(isOldEnough);
    }

    [Fact]
    public void IsUnderAgeLimit_DayBefore120thBirthday_ReturnsTrue()
    {
        bool isUnderAgeLimit = AgePolicy.IsUnderAgeLimit(_birthDateTurning120Tomorrow, _today);

        Assert.True(isUnderAgeLimit);
    }

    [Fact]
    public void IsUnderAgeLimit_120thBirthday_ReturnsFalse()
    {
        bool isUnderAgeLimit = AgePolicy.IsUnderAgeLimit(_birthDateTurning120Today, _today);

        Assert.False(isUnderAgeLimit);
    }
}
