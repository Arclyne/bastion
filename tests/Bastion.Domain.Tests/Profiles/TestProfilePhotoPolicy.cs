using System;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestProfilePhotoPolicy
{
    private const int SmallSide = 128;
    private const int PngLetterIndex = 1;
    private const byte CorruptedByte = 0;
    private const int ShortLength = 4;
    private const string NotGeneratedFileName = "../../etc/passwd.png";
    private const string JpegFileName = "0123456789abcdef0123456789abcdef.jpg";

    private static readonly Guid _photoGuid = new Guid("0123456789abcdef0123456789abcdef");

    [Fact]
    public void IsValidPhoto_SquarePngOfTheExpectedSize_ReturnsTrue()
    {
        byte[] photo = PngSampleFactory.Create(ProfilePhotoPolicy.SidePixels, ProfilePhotoPolicy.SidePixels);

        bool isValid = ProfilePhotoPolicy.IsValidPhoto(photo);

        Assert.True(isValid);
    }

    [Fact]
    public void IsValidPhoto_SmallerPng_ReturnsFalse()
    {
        byte[] photo = PngSampleFactory.Create(SmallSide, SmallSide);

        bool isValid = ProfilePhotoPolicy.IsValidPhoto(photo);

        Assert.False(isValid);
    }

    [Fact]
    public void IsValidPhoto_NotPng_ReturnsFalse()
    {
        byte[] photo = PngSampleFactory.Create(ProfilePhotoPolicy.SidePixels, ProfilePhotoPolicy.SidePixels);
        photo[PngLetterIndex] = CorruptedByte;

        bool isValid = ProfilePhotoPolicy.IsValidPhoto(photo);

        Assert.False(isValid);
    }

    [Fact]
    public void IsValidPhoto_LargerThanAllowed_ReturnsFalse()
    {
        byte[] header = PngSampleFactory.Create(ProfilePhotoPolicy.SidePixels, ProfilePhotoPolicy.SidePixels);
        byte[] photo = new byte[ProfilePhotoPolicy.MaximumByteCount + 1];
        header.CopyTo(photo, index: 0);

        bool isValid = ProfilePhotoPolicy.IsValidPhoto(photo);

        Assert.False(isValid);
    }

    [Fact]
    public void IsValidPhoto_ShorterThanTheHeader_ReturnsFalse()
    {
        byte[] photo = new byte[ShortLength];

        bool isValid = ProfilePhotoPolicy.IsValidPhoto(photo);

        Assert.False(isValid);
    }

    [Fact]
    public void CreateFileName_Guid_IsAValidFileName()
    {
        string fileName = ProfilePhotoPolicy.CreateFileName(_photoGuid);

        Assert.True(ProfilePhotoPolicy.IsValidFileName(fileName));
    }

    [Fact]
    public void IsValidFileName_PathOutsideTheFolder_ReturnsFalse()
    {
        bool isValid = ProfilePhotoPolicy.IsValidFileName(NotGeneratedFileName);

        Assert.False(isValid);
    }

    [Fact]
    public void IsValidFileName_OtherExtension_ReturnsFalse()
    {
        bool isValid = ProfilePhotoPolicy.IsValidFileName(JpegFileName);

        Assert.False(isValid);
    }

    [Fact]
    public void ToPhotoId_GeneratedFileName_DropsTheExtension()
    {
        string fileName = ProfilePhotoPolicy.CreateFileName(_photoGuid);

        string photoId = ProfilePhotoPolicy.ToPhotoId(fileName);

        Assert.Equal(ProfilePhotoPolicy.PhotoIdLength, photoId.Length);
    }
}
