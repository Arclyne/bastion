using System;
using Bastion.Domain.Common;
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
    private const string TwitchStart = "https://www.twitch.tv/";
    private const int LongestNameLength = 50;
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

    [Theory]
    [InlineData("https://www.twitch.tv/luisquo", "https://www.twitch.tv/luisquo")]
    [InlineData("HTTPS://www.twitch.tv/luisquo", "HTTPS://www.twitch.tv/luisquo")]
    [InlineData("  https://www.twitch.tv/luisquo\n", "https://www.twitch.tv/luisquo")]
    [InlineData("twitch.tv/luisquo", "https://twitch.tv/luisquo")]
    [InlineData("http://twitch.tv/luisquo", "https://twitch.tv/luisquo")]
    [InlineData("HTTP://twitch.tv/luisquo", "https://twitch.tv/luisquo")]
    [InlineData("@luisquo", "https://@luisquo")]
    [InlineData("   ", "")]
    public void CompleteLink_TypedLink_ReturnsTheSecureAddress(string typedLink, string expectedLink)
    {
        string link = ProfilePolicy.CompleteLink(typedLink);

        Assert.Equal(expectedLink, link);
    }

    [Theory]
    [InlineData("@luisquo")]
    [InlineData("luisquo")]
    [InlineData("luis quo")]
    [InlineData("ftp://twitch.tv/luisquo")]
    [InlineData("javascript:alert(1)")]
    public void FindLinkDefect_CompletedTextWithoutNetwork_ReturnsNotWebAddress(string typedLink)
    {
        string link = ProfilePolicy.CompleteLink(typedLink);

        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(link);

        Assert.Equal(LinkDefect.NotWebAddress, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_FullHttpsAddress_ReturnsNoDefect()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(TwitchLink);

        Assert.False(foundDefect.IsFound);
    }

    [Fact]
    public void FindLinkDefect_PlainHttpAddress_ReturnsNotWebAddress()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(_plainHttpLink);

        Assert.Equal(LinkDefect.NotWebAddress, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_NoScheme_ReturnsNotWebAddress()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(LinkWithoutScheme);

        Assert.Equal(LinkDefect.NotWebAddress, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_FtpScheme_ReturnsNotWebAddress()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(FtpLink);

        Assert.Equal(LinkDefect.NotWebAddress, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_HostWithoutDomain_ReturnsNotWebAddress()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(LocalLink);

        Assert.Equal(LinkDefect.NotWebAddress, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_UnlistedNetwork_ReturnsUnlistedNetwork()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(UnlistedLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_Shortener_ReturnsUnlistedNetwork()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(ShortenedLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_ListedNetworkInCapitals_ReturnsNoDefect()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(ListedLinkInCapitals);

        Assert.False(foundDefect.IsFound);
    }

    [Fact]
    public void FindLinkDefect_HostThatOnlyContainsListedNetwork_ReturnsUnlistedNetwork()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(LookAlikeLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, foundDefect.GetValue());
    }

    [Theory]
    [InlineData(LongestNameLength, false)]
    [InlineData(LongestNameLength + 1, true)]
    public void FindLinkDefect_NameOfAnyLength_ComparesWithTheLongest(int nameLength, bool isExpectedDefect)
    {
        string link = TwitchStart + new string(LinkFiller, nameLength);

        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(link);

        Assert.Equal(isExpectedDefect, foundDefect.IsFound);
    }

    [Fact]
    public void FindLinkDefect_LongerThanMaximum_ReturnsTooLong()
    {
        string longLink = LinkStart + new string(LinkFiller, ProfilePolicy.MaximumLinkLength);

        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(longLink);

        Assert.Equal(LinkDefect.TooLong, foundDefect.GetValue());
    }
}
