using Bastion.Client.Screens;

namespace Bastion.Client.Tests.Fakes;

public static class PhotoToolsSampleFactory
{
    public static ProfilePhotoTools Create()
    {
        return new ProfilePhotoTools(new FakePhotoDropSource(), new FakePhotoPreparer());
    }
}
