using System;
using System.Diagnostics;
using Bastion.Client.Screens;

namespace Bastion.Client.Platform;

public sealed class SystemWebBrowser : IWebBrowser
{
    public void Open(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        if (!address.IsAbsoluteUri || address.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Only secure web addresses are opened in the browser.", nameof(address));
        }

        var startInfo = new ProcessStartInfo(address.AbsoluteUri)
        {
            UseShellExecute = true,
        };
        Process.Start(startInfo)?.Dispose();
    }
}
