using System;
using System.IO;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Bastion.Server.Adapters.Profiles;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Profiles;

public sealed class TestProfilePhotoFolder : IDisposable
{
    private const string FolderPrefix = "bastion-photos-";
    private const int BufferSize = 4096;

    private static readonly byte[] _photo = [1, 2, 3, 4, 5];

    private static readonly string _fileName =
        ProfilePhotoPolicy.CreateFileName(new Guid("0123456789abcdef0123456789abcdef"));

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory(FolderPrefix);
    private readonly ProfilePhotoFolder _photoFolder;

    public TestProfilePhotoFolder()
    {
        _photoFolder = new ProfilePhotoFolder(_directory.FullName);
    }

    public void Dispose()
    {
        _directory.Delete(recursive: true);
    }

    [Fact]
    public void Read_WrittenPhoto_ReturnsItsBytes()
    {
        _photoFolder.Write(_fileName, _photo);

        Lookup<byte[]> foundPhoto = _photoFolder.Read(_fileName);

        Assert.Equal(_photo, foundPhoto.GetValue());
    }

    [Fact]
    public void Read_PhotoBeingDeleted_ReturnsItsBytes()
    {
        _photoFolder.Write(_fileName, _photo);
        string filePath = Path.Combine(_directory.FullName, _fileName);
        using var deletion = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.DeleteOnClose);

        Lookup<byte[]> foundPhoto = _photoFolder.Read(_fileName);

        Assert.Equal(_photo, foundPhoto.GetValue());
    }

    [Fact]
    public void Read_DeletedPhoto_IsMissing()
    {
        _photoFolder.Write(_fileName, _photo);
        _photoFolder.Delete(_fileName);

        Lookup<byte[]> foundPhoto = _photoFolder.Read(_fileName);

        Assert.False(foundPhoto.IsFound);
    }
}
