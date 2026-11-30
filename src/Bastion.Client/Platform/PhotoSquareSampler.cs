using System;

namespace Bastion.Client.Platform;

public static class PhotoSquareSampler
{
    public const int ChannelCount = 4;

    private const int RedChannel = 0;
    private const int GreenChannel = 1;
    private const int BlueChannel = 2;
    private const int AlphaChannel = 3;
    private const int MaximumSamplesPerAxis = 4;
    private const int MinimumSamplesPerAxis = 1;
    private const float PixelCenter = 0.5f;
    private const float Half = 0.5f;
    private const float MaximumChannelValue = 255f;
    private const int MirroredOrientation = 2;
    private const int TurnedHalfOrientation = 3;
    private const int FlippedOrientation = 4;
    private const int TransposedOrientation = 5;
    private const int TurnedRightOrientation = 6;
    private const int TransversedOrientation = 7;
    private const int TurnedLeftOrientation = 8;

    public static byte[] SampleRoundSquare(SourcePixels source, int side)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(side);

        bool isQuarterTurn = source.Orientation >= TransposedOrientation;
        int uprightWidth = isQuarterTurn ? source.Height : source.Width;
        int uprightHeight = isQuarterTurn ? source.Width : source.Height;
        int squareSide = Math.Min(uprightWidth, uprightHeight);
        float outputSide = side;
        var square = new SquareWindow
        {
            OriginX = (uprightWidth - squareSide) * Half,
            OriginY = (uprightHeight - squareSide) * Half,
            Scale = squareSide / outputSide,
            UprightWidth = uprightWidth,
            UprightHeight = uprightHeight,
        };
        int samplesPerAxis = CountSamplesPerAxis(square.Scale);
        byte[] output = new byte[side * side * ChannelCount];
        for (int row = 0; row < side; row++)
        {
            for (int column = 0; column < side; column++)
            {
                var outputPixel = new OutputPixel(column, row, side);
                WritePixel(source, square, samplesPerAxis, outputPixel, output);
            }
        }

        return output;
    }

    private static int CountSamplesPerAxis(float scale)
    {
        double neededSamples = Math.Ceiling(scale);
        int samples = (int)neededSamples;
        return Math.Clamp(samples, MinimumSamplesPerAxis, MaximumSamplesPerAxis);
    }

    private static void WritePixel(
        SourcePixels source,
        SquareWindow square,
        int samplesPerAxis,
        OutputPixel outputPixel,
        byte[] output)
    {
        float red = 0;
        float green = 0;
        float blue = 0;
        float alpha = 0;
        for (int sampleRow = 0; sampleRow < samplesPerAxis; sampleRow++)
        {
            for (int sampleColumn = 0; sampleColumn < samplesPerAxis; sampleColumn++)
            {
                float offsetX = (sampleColumn + PixelCenter) / samplesPerAxis;
                float offsetY = (sampleRow + PixelCenter) / samplesPerAxis;
                float squareX = square.OriginX + ((outputPixel.Column + offsetX) * square.Scale);
                float squareY = square.OriginY + ((outputPixel.Row + offsetY) * square.Scale);
                int uprightX = ToUprightIndex(squareX, square.UprightWidth);
                int uprightY = ToUprightIndex(squareY, square.UprightHeight);
                int sourceIndex = FindSourceIndex(source, uprightX, uprightY);
                red += source.Rgba[sourceIndex + RedChannel];
                green += source.Rgba[sourceIndex + GreenChannel];
                blue += source.Rgba[sourceIndex + BlueChannel];
                alpha += source.Rgba[sourceIndex + AlphaChannel];
            }
        }

        float sampleCount = samplesPerAxis * samplesPerAxis;
        float coverage = MeasureCircleCoverage(outputPixel);
        int outputIndex = ((outputPixel.Row * outputPixel.Side) + outputPixel.Column) * ChannelCount;
        output[outputIndex + RedChannel] = ToChannel(red / sampleCount);
        output[outputIndex + GreenChannel] = ToChannel(green / sampleCount);
        output[outputIndex + BlueChannel] = ToChannel(blue / sampleCount);
        output[outputIndex + AlphaChannel] = ToChannel(alpha / sampleCount * coverage);
    }

    private static int ToUprightIndex(float coordinate, int length)
    {
        double floor = Math.Floor(coordinate);
        int index = (int)floor;
        return Math.Clamp(index, 0, length - 1);
    }

    private static int FindSourceIndex(SourcePixels source, int uprightX, int uprightY)
    {
        int lastColumn = source.Width - 1;
        int lastRow = source.Height - 1;
        (int sourceX, int sourceY) = source.Orientation switch
        {
            MirroredOrientation => (lastColumn - uprightX, uprightY),
            TurnedHalfOrientation => (lastColumn - uprightX, lastRow - uprightY),
            FlippedOrientation => (uprightX, lastRow - uprightY),
            TransposedOrientation => (uprightY, uprightX),
            TurnedRightOrientation => (uprightY, lastRow - uprightX),
            TransversedOrientation => (lastColumn - uprightY, lastRow - uprightX),
            TurnedLeftOrientation => (lastColumn - uprightY, uprightX),
            _ => (uprightX, uprightY),
        };
        return ((sourceY * source.Width) + sourceX) * ChannelCount;
    }

    private static float MeasureCircleCoverage(OutputPixel outputPixel)
    {
        float radius = outputPixel.Side * Half;
        float distanceX = outputPixel.Column + PixelCenter - radius;
        float distanceY = outputPixel.Row + PixelCenter - radius;
        float distance = MathF.Sqrt((distanceX * distanceX) + (distanceY * distanceY));
        return Math.Clamp(radius - distance + Half, 0f, 1f);
    }

    private static byte ToChannel(float value)
    {
        float rounded = MathF.Round(Math.Clamp(value, 0f, MaximumChannelValue));
        byte channel = (byte)rounded;
        return channel;
    }

    private readonly record struct OutputPixel(int Column, int Row, int Side);

    private sealed record SquareWindow
    {
        public required float OriginX { get; init; }

        public required float OriginY { get; init; }

        public required float Scale { get; init; }

        public required int UprightWidth { get; init; }

        public required int UprightHeight { get; init; }
    }
}
