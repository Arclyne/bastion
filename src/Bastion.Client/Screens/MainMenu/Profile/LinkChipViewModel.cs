using System;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class LinkChipViewModel : ViewModel
{
    private const string WebHostPrefix = "www.";
    private const int MaximumTextLength = 24;
    private const string CutTextEnding = "...";

    public LinkChipViewModel()
    {
        Text = string.Empty;
        Address = string.Empty;
    }

    public bool IsShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string Text
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string Address
    {
        get => Get<string>();
        private set => Set(value);
    }

    public SocialNetwork Network
    {
        get => Get<SocialNetwork>();
        private set => Set(value);
    }

    public bool CanOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public void Show(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        Address = link;
        IsShown = true;
        Lookup<SocialProfileLink> profileLink = SocialNetworkCatalog.ReadProfileLink(link);
        if (!profileLink.IsFound)
        {
            Text = DescribeUnlistedLink(link);
            CanOpen = false;
            return;
        }

        ShowProfileLink(profileLink.GetValue());
    }

    public void Hide()
    {
        IsShown = false;
        CanOpen = false;
        Text = string.Empty;
        Address = string.Empty;
    }

    private void ShowProfileLink(SocialProfileLink profileLink)
    {
        Network = profileLink.Network;
        Address = profileLink.Address;
        string shownName = profileLink.HasAccountName ? profileLink.AccountName : profileLink.Network.ToString();
        Text = CutToChipLength(shownName);
        CanOpen = true;
    }

    private static string CutToChipLength(string text)
    {
        if (text.Length <= MaximumTextLength)
        {
            return text;
        }

        int keptLength = MaximumTextLength - CutTextEnding.Length;
        return text[..keptLength] + CutTextEnding;
    }

    private static string DescribeUnlistedLink(string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? address))
        {
            return link;
        }

        string host = address.Host;
        if (host.StartsWith(WebHostPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return host[WebHostPrefix.Length..];
        }

        return host;
    }
}
