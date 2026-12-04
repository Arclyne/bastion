using System;
using System.ComponentModel;
using Bastion.Client.Localization;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class OpenLinkDialogViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(OpenLinkDialogViewModel));

    private readonly IWebBrowser _webBrowser;

    private Lookup<SocialProfileLink> _profileLink;

    public OpenLinkDialogViewModel(IWebBrowser webBrowser)
    {
        ArgumentNullException.ThrowIfNull(webBrowser);

        _webBrowser = webBrowser;
        _profileLink = Lookup.Missing<SocialProfileLink>(string.Empty);
        Address = string.Empty;
        ErrorText = string.Empty;
    }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string Address
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    public void Ask(LinkChipViewModel linkChip)
    {
        ArgumentNullException.ThrowIfNull(linkChip);

        if (!linkChip.ProfileLink.IsFound)
        {
            return;
        }

        _profileLink = linkChip.ProfileLink;
        Address = _profileLink.GetValue().Address;
        ErrorText = string.Empty;
        IsOpen = true;
    }

    public void Confirm()
    {
        if (!_profileLink.IsFound)
        {
            return;
        }

        try
        {
            _webBrowser.Open(_profileLink.GetValue());
            IsOpen = false;
        }
        catch (Win32Exception ex)
        {
            _logger.Error("The web browser could not open a profile link.", ex);
            ErrorText = Strings.PlayerCardOpenLinkFailed;
        }
    }

    public void Close()
    {
        IsOpen = false;
    }
}
