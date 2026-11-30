using System;
using System.Globalization;
using Bastion.Domain.Accounts;

namespace Bastion.Client.Localization;

public static class PlayerNameText
{
    public static string Show(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        int guestNumber = GuestPolicy.ReadGuestNumber(nickname);
        if (guestNumber == GuestPolicy.NoGuestNumber)
        {
            return nickname;
        }

        string guestName = string.Format(CultureInfo.CurrentCulture, Strings.GuestNicknameFormat, guestNumber);
        return guestName;
    }
}
