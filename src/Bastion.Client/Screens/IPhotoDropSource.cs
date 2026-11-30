using System;

namespace Bastion.Client.Screens;

public interface IPhotoDropSource
{
    event EventHandler<PhotoDroppedEventArgs>? PhotoDropped;
}
