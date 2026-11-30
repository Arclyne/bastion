using System;
using Bastion.Client.Screens;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakePhotoDropSource : IPhotoDropSource
{
    public event EventHandler<PhotoDroppedEventArgs>? PhotoDropped;

    public bool HasListeners => PhotoDropped is not null;

    public void DropPhoto(string filePath)
    {
        var droppedPhoto = new PhotoDroppedEventArgs(filePath);
        PhotoDropped?.Invoke(this, droppedPhoto);
    }
}
