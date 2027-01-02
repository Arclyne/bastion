using System;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestPngPhotoContent
{
    private const int Side = ProfilePhotoPolicy.SidePixels;
    private const int RowLength = 1 + (Side * 4);
    private const int PixelDataLength = RowLength * Side;
    private const int LastRowStart = PixelDataLength - RowLength;
    private const int HeaderByteCount = 33;
    private const int ChecksumByteCount = 4;
    private const int BitDepthOffset = 24;
    private const int ColorTypeOffset = 25;
    private const int InterlaceOffset = 28;
    private const int SplitPosition = 20;
    private const int EndChunkLength = 12;
    private const int EndTypeOffsetFromTheEnd = 8;
    private const byte OtherValue = 1;
    private const byte LastFilter = 4;
    private const byte UnknownFilter = 5;

    private static readonly byte[] _pixelsThatNeedADictionary = [0x78, 0x20, 0x00, 0x00, 0x00, 0x01, 0x03, 0x00];

    private static readonly byte[] _commentChunk =
    [
        0x00, 0x00, 0x00, 0x01, 0x74, 0x45, 0x58, 0x74, 0x41, 0x00, 0x00, 0x00, 0x00,
    ];

    private static readonly byte[] _publishedEndChunk =
    [
        0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    [Fact]
    public void ReadPixels_EveryPixel_FindsThePixels()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.True(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_PixelsInTwoChunks_FindsThePixels()
    {
        byte[] pixels = PngSampleFactory.Compress(new byte[PixelDataLength]);
        byte[] photo = CreatePhoto(pixels[..SplitPosition], pixels[SplitPosition..]);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.True(foundPixels.IsFound);
    }

    [Theory]
    [InlineData(HeaderByteCount)]
    [InlineData(HeaderByteCount - 1)]
    [InlineData(HeaderByteCount - ChecksumByteCount)]
    public void ReadPixels_OnlyTheHeader_IsMissing(int byteCount)
    {
        byte[] photo = PngSampleFactory.Create(Side, Side)[..byteCount];

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_Empty_IsMissing()
    {
        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels([]);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_CutAtTheEnd_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side)[..^1];

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_BytesAfterTheEnd_IsMissing()
    {
        byte[] photo = [.. PngSampleFactory.Create(Side, Side), OtherValue];

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_CommentAfterThePixels_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);
        byte[] photoWithComment = [.. photo[..^EndChunkLength], .. _commentChunk, .. photo[^EndChunkLength..]];

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photoWithComment);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_LastChunkOfAnotherType_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);
        photo[^EndTypeOffsetFromTheEnd] = OtherValue;

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Theory]
    [InlineData(PixelDataLength - 1)]
    [InlineData(PixelDataLength + 1)]
    public void ReadPixels_OtherPixelCount_IsMissing(int pixelDataLength)
    {
        byte[] pixels = PngSampleFactory.Compress(new byte[pixelDataLength]);
        byte[] photo = CreatePhoto(pixels);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_PixelsThatDoNotDecompress_IsMissing()
    {
        byte[] photo = CreatePhoto(new byte[PixelDataLength]);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_PixelsThatNeedADictionary_IsMissing()
    {
        byte[] photo = CreatePhoto(_pixelsThatNeedADictionary);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_NoPixels_IsMissing()
    {
        byte[] photo = CreatePhoto();

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Theory]
    [InlineData(LastFilter, true)]
    [InlineData(UnknownFilter, false)]
    public void ReadPixels_FilterInTheLastRow_AcceptsOnlyTheKnownOnes(byte filter, bool isExpectedFound)
    {
        byte[] rows = new byte[PixelDataLength];
        rows[LastRowStart] = filter;
        byte[] pixels = PngSampleFactory.Compress(rows);
        byte[] photo = CreatePhoto(pixels);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.Equal(isExpectedFound, foundPixels.IsFound);
    }

    [Theory]
    [InlineData(BitDepthOffset)]
    [InlineData(ColorTypeOffset)]
    [InlineData(InterlaceOffset)]
    public void ReadPixels_AnotherPixelFormat_IsMissing(int changedOffset)
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);
        photo[changedOffset] = OtherValue;

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_ChunkLongerThanTheFile_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);
        photo[HeaderByteCount] = OtherValue;

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void ReadPixels_NegativeChunkLength_IsMissing()
    {
        byte[] photo = PngSampleFactory.Create(Side, Side);
        photo[HeaderByteCount] = byte.MaxValue;

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);

        Assert.False(foundPixels.IsFound);
    }

    [Fact]
    public void Write_Pixels_CanBeReadBack()
    {
        byte[] pixels = new byte[PixelDataLength];
        pixels[LastRowStart] = LastFilter;
        pixels[^1] = OtherValue;

        byte[] photo = PngPhotoContent.Write(pixels);

        Lookup<byte[]> foundPixels = PngPhotoContent.ReadPixels(photo);
        Assert.Equal(pixels, foundPixels.GetValue());
    }

    [Fact]
    public void Write_Pixels_EndsWithThePublishedChunk()
    {
        byte[] photo = PngPhotoContent.Write(new byte[PixelDataLength]);

        Assert.Equal(_publishedEndChunk, photo[^_publishedEndChunk.Length..]);
    }

    [Fact]
    public void Write_PixelsOfAnotherSize_ThrowsArgumentException()
    {
        Action write = () => PngPhotoContent.Write(new byte[PixelDataLength - 1]);

        Assert.Throws<ArgumentException>(write);
    }

    private static byte[] CreatePhoto(params byte[][] pixelChunks)
    {
        return PngSampleFactory.CreateWithPixels(Side, Side, pixelChunks);
    }
}
