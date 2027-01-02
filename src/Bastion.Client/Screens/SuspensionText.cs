using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.Chat;

namespace Bastion.Client.Screens;

public static class SuspensionText
{
    public static string DescribeEnd(DateTime suspendedUntil, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        string localEnd = ChatTimeText.FormatMoment(suspendedUntil, timeProvider);
        return string.Format(CultureInfo.CurrentCulture, Strings.SanctionSuspendedUntilFormat, localEnd);
    }
}
