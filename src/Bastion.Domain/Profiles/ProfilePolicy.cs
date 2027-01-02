using System;
using Bastion.Domain.Common;

namespace Bastion.Domain.Profiles;

public static class ProfilePolicy
{
    public const byte FirstIconId = 1;
    public const byte LastIconId = 32;
    public const byte FirstLinkPosition = 1;
    public const byte MaximumLinkCount = 4;
    public const int MaximumLinkLength = 500;
    public const int RecentSharedMatchCount = 5;

    private const string PlainAddressStart = "http://";
    private const char HostLabelSeparator = '.';

    public static bool IsPredefinedIcon(int iconId)
    {
        return iconId >= FirstIconId && iconId <= LastIconId;
    }

    public static string CompleteLink(string typedLink)
    {
        ArgumentNullException.ThrowIfNull(typedLink);

        string link = typedLink.Trim();
        bool isSecureAddress = link.StartsWith(
            SocialNetworkCatalog.ProfileAddressStart,
            StringComparison.OrdinalIgnoreCase);
        if (link.Length == 0 || isSecureAddress)
        {
            return link;
        }

        bool isPlainAddress = link.StartsWith(PlainAddressStart, StringComparison.OrdinalIgnoreCase);
        string address = isPlainAddress ? link[PlainAddressStart.Length..] : link;
        string completedLink = SocialNetworkCatalog.ProfileAddressStart + address;
        return completedLink;
    }

    public static Lookup<LinkDefect> FindLinkDefect(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (link.Length > MaximumLinkLength)
        {
            return Lookup.Found(LinkDefect.TooLong);
        }

        bool isAbsoluteAddress = Uri.TryCreate(link, UriKind.Absolute, out Uri? address);
        if (!isAbsoluteAddress || address is null || !IsSecureWebAddress(address))
        {
            return Lookup.Found(LinkDefect.NotWebAddress);
        }

        if (!SocialNetworkCatalog.FindNetwork(address).IsFound)
        {
            return Lookup.Found(LinkDefect.UnlistedNetwork);
        }

        if (!SocialNetworkCatalog.ReadProfileAddress(address).IsFound)
        {
            return Lookup.Found(LinkDefect.NotProfileLink);
        }

        return Lookup.Missing<LinkDefect>($"LinkLength={link.Length}");
    }

    private static bool IsSecureWebAddress(Uri address)
    {
        if (address.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        return address.Host.Contains(HostLabelSeparator);
    }
}
