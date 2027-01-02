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
    private const string RegionalFacebookLink = "https://es-la.facebook.com/luis.quo?locale=es_LA";
    private const string FacebookProfileAddress = "https://facebook.com/luis.quo";
    private const string TwitchAddressStart = "https://www.twitch.tv/";
    private const char NameLetter = 'a';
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
    public void ReadProfileLink_RegionalAddress_OpensTheMainAddress()
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(RegionalFacebookLink).GetValue();

        Assert.Equal(FacebookProfileAddress, profileLink.Address);
    }

    [Theory]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void ReadProfileLink_LongName_AcceptsUpToFiftyCharacters(int nameLength, bool isExpectedFound)
    {
        string link = TwitchAddressStart + new string(NameLetter, nameLength);

        Lookup<SocialProfileLink> foundLink = SocialNetworkCatalog.ReadProfileLink(link);

        Assert.Equal(isExpectedFound, foundLink.IsFound);
    }

    [Fact]
    public void ReadProfileLink_YouTubeAddressWithoutHandle_IsMissing()
    {
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(YouTubeCustomLink);

        Assert.False(profileLink.IsFound);
    }

    [Theory]
    [InlineData("https://web.facebook.com/luis.quo", SocialNetwork.Facebook)]
    [InlineData("https://fb.com/luis.quo", SocialNetwork.Facebook)]
    [InlineData("https://es-la.facebook.com/luis.quo", SocialNetwork.Facebook)]
    [InlineData("https://es-es.facebook.com/luis.quo", SocialNetwork.Facebook)]
    [InlineData("https://mobile.twitter.com/luisquo", SocialNetwork.X)]
    [InlineData("https://www.instagram.com/people", SocialNetwork.Instagram)]
    [InlineData("https://www.twitch.tv/groups", SocialNetwork.Twitch)]
    [InlineData("https://www.instagram.com/_luis_", SocialNetwork.Instagram)]
    [InlineData("https://www.instagram.com/___", SocialNetwork.Instagram)]
    [InlineData("https://www.youtube.com/@home", SocialNetwork.YouTube)]
    [InlineData("https://www.tiktok.com/@search", SocialNetwork.TikTok)]
    public void ReadProfileLink_ProfileInAnyRealForm_ReadsTheNetwork(string link, SocialNetwork expectedNetwork)
    {
        SocialProfileLink profileLink = SocialNetworkCatalog.ReadProfileLink(link).GetValue();

        Assert.Equal(expectedNetwork, profileLink.Network);
    }

    [Theory]
    [InlineData("https://www.facebook.com/groups/ajedrez")]
    [InlineData("https://www.facebook.com/people/Luis-Quo/1000")]
    [InlineData("https://www.facebook.com/sharer/sharer.php?u=ajedrez")]
    [InlineData("https://www.facebook.com/login.php")]
    [InlineData("https://www.facebook.com/live/1000")]
    [InlineData("https://www.facebook.com/photo.php?fbid=1000")]
    [InlineData("https://www.facebook.com/story.php?id=1000")]
    [InlineData("https://www.facebook.com/permalink.php?id=1000")]
    [InlineData("https://www.facebook.com/events/1000")]
    [InlineData("https://www.facebook.com/marketplace/item/1000")]
    [InlineData("https://www.instagram.com/s/abc123")]
    [InlineData("https://www.instagram.com/accounts/edit")]
    [InlineData("https://www.instagram.com/tv/abc123")]
    [InlineData("https://www.instagram.com/direct/inbox")]
    [InlineData("https://kick.com/dashboard/stream")]
    [InlineData("https://www.twitch.tv/drops/campaigns")]
    [InlineData("https://x.com/intent/user")]
    [InlineData("https://kick.com/categories/games")]
    [InlineData("https://www.twitch.tv/directory/all")]
    [InlineData("https://www.facebook.com/messages/t/1000")]
    [InlineData("https://www.facebook.com/pg/ajedrez")]
    [InlineData("https://kick.com/video/1000")]
    [InlineData("https://www.twitch.tv/moderator/luisquo")]
    [InlineData("https://www.twitch.tv/u/luisquo")]
    [InlineData("https://www.twitch.tv/team/ajedrez")]
    [InlineData("https://x.com/tos")]
    [InlineData("https://x.com/Messages")]
    [InlineData("https://x.com/...")]
    [InlineData("https://x.com/")]
    [InlineData("https://www.youtube.com/@")]
    [InlineData("https://youtu.be/abc123")]
    [InlineData("https://vm.tiktok.com/ZMabc/")]
    [InlineData("https://vt.tiktok.com/ZSabc/")]
    [InlineData("https://fb.me/luisquo")]
    public void FindLinkDefect_ListedNetworkWithoutProfile_ReturnsNotProfileLink(string link)
    {
        Lookup<LinkDefect> foundDefect = ProfilePolicy.FindLinkDefect(link);

        Assert.Equal(LinkDefect.NotProfileLink, foundDefect.GetValue());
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
