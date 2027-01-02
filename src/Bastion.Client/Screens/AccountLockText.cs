using System.Globalization;
using Bastion.Client.Localization;

namespace Bastion.Client.Screens;

public static class AccountLockText
{
    private const int OneMinute = 1;

    public static string DescribeLock(int lockMinutes)
    {
        if (lockMinutes == OneMinute)
        {
            return Strings.LoginAccountLockedOneMinuteTitle;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.LoginAccountLockedTitleFormat, lockMinutes);
    }

    public static string DescribeWait(int lockMinutes)
    {
        if (lockMinutes == OneMinute)
        {
            return Strings.TwoFactorAccountLockedOneMinute;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.TwoFactorAccountLockedFormat, lockMinutes);
    }
}
