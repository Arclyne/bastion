using System;
using System.Linq;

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

    private static readonly string[] _shortenerHosts =
    [
        "bit.ly",
        "buff.ly",
        "cutt.ly",
        "goo.gl",
        "is.gd",
        "ow.ly",
        "rb.gy",
        "rebrand.ly",
        "shorturl.at",
        "t.co",
        "tiny.cc",
        "tinyurl.com",
    ];

    public static bool IsPredefinedIcon(int iconId)
    {
        return iconId >= FirstIconId && iconId <= LastIconId;
    }

    public static LinkDefect FindLinkDefect(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (link.Length > MaximumLinkLength)
        {
            return LinkDefect.TooLong;
        }

        bool isAbsoluteAddress = Uri.TryCreate(link, UriKind.Absolute, out Uri? address);
        if (!isAbsoluteAddress || address is null)
        {
            return LinkDefect.NotWebAddress;
        }

        if (!IsWebAddress(address))
        {
            return LinkDefect.NotWebAddress;
        }

        if (IsShortener(address.Host))
        {
            return LinkDefect.Shortener;
        }

        return LinkDefect.None;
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

    private static bool IsShortener(string host)
    {
        bool isShortener = _shortenerHosts
            .Any(shortenerHost => IsSameOrSubdomain(host, shortenerHost));
        return isShortener;
    }

    private static bool IsSameOrSubdomain(string host, string domain)
    {
        if (host.Equals(domain, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string subdomainSuffix = HostLabelSeparator + domain;
        return host.EndsWith(subdomainSuffix, StringComparison.OrdinalIgnoreCase);
    }
}
