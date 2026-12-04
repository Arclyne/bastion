using System;

namespace Bastion.Domain.Moderation;

public static class StrikePolicy
{
    public const int FirstStrike = 1;
    public const int SecondStrike = 2;

    private static readonly TimeSpan _firstStrikeDuration = TimeSpan.FromHours(24);
    private static readonly TimeSpan _secondStrikeDuration = TimeSpan.FromDays(7);

    public static int GetStrikeNumber(int receivedSanctionCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(receivedSanctionCount);

        return receivedSanctionCount + 1;
    }

    public static SanctionScope GetScope(int strikeNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(strikeNumber, FirstStrike);

        return strikeNumber == FirstStrike ? SanctionScope.Chat : SanctionScope.Account;
    }

    public static bool IsPermanent(int strikeNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(strikeNumber, FirstStrike);

        return strikeNumber > SecondStrike;
    }

    public static TimeSpan GetDuration(int strikeNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(strikeNumber, FirstStrike);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(strikeNumber, SecondStrike);

        return strikeNumber == FirstStrike ? _firstStrikeDuration : _secondStrikeDuration;
    }
}
