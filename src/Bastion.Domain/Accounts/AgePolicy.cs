using System;

namespace Bastion.Domain.Accounts;

public static class AgePolicy
{
    private const int MinimumAge = 8;
    private const int AgeLimit = 120;

    public static bool IsOldEnough(DateOnly birthDate, DateOnly today)
    {
        DateOnly minimumAgeDate = birthDate.AddYears(MinimumAge);
        return minimumAgeDate <= today;
    }

    public static bool IsUnderAgeLimit(DateOnly birthDate, DateOnly today)
    {
        DateOnly ageLimitDate = birthDate.AddYears(AgeLimit);
        return today < ageLimitDate;
    }
}
