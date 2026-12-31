using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestProfilePhotoPolicy
{
    private const int SmallSide = 128;
    private const int PngLetterIndex = 1;
    private const byte CorruptedByte = 0;
    private const int ShortLength = 4;
    private const int RowLength = 1 + (ProfilePhotoPolicy.SidePixels * 4);
    private const int PixelDataLength = RowLength * ProfilePhotoPolicy.SidePixels;
    private const int EmptyChunkLength = 12;
    private const int EmptyChunkCount = ProfilePhotoPolicy.MaximumByteCount / EmptyChunkLength;
    private const string NotGeneratedFileName = "../../etc/passwd.png";
    private const string JpegFileName = "0123456789abcdef0123456789abcdef.jpg";
    private const int RandomSeed = 7;
    private const byte NoFilter = 0;
    private const int NotFound = -1;

    private static readonly Guid _photoGuid = new("0123456789abcdef0123456789abcdef");
    private static readonly byte[] _hiddenText = "<script>"u8.ToArray();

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
        byte[] rows = new byte[ProfilePhotoPolicy.SidePixels * RowLength];
        byte[] pixels = PngSampleFactory.Compress(rows);
        IEnumerable<byte[]> emptyChunks = Enumerable.Repeat(Array.Empty<byte>(), EmptyChunkCount);
        byte[] photo = PngSampleFactory.CreateWithPixels(
            ProfilePhotoPolicy.SidePixels,
            ProfilePhotoPolicy.SidePixels,
            [pixels, .. emptyChunks]);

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
    public void Rebuild_ValidPhoto_KeepsThePixels()
    {
        byte[] pixels = CreateRandomPixels();
        byte[] photo = CreatePhoto(PngSampleFactory.Compress(pixels));

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Lookup<byte[]> rebuiltPixels = PngPhotoContent.ReadPixels(rebuiltPhoto.GetValue());
        Assert.Equal(pixels, rebuiltPixels.GetValue());
    }

    [Fact]
    public void Rebuild_TextHiddenAfterThePixels_DropsTheText()
    {
        byte[] pixels = PngSampleFactory.Compress(new byte[PixelDataLength]);
        byte[] photo = CreatePhoto([.. pixels, .. _hiddenText]);

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Assert.Equal(NotFound, rebuiltPhoto.GetValue().AsSpan().IndexOf(_hiddenText));
    }

    [Fact]
    public void Rebuild_OtherChecksum_WritesTheRightOne()
    {
        byte[] photo = CreatePhoto(PngSampleFactory.Compress(new byte[PixelDataLength]));
        byte[] expectedPhoto = PngPhotoContent.Write(new byte[PixelDataLength]);
        photo[^1] = byte.MaxValue;

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Assert.Equal(expectedPhoto, rebuiltPhoto.GetValue());
    }

    [Fact]
    public void Rebuild_PixelsThatDoNotCompress_IsStillAValidPhoto()
    {
        byte[] photo = CreatePhoto(PngSampleFactory.Compress(CreateRandomPixels()));

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Assert.True(ProfilePhotoPolicy.IsValidPhoto(rebuiltPhoto.GetValue()));
    }

    [Fact]
    public void Rebuild_LargerThanAllowed_IsMissing()
    {
        byte[] pixels = PngSampleFactory.Compress(new byte[PixelDataLength]);
        byte[] photo = CreatePhoto([.. pixels, .. new byte[ProfilePhotoPolicy.MaximumByteCount]]);

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Assert.False(rebuiltPhoto.IsFound);
    }

    [Fact]
    public void Rebuild_SmallerPng_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(SmallSide, SmallSide);

        Lookup<byte[]> rebuiltPhoto = ProfilePhotoPolicy.Rebuild(photo);

        Assert.False(rebuiltPhoto.IsFound);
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

    private static byte[] CreatePhoto(byte[] compressedPixels)
    {
        const int Side = ProfilePhotoPolicy.SidePixels;
        return PngSampleFactory.CreateWithPixels(Side, Side, [compressedPixels]);
    }

    private static byte[] CreateRandomPixels()
    {
        byte[] pixels = new byte[PixelDataLength];
        var random = new Random(RandomSeed);
        random.NextBytes(pixels);
        for (int rowStart = 0; rowStart < PixelDataLength; rowStart += RowLength)
        {
            pixels[rowStart] = NoFilter;
        }

        return pixels;
    }
}
