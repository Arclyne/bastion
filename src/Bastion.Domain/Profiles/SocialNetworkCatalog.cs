using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;

namespace Bastion.Domain.Profiles;

public static class SocialNetworkCatalog
{
    public const string ProfileAddressStart = "https://";

    private const char PathSeparator = '/';
    private const char AccountNameSign = '@';
    private const int MaximumNameLength = 50;

    private static readonly Dictionary<string, SocialNetwork> _networksByDomain =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["facebook.com"] = SocialNetwork.Facebook,
            ["fb.com"] = SocialNetwork.Facebook,
            ["instagram.com"] = SocialNetwork.Instagram,
            ["kick.com"] = SocialNetwork.Kick,
            ["tiktok.com"] = SocialNetwork.TikTok,
            ["twitch.tv"] = SocialNetwork.Twitch,
            ["twitter.com"] = SocialNetwork.X,
            ["x.com"] = SocialNetwork.X,
            ["youtube.com"] = SocialNetwork.YouTube,
        };

    private static readonly Dictionary<string, SocialNetwork> _networksByShortHost =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["fb.me"] = SocialNetwork.Facebook,
            ["vm.tiktok.com"] = SocialNetwork.TikTok,
            ["vt.tiktok.com"] = SocialNetwork.TikTok,
            ["youtu.be"] = SocialNetwork.YouTube,
        };

    private static readonly string[] _hostPrefixes =
    [
        "",
        "es-es.",
        "es-la.",
        "m.",
        "mobile.",
        "web.",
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
        "login",
        "p",
        "redirect",
        "reel",
        "reels",
        "search",
        "settings",
        "share",
        "stories",
        "videos",
        "watch",
    ];

    private static readonly Dictionary<SocialNetwork, string[]> _reservedPathWordsByNetwork = new()
    {
        [SocialNetwork.Facebook] =
        [
            "dialog",
            "events",
            "friends",
            "games",
            "gaming",
            "groups",
            "help",
            "home.php",
            "l.php",
            "live",
            "login.php",
            "marketplace",
            "me",
            "media",
            "messages",
            "notifications",
            "pages",
            "people",
            "permalink.php",
            "pg",
            "photo",
            "photo.php",
            "plugins",
            "policies",
            "privacy",
            "profile.php",
            "public",
            "saved",
            "sharer",
            "sharer.php",
            "story.php",
            "video.php",
        ],
        [SocialNetwork.Instagram] = ["about", "accounts", "audio", "channel", "direct", "legal", "s", "tv"],
        [SocialNetwork.Kick] =
        [
            "browse",
            "categories",
            "category",
            "clips",
            "community-guidelines",
            "dashboard",
            "following",
            "privacy-policy",
            "terms-of-service",
            "video",
        ],
        [SocialNetwork.Twitch] =
        [
            "directory",
            "downloads",
            "drops",
            "inventory",
            "jobs",
            "moderator",
            "popout",
            "prime",
            "signup",
            "store",
            "subscriptions",
            "team",
            "turbo",
            "u",
            "wallet",
        ],
        [SocialNetwork.X] =
        [
            "account",
            "compose",
            "intent",
            "jobs",
            "logout",
            "messages",
            "notifications",
            "oauth",
            "privacy",
            "signup",
            "tos",
        ],
    };

    public static Lookup<SocialNetwork> FindNetwork(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (_networksByShortHost.TryGetValue(address.Host, out SocialNetwork shortHostNetwork))
        {
            return Lookup.Found(shortHostNetwork);
        }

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

        if (ProfilePolicy.FindLinkDefect(link).IsFound)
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

        if (hasSign)
        {
            string signedName = pathName[1..];
            return IsBareName(signedName);
        }

        IEnumerable<string> reservedWords = _reservedPathWords.Concat(_reservedPathWordsByNetwork[network]);
        if (reservedWords.Contains(pathName, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return IsBareName(pathName);
    }

    private static bool IsBareName(string name)
    {
        if (name.Length > MaximumNameLength || name.All(IsDotOrHyphen))
        {
            return false;
        }

        return name.All(IsNameCharacter);
    }

    private static bool IsNameCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character == '_' || IsDotOrHyphen(character);
    }

    private static bool IsDotOrHyphen(char character)
    {
        return character is '.' or '-';
    }
}
