using System;
using System.Diagnostics;
using Bastion.Client.Screens;

namespace Bastion.Client.Platform;

public sealed class SystemWebBrowser : IWebBrowser
{
    public void Open(string address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var startInfo = new ProcessStartInfo(address)
        {
            UseShellExecute = true,
        };
        Process.Start(startInfo)?.Dispose();
    }
}
