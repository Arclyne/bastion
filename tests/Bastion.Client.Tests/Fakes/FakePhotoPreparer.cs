using Bastion.Client.Screens;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakePhotoPreparer : IPhotoPreparer
{
    private static readonly byte[] _samplePng = [0x89, 0x50, 0x4E, 0x47];

    public FakePhotoPreparer()
    {
        NextPhoto = PreparedPhoto.Ready(_samplePng);
        PreparedFilePath = string.Empty;
    }

    public PreparedPhoto NextPhoto { get; set; }

    public string PreparedFilePath { get; private set; }

    public PreparedPhoto Prepare(string filePath)
    {
        PreparedFilePath = filePath;
        return NextPhoto;
    }
}
