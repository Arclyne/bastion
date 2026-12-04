using System;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestProfilePolicy
{
    private const int NoIcon = 0;
    private const int IconAfterLast = ProfilePolicy.LastIconId + 1;
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string LinkWithoutScheme = "twitch.tv/luisquo";
    private const string FtpLink = "ftp://files.example.com/luisquo";
    private const string LocalLink = "https://localhost/luisquo";
    private const string UnlistedLink = "https://luisquo.example.com";
    private const string ShortenedLink = "https://bit.ly/3xYzQ";
    private const string ListedLinkInCapitals = "https://WWW.TWITCH.TV/luisquo";
    private const string LookAlikeLink = "https://twitch.tv.example.com/luisquo";
    private const string LinkStart = "https://example.com/";
    private const char LinkFiller = 'a';
    private const string TwitchAddressWithoutScheme = "www.twitch.tv/luisquo";

    private static readonly string _plainHttpLink = Uri.UriSchemeHttp + Uri.SchemeDelimiter + TwitchAddressWithoutScheme;

    [Fact]
    public void IsPredefinedIcon_FirstIcon_ReturnsTrue()
    {
        bool isPredefined = ProfilePolicy.IsPredefinedIcon(ProfilePolicy.FirstIconId);

        Assert.True(isPredefined);
    }

    [Fact]
    public void IsPredefinedIcon_LastIcon_ReturnsTrue()
    {
        bool isPredefined = ProfilePolicy.IsPredefinedIcon(ProfilePolicy.LastIconId);

        Assert.True(isPredefined);
    }

    [Fact]
    public void IsPredefinedIcon_IconZero_ReturnsFalse()
    {
        bool isPredefined = ProfilePolicy.IsPredefinedIcon(NoIcon);

        Assert.False(isPredefined);
    }

    [Fact]
    public void IsPredefinedIcon_IconAfterLast_ReturnsFalse()
    {
        bool isPredefined = ProfilePolicy.IsPredefinedIcon(IconAfterLast);

        Assert.False(isPredefined);
    }

    [Fact]
    public void FindLinkDefect_FullHttpsAddress_ReturnsNoDefect()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(TwitchLink);

        Assert.Null(defect);
    }

    [Fact]
    public void FindLinkDefect_PlainHttpAddress_ReturnsNotWebAddress()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(_plainHttpLink);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_NoScheme_ReturnsNotWebAddress()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(LinkWithoutScheme);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_FtpScheme_ReturnsNotWebAddress()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(FtpLink);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_HostWithoutDomain_ReturnsNotWebAddress()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(LocalLink);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_UnlistedNetwork_ReturnsUnlistedNetwork()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(UnlistedLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, defect);
    }

    [Fact]
    public void FindLinkDefect_Shortener_ReturnsUnlistedNetwork()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(ShortenedLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, defect);
    }

    [Fact]
    public void FindLinkDefect_ListedNetworkInCapitals_ReturnsNoDefect()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(ListedLinkInCapitals);

        Assert.Null(defect);
    }

    [Fact]
    public void FindLinkDefect_HostThatOnlyContainsListedNetwork_ReturnsUnlistedNetwork()
    {
        LinkDefect? defect = ProfilePolicy.FindLinkDefect(LookAlikeLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, defect);
    }

    [Fact]
    public void FindLinkDefect_LongerThanMaximum_ReturnsTooLong()
    {
        string longLink = LinkStart + new string(LinkFiller, ProfilePolicy.MaximumLinkLength);

        LinkDefect? defect = ProfilePolicy.FindLinkDefect(longLink);

        Assert.Equal(LinkDefect.TooLong, defect);
    }
}
