using System.Linq;
using Bastion.Client.Platform;
using Bastion.Client.Screens;
using Bastion.Domain.Tests.Profiles;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestImageFileCheck
{
    private const int Side = 100;
    private const int TooLongSide = 20_000;
    private const int BombByteCount = 1024 * 1024;
    private const byte OrdinaryFrame = 0xC0;
    private const byte ProgressiveFrame = 0xC2;

    private static readonly byte[] _jpegStart = [0xFF, 0xD8];
    private static readonly byte[] _jpegScan = [0xFF, 0xDA, 0x00, 0x02];
    private static readonly byte[] _jpegEnd = [0xFF, 0xD9];

    [Theory]
    [InlineData(OrdinaryFrame, 4, PhotoDefect.None)]
    [InlineData(OrdinaryFrame, 5, PhotoDefect.Unreadable)]
    [InlineData(ProgressiveFrame, 20, PhotoDefect.None)]
    [InlineData(ProgressiveFrame, 21, PhotoDefect.Unreadable)]
    public void FindDefect_Jpeg_LimitsTheScansByKind(byte frameMarker, int scanCount, PhotoDefect expectedDefect)
    {
        byte[] jpegFrame = [0xFF, frameMarker, 0x00, 0x07, 0x08, 0x00, Side, 0x00, Side];
        byte[] scans = [.. Enumerable.Repeat(_jpegScan, scanCount).SelectMany(scan => scan)];
        byte[] jpeg = [.. _jpegStart, .. jpegFrame, .. scans, .. _jpegEnd];

        PhotoDefect defect = ImageFileCheck.FindDefect(jpeg);

        Assert.Equal(expectedDefect, defect);
    }

    [Fact]
    public void FindDefect_Png_ReturnsNone()
    {
        byte[] png = PngSampleFactory.Create(Side, Side);

        PhotoDefect defect = ImageFileCheck.FindDefect(png);

        Assert.Equal(PhotoDefect.None, defect);
    }

    [Fact]
    public void FindDefect_PngWithMoreContentThanItsSize_ReturnsUnreadable()
    {
        byte[] content = PngSampleFactory.Compress(new byte[BombByteCount]);
        byte[] png = PngSampleFactory.CreateWithPixels(Side, Side, [content]);

        PhotoDefect defect = ImageFileCheck.FindDefect(png);

        Assert.Equal(PhotoDefect.Unreadable, defect);
    }

    [Fact]
    public void FindDefect_PngTooWide_ReturnsTooManyPixels()
    {
        byte[] png = PngSampleFactory.CreateWithPixels(TooLongSide, Side, []);

        PhotoDefect defect = ImageFileCheck.FindDefect(png);

        Assert.Equal(PhotoDefect.TooManyPixels, defect);
    }

    [Fact]
    public void FindDefect_NotAnImage_ReturnsUnreadable()
    {
        PhotoDefect defect = ImageFileCheck.FindDefect(_jpegScan);

        Assert.Equal(PhotoDefect.Unreadable, defect);
    }
}
