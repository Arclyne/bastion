using Bastion.Client.Platform;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestJpegOrientationReader
{
    private const int TurnedRightOrientation = 6;

    private static readonly byte[] _jpegWithoutExif = [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02];

    private static readonly byte[] _jpegTurnedRight =
    [
        0xFF, 0xD8,
        0xFF, 0xE1, 0x00, 0x22,
        0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
        0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
        0x00, 0x01,
        0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, 0x06, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00,
        0xFF, 0xDA, 0x00, 0x02,
    ];

    private static readonly byte[] _notJpeg = [0x89, 0x50, 0x4E, 0x47];

    [Fact]
    public void ReadOrientation_ExifTurnedRight_ReturnsSix()
    {
        int orientation = JpegOrientationReader.ReadOrientation(_jpegTurnedRight);

        Assert.Equal(TurnedRightOrientation, orientation);
    }

    [Fact]
    public void ReadOrientation_NoExif_ReturnsUpright()
    {
        int orientation = JpegOrientationReader.ReadOrientation(_jpegWithoutExif);

        Assert.Equal(JpegOrientationReader.UprightOrientation, orientation);
    }

    [Fact]
    public void ReadOrientation_NotJpeg_ReturnsUpright()
    {
        int orientation = JpegOrientationReader.ReadOrientation(_notJpeg);

        Assert.Equal(JpegOrientationReader.UprightOrientation, orientation);
    }
}
