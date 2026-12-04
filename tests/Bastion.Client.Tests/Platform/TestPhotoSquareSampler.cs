using Bastion.Client.Platform;
using Xunit;

namespace Bastion.Client.Tests.Platform;

public sealed class TestPhotoSquareSampler
{
    private const int Side = 8;
    private const int WideWidth = 4;
    private const int WideHeight = 2;
    private const byte Opaque = 255;
    private const byte Transparent = 0;
    private const byte Red = 200;
    private const byte Blue = 90;
    private const int AlphaChannel = 3;
    private const int RedChannel = 0;
    private const int BlueChannel = 2;
    private const int CornerIndex = 0;
    private const int TurnedRightOrientation = 6;
    private const int OutputSide = 2;

    [Fact]
    public void SampleRoundSquare_AnySource_ReturnsTheRequestedSide()
    {
        SourcePixels source = CreateSolid(Side, Side, JpegOrientationReader.UprightOrientation);

        byte[] output = PhotoSquareSampler.SampleRoundSquare(source, Side);

        Assert.Equal(Side * Side * PhotoSquareSampler.ChannelCount, output.Length);
    }

    [Fact]
    public void SampleRoundSquare_Corner_IsTransparent()
    {
        SourcePixels source = CreateSolid(Side, Side, JpegOrientationReader.UprightOrientation);

        byte[] output = PhotoSquareSampler.SampleRoundSquare(source, Side);

        Assert.Equal(Transparent, output[CornerIndex + AlphaChannel]);
    }

    [Fact]
    public void SampleRoundSquare_Center_KeepsTheSourceColor()
    {
        SourcePixels source = CreateSolid(Side, Side, JpegOrientationReader.UprightOrientation);
        const int CenterIndex = ((Side / 2 * Side) + (Side / 2)) * PhotoSquareSampler.ChannelCount;

        byte[] output = PhotoSquareSampler.SampleRoundSquare(source, Side);

        Assert.Equal(Red, output[CenterIndex + RedChannel]);
    }

    [Fact]
    public void SampleRoundSquare_WidePhoto_KeepsTheCenter()
    {
        SourcePixels source = CreateBlueCenteredStripe();

        byte[] output = PhotoSquareSampler.SampleRoundSquare(source, OutputSide);

        Assert.Equal(Blue, output[BlueChannel]);
    }

    [Fact]
    public void SampleRoundSquare_TurnedRight_SwapsWidthAndHeight()
    {
        SourcePixels source = CreateSolid(WideWidth, WideHeight, TurnedRightOrientation);

        byte[] output = PhotoSquareSampler.SampleRoundSquare(source, Side);

        Assert.Equal(Red, output[(((Side / 2 * Side) + (Side / 2)) * PhotoSquareSampler.ChannelCount) + RedChannel]);
    }

    private static SourcePixels CreateSolid(int width, int height, int orientation)
    {
        byte[] rgba = new byte[width * height * PhotoSquareSampler.ChannelCount];
        for (int index = 0; index < rgba.Length; index += PhotoSquareSampler.ChannelCount)
        {
            rgba[index + RedChannel] = Red;
            rgba[index + AlphaChannel] = Opaque;
        }

        return new SourcePixels
        {
            Rgba = rgba,
            Width = width,
            Height = height,
            Orientation = orientation,
        };
    }

    private static SourcePixels CreateBlueCenteredStripe()
    {
        SourcePixels source = CreateSolid(WideWidth, WideHeight, JpegOrientationReader.UprightOrientation);
        for (int row = 0; row < WideHeight; row++)
        {
            for (int column = 1; column < WideWidth - 1; column++)
            {
                int index = ((row * WideWidth) + column) * PhotoSquareSampler.ChannelCount;
                source.Rgba[index + RedChannel] = Transparent;
                source.Rgba[index + BlueChannel] = Blue;
            }
        }

        return source;
    }
}
