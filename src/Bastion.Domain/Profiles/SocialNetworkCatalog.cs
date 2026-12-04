using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;

namespace Bastion.Domain.Profiles;

public static class SocialNetworkCatalog
{
    private const char PathSeparator = '/';
    private const char AccountNameSign = '@';
    private const int MaximumNameLength = 50;
    private const string ProfileAddressStart = "https://";

    private static readonly Dictionary<string, SocialNetwork> _networksByDomain =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["facebook.com"] = SocialNetwork.Facebook,
            ["instagram.com"] = SocialNetwork.Instagram,
            ["kick.com"] = SocialNetwork.Kick,
            ["tiktok.com"] = SocialNetwork.TikTok,
            ["twitch.tv"] = SocialNetwork.Twitch,
            ["twitter.com"] = SocialNetwork.X,
            ["x.com"] = SocialNetwork.X,
            ["youtube.com"] = SocialNetwork.YouTube,
        };

    private static readonly string[] _hostPrefixes =
    [
        "",
        "m.",
        "www.",
    ];

    private static readonly SocialNetwork[] _networksThatAddTheSign =
    [
        SocialNetwork.Instagram,
        SocialNetwork.X,
    ];

    private static readonly SocialNetwork[] _networksWithTheSignInTheAddress =
    [
        SocialNetwork.TikTok,
        SocialNetwork.YouTube,
    ];

    private static readonly string[] _reservedPathWords =
    [
        "explore",
        "hashtag",
        "home",
        "i",
        "intl",
        "l.php",
        "login",
        "p",
        "profile.php",
        "redirect",
        "reel",
        "reels",
        "search",
        "settings",
        "share",
        "sharer.php",
        "stories",
        "videos",
        "watch",
    ];

    public static Lookup<SocialNetwork> FindNetwork(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        Lookup<string> domain = FindListedDomain(address.Host);
        if (!domain.IsFound)
        {
            return Lookup.Missing<SocialNetwork>(address.Host);
        }

        return Lookup.Found(_networksByDomain[domain.GetValue()]);
    }

    public static Lookup<SocialProfileLink> ReadProfileAddress(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        Lookup<string> listedDomain = FindListedDomain(address.Host);
        if (!listedDomain.IsFound)
        {
            return Lookup.Missing<SocialProfileLink>(address.Host);
        }

        string domain = listedDomain.GetValue();
        SocialNetwork network = _networksByDomain[domain];
        string[] segments = address.AbsolutePath.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        string pathName = segments.FirstOrDefault() ?? string.Empty;
        if (!IsProfileName(pathName, network))
        {
            return Lookup.Missing<SocialProfileLink>(address.AbsolutePath);
        }

        string accountName = _networksThatAddTheSign.Contains(network) ? AccountNameSign + pathName : pathName;
        string profileAddress = ProfileAddressStart + domain + PathSeparator + pathName;
        return Lookup.Found(new SocialProfileLink(network, accountName, profileAddress));
    }

    public static Lookup<SocialProfileLink> ReadProfileLink(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        if (ProfilePolicy.FindLinkDefect(link) is not null)
        {
            return Lookup.Missing<SocialProfileLink>(link);
        }

        var address = new Uri(link, UriKind.Absolute);
        return ReadProfileAddress(address);
    }

    private static Lookup<string> FindListedDomain(string host)
    {
        foreach (string domain in _networksByDomain.Keys)
        {
            bool isListedHost = _hostPrefixes.Any(
                prefix => host.Equals(prefix + domain, StringComparison.OrdinalIgnoreCase));
            if (isListedHost)
            {
                return Lookup.Found(domain);
            }
        }

        return Lookup.Missing<string>(host);
    }

    private static bool IsProfileName(string pathName, SocialNetwork network)
    {
        bool hasSign = pathName.StartsWith(AccountNameSign);
        if (_networksWithTheSignInTheAddress.Contains(network) != hasSign)
        {
            return false;
        }

        string bareName = hasSign ? pathName[1..] : pathName;
        return IsBareName(bareName);
    }

    private static bool IsBareName(string name)
    {
        bool hasNameLength = name.Length > 0 && name.Length <= MaximumNameLength;
        if (!hasNameLength || _reservedPathWords.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return name.All(IsNameCharacter);
    }

    private static bool IsNameCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-';
    }
}
