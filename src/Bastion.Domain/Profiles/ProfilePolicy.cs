using System;

namespace Bastion.Domain.Profiles;

public static class ProfilePolicy
{
    public const byte FirstIconId = 1;
    public const byte LastIconId = 32;
    public const byte FirstLinkPosition = 1;
    public const byte MaximumLinkCount = 4;
    public const int MaximumLinkLength = 500;
    public const int RecentSharedMatchCount = 5;

    private const char HostLabelSeparator = '.';

    public static bool IsPredefinedIcon(int iconId)
    {
        return iconId >= FirstIconId && iconId <= LastIconId;
    }

    public static LinkDefect? FindLinkDefect(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (link.Length > MaximumLinkLength)
        {
            return LinkDefect.TooLong;
        }

        bool isAbsoluteAddress = Uri.TryCreate(link, UriKind.Absolute, out Uri? address);
        if (!isAbsoluteAddress || address is null || !IsWebAddress(address))
        {
            return LinkDefect.NotWebAddress;
        }

        if (!SocialNetworkCatalog.FindNetwork(address).IsFound)
        {
            return LinkDefect.UnlistedNetwork;
        }

        if (!SocialNetworkCatalog.ReadProfileAddress(address).IsFound)
        {
            return LinkDefect.NotProfileLink;
        }

        return null;
    }

    private static bool IsWebAddress(Uri address)
    {
        bool isWebScheme = address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp;
        if (!isWebScheme)
        {
            return false;
        }

        return address.Host.Contains(HostLabelSeparator);
    }
}
