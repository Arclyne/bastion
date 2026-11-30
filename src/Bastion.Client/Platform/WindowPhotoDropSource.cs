using System;
using Bastion.Client.Screens;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Platform;

public sealed class WindowPhotoDropSource : IPhotoDropSource, IDisposable
{
    private const int NoFiles = 0;
    private const int FirstFileIndex = 0;

    private readonly GameWindow _window;

    public WindowPhotoDropSource(GameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);

        _window = window;
        _window.FileDrop += HandleFileDrop;
    }

    public event EventHandler<PhotoDroppedEventArgs>? PhotoDropped;

    public void Dispose()
    {
        _window.FileDrop -= HandleFileDrop;
    }

    private void HandleFileDrop(object? sender, FileDropEventArgs e)
    {
        if (e.Files.Length == NoFiles)
        {
            return;
        }

        var droppedPhoto = new PhotoDroppedEventArgs(e.Files[FirstFileIndex]);
        PhotoDropped?.Invoke(this, droppedPhoto);
    }
}
