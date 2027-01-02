using System;
using Bastion.Client.Platform;
using Bastion.Domain.Tests.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestPngPixelData
{
    private const int Side = 100;
    private const int MaximumByteCount = Side * Side * 9;
    private const int SplitPosition = 20;
    private const int FirstDataChunkOffset = 33;
    private const int FirstChunkTypeOffset = 37;
    private const int EndChunkLength = 12;
    private const byte OtherValue = 1;

    private static readonly ImageSize _size = new(Side, Side);
    private static readonly byte[] _otherCompressionType = "CgBI"u8.ToArray();

    [Theory]
    [InlineData(MaximumByteCount, true)]
    [InlineData(MaximumByteCount + 1, false)]
    public void IsWithinSize_AnyContent_ComparesWithTheSizeInPixels(int byteCount, bool isExpectedWithin)
    {
        byte[] png = CreatePng(PngSampleFactory.Compress(new byte[byteCount]));

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.Equal(isExpectedWithin, isWithinSize);
    }

    [Theory]
    [InlineData(MaximumByteCount, true)]
    [InlineData(MaximumByteCount + 1, false)]
    public void IsWithinSize_ContentInTwoChunks_JoinsThem(int byteCount, bool isExpectedWithin)
    {
        byte[] content = PngSampleFactory.Compress(new byte[byteCount]);
        byte[] png = CreatePng(content[..SplitPosition], content[SplitPosition..]);

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.Equal(isExpectedWithin, isWithinSize);
    }

    [Fact]
    public void IsWithinSize_BytesAfterTheEnd_IgnoresThem()
    {
        byte[] png = [.. PngSampleFactory.Create(Side, Side), OtherValue];

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.True(isWithinSize);
    }

    [Fact]
    public void IsWithinSize_AnotherWayOfCompressing_ReturnsFalse()
    {
        byte[] png = PngSampleFactory.Create(Side, Side);
        _otherCompressionType.CopyTo(png, FirstChunkTypeOffset);

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.False(isWithinSize);
    }

    [Theory]
    [InlineData(OtherValue)]
    [InlineData(byte.MaxValue)]
    public void IsWithinSize_ChunkWithAnImpossibleLength_ReturnsFalse(byte lengthStart)
    {
        byte[] png = PngSampleFactory.Create(Side, Side);
        png[FirstDataChunkOffset] = lengthStart;

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.False(isWithinSize);
    }

    [Fact]
    public void IsWithinSize_WithoutTheEnd_ReturnsFalse()
    {
        byte[] png = PngSampleFactory.Create(Side, Side)[..^EndChunkLength];

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.False(isWithinSize);
    }

    [Fact]
    public void IsWithinSize_ContentThatDoesNotDecompress_ReturnsFalse()
    {
        byte[] png = CreatePng(new byte[MaximumByteCount]);

        bool isWithinSize = PngPixelData.IsWithinSize(png, _size);

        Assert.False(isWithinSize);
    }

    private static byte[] CreatePng(params byte[][] pixelChunks)
    {
        return PngSampleFactory.CreateWithPixels(Side, Side, pixelChunks);
    }
}
