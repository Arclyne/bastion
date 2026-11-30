using System;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestSocialLink
{
    private const int AccountId = 3;
    private const byte SecondPosition = 2;
    private const byte NoPosition = 0;
    private const byte PositionAfterLast = ProfilePolicy.MaximumLinkCount + 1;
    private const string Url = "https://www.twitch.tv/luisquo";
    private const string BlankUrl = " ";
    private const char UrlFiller = 'a';

    [Fact]
    public void Constructor_SecondPosition_KeepsPosition()
    {
        var link = new SocialLink(AccountId, SecondPosition, Url);

        Assert.Equal(SecondPosition, link.Position);
    }

    [Fact]
    public void Constructor_ValidLink_KeepsUrl()
    {
        var link = new SocialLink(AccountId, SecondPosition, Url);

        Assert.Equal(Url, link.Url);
    }

    [Fact]
    public void Constructor_PositionZero_ThrowsArgumentOutOfRangeException()
    {
        Func<SocialLink> createLink = () => new SocialLink(AccountId, NoPosition, Url);

        Assert.Throws<ArgumentOutOfRangeException>(createLink);
    }

    [Fact]
    public void Constructor_PositionAfterLast_ThrowsArgumentOutOfRangeException()
    {
        Func<SocialLink> createLink = () => new SocialLink(AccountId, PositionAfterLast, Url);

        Assert.Throws<ArgumentOutOfRangeException>(createLink);
    }

    [Fact]
    public void Constructor_BlankUrl_ThrowsArgumentException()
    {
        Func<SocialLink> createLink = () => new SocialLink(AccountId, SecondPosition, BlankUrl);

        Assert.Throws<ArgumentException>(createLink);
    }

    [Fact]
    public void Constructor_UrlLongerThanMaximum_ThrowsArgumentOutOfRangeException()
    {
        string longUrl = new string(UrlFiller, ProfilePolicy.MaximumLinkLength + 1);

        Func<SocialLink> createLink = () => new SocialLink(AccountId, SecondPosition, longUrl);

        Assert.Throws<ArgumentOutOfRangeException>(createLink);
    }
}
