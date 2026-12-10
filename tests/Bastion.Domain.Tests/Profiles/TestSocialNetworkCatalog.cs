using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestSocialNetworkCatalog
{
    private const string YouTubeHandleLink = "https://www.youtube.com/@pablotapias";
    private const string YouTubeSharedLink = "https://www.youtube.com/@pablotapias/videos?si=abc#top";
    private const string YouTubeCustomLink = "https://youtube.com/c/pablotapias";
    private const string YouTubeRedirectLink = "https://www.youtube.com/redirect?q=https://evil.example.com";
    private const string TwitchLink = "https://www.twitch.tv/luisquo";
    private const string InstagramLink = "https://instagram.com/luis.quo/";
    private const string InstagramPostLink = "https://www.instagram.com/p/C1x2y3/";
    private const string TikTokLink = "https://www.tiktok.com/@luisquo";
    private const string TikTokWithoutSignLink = "https://www.tiktok.com/luisquo";
    private const string TwitterLink = "https://twitter.com/luisquo";
    private const string DiscordInviteLink = "https://discord.gg/bastion";
    private const string FacebookIdLink = "https://www.facebook.com/profile.php?id=1000";
    private const string FacebookRedirectLink = "https://l.facebook.com/l.php?u=https://evil.example.com";
    private const string MobileYouTubeLink = "https://m.youtube.com/@pablotapias";
    private const string EncodedNameLink = "https://www.twitch.tv/%E5%B0%8F%E6%98%8E";
    private const string UnlistedLink = "https://luisquo.example.com";
    private const string LinkWithoutScheme = "twitch.tv/luisquo";
    private const string YouTubeHandle = "@pablotapias";
    private const string YouTubeProfileAddress = "https://youtube.com/@pablotapias";
    private const string TwitchName = "luisquo";
    private const string InstagramName = "@luis.quo";
    private const string TikTokName = "@luisquo";
    private const string TwitterName = "@luisquo";

    [Fact]
    public void ReadProfileLink_YouTubeHandle_ReadsYouTube()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeHandleLink).GetValue();

        Assert.Equal(SocialNetwork.YouTube, profileLink.Network);
    }

    [Fact]
    public void ReadProfileLink_YouTubeHandle_KeepsTheHandle()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeHandleLink).GetValue();

        Assert.Equal(YouTubeHandle, profileLink.AccountName);
    }

    [Fact]
    public void ReadProfileLink_SharedLinkWithExtras_OpensOnlyTheProfile()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeSharedLink).GetValue();

        Assert.Equal(YouTubeProfileAddress, profileLink.Address);
    }

    [Fact]
    public void ReadProfileLink_YouTubeAddressWithoutHandle_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeCustomLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_YouTubeRedirect_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeRedirectLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_MobileSubdomain_ReadsTheNetwork()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(MobileYouTubeLink).GetValue();

        Assert.Equal(SocialNetwork.YouTube, profileLink.Network);
    }

    [Fact]
    public void ReadProfileLink_Twitch_ReadsTheNameWithoutSign()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(TwitchLink).GetValue();

        Assert.Equal(TwitchName, profileLink.AccountName);
    }

    [Fact]
    public void ReadProfileLink_Instagram_AddsTheSign()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(InstagramLink).GetValue();

        Assert.Equal(InstagramName, profileLink.AccountName);
    }

    [Fact]
    public void ReadProfileLink_InstagramPost_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(InstagramPostLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_TikTokWithSign_DoesNotRepeatTheSign()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(TikTokLink).GetValue();

        Assert.Equal(TikTokName, profileLink.AccountName);
    }

    [Fact]
    public void ReadProfileLink_TikTokWithoutSign_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(TikTokWithoutSignLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_Twitter_ReadsX()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(TwitterLink).GetValue();

        Assert.Equal(SocialNetwork.X, profileLink.Network);
    }

    [Fact]
    public void ReadProfileLink_Twitter_AddsTheSign()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(TwitterLink).GetValue();

        Assert.Equal(TwitterName, profileLink.AccountName);
    }

    [Fact]
    public void ReadProfileLink_FacebookNumericProfile_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(FacebookIdLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_EncodedName_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(EncodedNameLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_UnlistedNetwork_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(UnlistedLink);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_NotWebAddress_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(LinkWithoutScheme);

        Assert.False(profileLink.IsFound);
    }

    [Fact]
    public void FindLinkDefect_RedirectSubdomain_ReturnsUnlistedNetwork()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(FacebookRedirectLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_DiscordInvite_ReturnsUnlistedNetwork()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(DiscordInviteLink);

        Assert.Equal(LinkDefect.UnlistedNetwork, foundDefect.GetValue());
    }

    [Fact]
    public void FindLinkDefect_RedirectPath_ReturnsNotProfileLink()
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(YouTubeRedirectLink);

        Assert.Equal(LinkDefect.NotProfileLink, foundDefect.GetValue());
    }
}
