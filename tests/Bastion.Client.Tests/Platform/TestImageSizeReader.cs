using Bastion.Client.Platform;
using Bastion.Domain.Common;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestImageSizeReader
{
    private static readonly byte[] _png =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x07, 0x80,
        0x00, 0x00, 0x04, 0x38,
    ];

    private static readonly byte[] _pngWithAnotherChunkFirst =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x04, 0x43, 0x67, 0x42, 0x49,
        0x00, 0x00, 0x00, 0x64,
        0x00, 0x00, 0x00, 0x64,
    ];

    private static readonly byte[] _jpegWithTableFirst =
    [
        0xFF, 0xD8,
        0xFF, 0xC4, 0x00, 0x07, 0x08, 0x00, 0x01, 0x00, 0x01,
        0xFF, 0xC2, 0x00, 0x07, 0x08, 0x04, 0x38, 0x07, 0x80,
        0xFF, 0xDA, 0x00, 0x02,
    ];

    private static readonly byte[] _jpegWithFilling =
    [
        0xFF, 0xD8,
        0xFF, 0xFF, 0xFF, 0xC4, 0x00, 0x07, 0x08, 0x00, 0x01, 0x00, 0x01,
        0x00, 0x00, 0x00,
        0xFF, 0xC2, 0x00, 0x07, 0x08, 0x04, 0x38, 0x07, 0x80,
    ];

    private static readonly byte[] _jpegWithoutFrame = [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02];

    private static readonly byte[] _jpegWithFrameAfterThePixels =
    [
        0xFF, 0xD8,
        0xFF, 0xDA, 0x00, 0x02,
        0xFF, 0xC0, 0x00, 0x07, 0x08, 0x04, 0x38, 0x07, 0x80,
    ];

    private static readonly byte[] _jpegWithSegmentPastTheEnd =
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0xFF, 0x08, 0x04, 0x38, 0x07, 0x80,
    ];

    private static readonly byte[] _jpegWithEmptySegment =
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x00, 0x08, 0x04, 0x38, 0x07, 0x80,
    ];

    private static readonly byte[] _webp = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];

    private static readonly ImageSize _fullHd = new(1920, 1080);

    public static TheoryData<byte[]> DamagedJpegs =>
    [
        _jpegWithoutFrame,
        _jpegWithFrameAfterThePixels,
        _jpegWithSegmentPastTheEnd,
        _jpegWithEmptySegment,
    ];

    [Fact]
    public void ReadSize_Png_ReadsWidthAndHeight()
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(_png);

        Assert.Equal(_fullHd, size.GetValue());
    }

    [Fact]
    public void ReadSize_JpegWithTableFirst_ReadsTheFrame()
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(_jpegWithTableFirst);

        Assert.Equal(_fullHd, size.GetValue());
    }

    [Theory]
    [MemberData(nameof(DamagedJpegs))]
    public void ReadSize_JpegWithoutAUsableFrame_IsMissing(byte[] damagedJpeg)
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(damagedJpeg);

        Assert.False(size.IsFound);
    }

    [Fact]
    public void ReadSize_PngCutInTheHeader_IsMissing()
    {
        byte[] cutPng = _png[..^1];

        Lookup<ImageSize> size = ImageSizeReader.ReadSize(cutPng);

        Assert.False(size.IsFound);
    }

    [Fact]
    public void ReadSize_PngWithAnotherChunkFirst_IsMissing()
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(_pngWithAnotherChunkFirst);

        Assert.False(size.IsFound);
    }

    [Fact]
    public void ReadSize_JpegWithFillingBetweenSegments_ReadsTheFrame()
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(_jpegWithFilling);

        Assert.Equal(_fullHd, size.GetValue());
    }

    [Fact]
    public void ReadSize_AnotherFormat_IsMissing()
    {
        Lookup<ImageSize> size = ImageSizeReader.ReadSize(_webp);

        Assert.False(size.IsFound);
    }

    [Theory]
    [InlineData(8192, 6144, false)]
    [InlineData(12000, 9000, true)]
    [InlineData(16384, 1000, false)]
    [InlineData(16385, 1000, true)]
    [InlineData(1000, 16385, true)]
    [InlineData(4294967295, 4294967295, true)]
    public void IsTooLarge_AnySize_ComparesWithTheLimits(long width, long height, bool isExpectedTooLarge)
    {
        var size = new ImageSize(width, height);

        Assert.Equal(isExpectedTooLarge, size.IsTooLarge);
    }
}
