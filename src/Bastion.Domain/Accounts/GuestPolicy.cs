using System;
using System.Globalization;

namespace Bastion.Domain.Accounts;

public static class GuestPolicy
{
    public const int FirstGuestNumber = 1;
    public const int NoGuestNumber = -1;
    public const int MaximumEntriesPerAddress = 20;

    private const string NicknamePrefix = "Guest#";
    private const int EntryWindowMinutes = 60;
    private const int NoWaitMinutes = 0;

    public static TimeSpan EntryWindow { get; } = TimeSpan.FromMinutes(EntryWindowMinutes);

    public static string CreateNickname(int guestNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(guestNumber, FirstGuestNumber);

        string number = guestNumber.ToString(CultureInfo.InvariantCulture);
        string nickname = NicknamePrefix + number;
        return nickname;
    }

    public static int ReadGuestNumber(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (!nickname.StartsWith(NicknamePrefix, StringComparison.Ordinal))
        {
            return NoGuestNumber;
        }

        string digits = nickname[NicknamePrefix.Length..];
        bool isNumber = int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int guestNumber);
        if (!isNumber || guestNumber < FirstGuestNumber)
        {
            return NoGuestNumber;
        }

        bool isCreatedNickname = CreateNickname(guestNumber) == nickname;
        if (!isCreatedNickname)
        {
            return NoGuestNumber;
        }

        return guestNumber;
    }

    public static bool IsGuestNickname(string nickname)
    {
        int guestNumber = ReadGuestNumber(nickname);
        return guestNumber != NoGuestNumber;
    }

    public static int GetRemainingWaitMinutes(DateTime oldestEntryAt, DateTime now)
    {
        DateTime nextEntryAt = oldestEntryAt + EntryWindow;
        TimeSpan remainingWait = nextEntryAt - now;
        double roundedUpMinutes = Math.Ceiling(remainingWait.TotalMinutes);
        int remainingMinutes = (int)roundedUpMinutes;
        return Math.Max(remainingMinutes, NoWaitMinutes);
    }
}
