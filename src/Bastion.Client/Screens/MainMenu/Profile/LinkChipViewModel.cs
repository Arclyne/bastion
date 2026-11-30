using System;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class LinkChipViewModel : ViewModel
{
    private const string WebHostPrefix = "www.";

    public LinkChipViewModel()
    {
        Text = string.Empty;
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

    public void Show(string link)
    {
        ArgumentNullException.ThrowIfNull(link);

        Text = DescribeLink(link);
        IsShown = true;
    }

    public void Hide()
    {
        IsShown = false;
        Text = string.Empty;
    }

    private static string DescribeLink(string link)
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
