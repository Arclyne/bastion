using System;

namespace Bastion.Domain.Accounts;

public static class AgePolicy
{
    public const int MinimumAge = 8;
    public const int AgeLimit = 120;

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
