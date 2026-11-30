using System;

namespace Bastion.Client.Screens;

public sealed class PhotoDroppedEventArgs : EventArgs
{
    public PhotoDroppedEventArgs(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        FilePath = filePath;
    }

    public string FilePath { get; }
}
