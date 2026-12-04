using System.ComponentModel;
using Bastion.Client.Screens;
using Bastion.Domain.Profiles;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeWebBrowser : IWebBrowser
{
    public FakeWebBrowser()
    {
        OpenedAddress = string.Empty;
    }

    public bool FailsToOpen { get; set; }

    public string OpenedAddress { get; private set; }

    public void Open(SocialProfileLink profileLink)
    {
        if (FailsToOpen)
        {
            throw new Win32Exception("No web browser is installed.");
        }

        OpenedAddress = profileLink.Address;
    }
}
