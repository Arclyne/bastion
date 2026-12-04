using System;
using System.ComponentModel;
using Bastion.Client.Localization;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class OpenLinkDialogViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(OpenLinkDialogViewModel));

    private readonly IWebBrowser _webBrowser;

    public OpenLinkDialogViewModel(IWebBrowser webBrowser)
    {
        ArgumentNullException.ThrowIfNull(webBrowser);

        _webBrowser = webBrowser;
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

        if (!linkChip.CanOpen)
        {
            return;
        }

        Address = linkChip.Address;
        ErrorText = string.Empty;
        IsOpen = true;
    }

    public void Confirm()
    {
        try
        {
            _webBrowser.Open(new Uri(Address, UriKind.Absolute));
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
