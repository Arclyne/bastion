using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Chat;
using Bastion.Domain.Chat;

namespace Bastion.Client.Screens.MainMenu.Chat;

public static class ChatRejectionText
{
    public static string DescribeInvalidMessage()
    {
        return string.Format(
            CultureInfo.CurrentCulture,
            Strings.ChatRejectedInvalidFormat,
            ChatPolicy.MaximumMessageLength);
    }

    public static string Describe(ChatRejection rejection)
    {
        return rejection switch
        {
            ChatRejection.InvalidMessage => DescribeInvalidMessage(),
            ChatRejection.Muted => Strings.ChatRejectedMuted,
            ChatRejection.BannedTerm => Strings.ChatRejectedBannedTerm,
            ChatRejection.TooFast => Strings.ChatRejectedTooFast,
            ChatRejection.NotFriends => Strings.ChatRejectedNotFriends,
            ChatRejection.PlayerNotFound => Strings.ChatRejectedPlayerNotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(rejection), rejection, "Unsupported chat rejection."),
        };
    }

    public static string DescribeMuteStatus(ChatMuteStatus muteStatus, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(muteStatus);
        ArgumentNullException.ThrowIfNull(timeProvider);

        if (!muteStatus.IsMuted)
        {
            return string.Empty;
        }

        if (muteStatus.EndsAt is null)
        {
            return Strings.ChatMutedPermanently;
        }

        string localEnd = ChatTimeText.FormatMoment(muteStatus.EndsAt.Value, timeProvider);
        return string.Format(CultureInfo.CurrentCulture, Strings.ChatMutedUntilFormat, localEnd);
    }
}
