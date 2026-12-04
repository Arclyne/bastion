using System;
using System.Diagnostics;
using Bastion.Client.Screens;
using Bastion.Domain.Profiles;

namespace Bastion.Client.Platform;

public sealed class SystemWebBrowser : IWebBrowser
{
    public void Open(SocialProfileLink profileLink)
    {
        ArgumentNullException.ThrowIfNull(profileLink);

        var startInfo = new ProcessStartInfo(profileLink.Address)
        {
            UseShellExecute = true,
        };
        Process.Start(startInfo)?.Dispose();
    }
}
