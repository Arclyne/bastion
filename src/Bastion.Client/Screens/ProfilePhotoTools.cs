using System;

namespace Bastion.Client.Screens;

public sealed record ProfilePhotoTools
{
    public ProfilePhotoTools(IPhotoDropSource drops, IPhotoPreparer preparer)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(preparer);

        Drops = drops;
        Preparer = preparer;
    }

    public IPhotoDropSource Drops { get; }

    public IPhotoPreparer Preparer { get; }
}
