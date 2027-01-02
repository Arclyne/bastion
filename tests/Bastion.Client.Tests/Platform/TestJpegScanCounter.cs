using Bastion.Client.Platform;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestJpegScanCounter
{
    private const int NoScans = 0;
    private const int OneScan = 1;
    private const int TwoScans = 2;

    private static readonly byte[] _start = [0xFF, 0xD8];
    private static readonly byte[] _scan = [0xFF, 0xDA, 0x00, 0x03, 0x01, 0x12, 0x34];
    private static readonly byte[] _table = [0xFF, 0xC4, 0x00, 0x04, 0x08, 0x00];
    private static readonly byte[] _end = [0xFF, 0xD9];
    private static readonly byte[] _pixelsWithEscapedByte = [0xFF, 0x00, 0xFF, 0xFF, 0x00, 0x56];
    private static readonly byte[] _restart = [0xFF, 0xD0, 0xFF, 0xFF, 0xD7, 0x78];
    private static readonly byte[] _afterTheEnd = [0x00, 0x00];

    private static readonly byte[] _thumbnail =
    [
        0xFF, 0xE1, 0x00, 0x0A, 0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0xFF, 0xDA, 0x00,
    ];

    [Fact]
    public void CountScans_ScansWithATableBetween_CountsBoth()
    {
        byte[] jpeg = [.. _start, .. _table, .. _scan, .. _table, .. _scan, .. _end];

        int scanCount = JpegScanCounter.CountScans(jpeg);

        Assert.Equal(TwoScans, scanCount);
    }

    [Fact]
    public void CountScans_EscapedBytesAndRestarts_FindsTheNextScan()
    {
        byte[] jpeg = [.. _start, .. _scan, .. _pixelsWithEscapedByte, .. _restart, .. _scan, .. _end];

        int scanCount = JpegScanCounter.CountScans(jpeg);

        Assert.Equal(TwoScans, scanCount);
    }

    [Fact]
    public void CountScans_ThumbnailInsideASegment_CountsOnlyThePhoto()
    {
        byte[] jpeg = [.. _start, .. _thumbnail, .. _scan, .. _end];

        int scanCount = JpegScanCounter.CountScans(jpeg);

        Assert.Equal(OneScan, scanCount);
    }

    [Fact]
    public void CountScans_BytesAfterTheEnd_CountsOnlyThePhoto()
    {
        byte[] jpeg = [.. _start, .. _scan, .. _end, .. _afterTheEnd, .. _scan];

        int scanCount = JpegScanCounter.CountScans(jpeg);

        Assert.Equal(OneScan, scanCount);
    }

    [Fact]
    public void CountScans_OnlyTheStart_ReturnsZero()
    {
        int scanCount = JpegScanCounter.CountScans(_start);

        Assert.Equal(NoScans, scanCount);
    }
}
