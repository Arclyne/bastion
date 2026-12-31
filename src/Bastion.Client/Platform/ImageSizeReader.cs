using System;
using System.Buffers.Binary;
using Bastion.Domain.Common;

namespace Bastion.Client.Platform;

public static class ImageSizeReader
{
    private const int PngWidthOffset = 16;
    private const int PngHeightOffset = 20;
    private const int PngHeaderLength = 24;
    private const int FrameHeightOffset = 1;
    private const int FrameWidthOffset = 3;
    private const int FrameHeaderLength = 5;
    private const byte FirstFrameMarker = 0xC0;
    private const byte LastFrameMarker = 0xCF;
    private const byte HuffmanTableMarker = 0xC4;
    private const byte ReservedMarker = 0xC8;
    private const byte ArithmeticTableMarker = 0xCC;

    private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static Lookup<ImageSize> ReadSize(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);

        ReadOnlySpan<byte> bytes = image;
        if (bytes.StartsWith(_pngSignature) && bytes.Length >= PngHeaderLength)
        {
            long pngWidth = BinaryPrimitives.ReadUInt32BigEndian(bytes[PngWidthOffset..]);
            long pngHeight = BinaryPrimitives.ReadUInt32BigEndian(bytes[PngHeightOffset..]);
            return Lookup.Found(new ImageSize(pngWidth, pngHeight));
        }

        ReadOnlySpan<byte> frameHeader = JpegSegments.FindFirst(bytes, IsFrameMarker);
        if (frameHeader.Length < FrameHeaderLength)
        {
            return Lookup.Missing<ImageSize>("The file is not a PNG or a JPG photo.");
        }

        long height = BinaryPrimitives.ReadUInt16BigEndian(frameHeader[FrameHeightOffset..]);
        long width = BinaryPrimitives.ReadUInt16BigEndian(frameHeader[FrameWidthOffset..]);
        return Lookup.Found(new ImageSize(width, height));
    }

    private static bool IsFrameMarker(byte marker)
    {
        bool isTableMarker = marker is HuffmanTableMarker or ReservedMarker or ArithmeticTableMarker;
        return marker is >= FirstFrameMarker and <= LastFrameMarker && !isTableMarker;
    }
}
