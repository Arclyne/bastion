using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestProfilePolicy
{
    private const int NoIcon = 0;
    private const int IconAfterLast = ProfilePolicy.LastIconId + 1;
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string PlainHttpLink = "http://luisquo.example.com";
    private const string LinkWithoutScheme = "twitch.tv/luisquo";
    private const string FtpLink = "ftp://files.example.com/luisquo";
    private const string LocalLink = "https://localhost/luisquo";
    private const string ShortenedLink = "https://bit.ly/3xYzQ";
    private const string ShortenedLinkInCapitals = "https://BIT.LY/3xYzQ";
    private const string ShortenerSubdomainLink = "https://www.tinyurl.com/luisquo";
    private const string LookAlikeLink = "https://notbit.ly.example.com/luisquo";
    private const string LinkStart = "https://example.com/";
    private const char LinkFiller = 'a';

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
    public void FindLinkDefect_FullHttpsAddress_ReturnsNone()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(TwitchLink);

        Assert.Equal(LinkDefect.None, defect);
    }

    [Fact]
    public void FindLinkDefect_FullHttpAddress_ReturnsNone()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(PlainHttpLink);

        Assert.Equal(LinkDefect.None, defect);
    }

    [Fact]
    public void FindLinkDefect_NoScheme_ReturnsNotWebAddress()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(LinkWithoutScheme);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_FtpScheme_ReturnsNotWebAddress()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(FtpLink);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_HostWithoutDomain_ReturnsNotWebAddress()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(LocalLink);

        Assert.Equal(LinkDefect.NotWebAddress, defect);
    }

    [Fact]
    public void FindLinkDefect_Shortener_ReturnsShortener()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(ShortenedLink);

        Assert.Equal(LinkDefect.Shortener, defect);
    }

    [Fact]
    public void FindLinkDefect_ShortenerInCapitals_ReturnsShortener()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(ShortenedLinkInCapitals);

        Assert.Equal(LinkDefect.Shortener, defect);
    }

    [Fact]
    public void FindLinkDefect_ShortenerSubdomain_ReturnsShortener()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(ShortenerSubdomainLink);

        Assert.Equal(LinkDefect.Shortener, defect);
    }

    [Fact]
    public void FindLinkDefect_HostThatOnlyContainsShortener_ReturnsNone()
    {
        LinkDefect defect = ProfilePolicy.FindLinkDefect(LookAlikeLink);

        Assert.Equal(LinkDefect.None, defect);
    }

    [Fact]
    public void FindLinkDefect_LongerThanMaximum_ReturnsTooLong()
    {
        string longLink = LinkStart + new string(LinkFiller, ProfilePolicy.MaximumLinkLength);

        LinkDefect defect = ProfilePolicy.FindLinkDefect(longLink);

        Assert.Equal(LinkDefect.TooLong, defect);
    }
}
