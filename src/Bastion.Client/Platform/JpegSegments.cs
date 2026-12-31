using System;
using System.Buffers.Binary;

namespace Bastion.Client.Platform;

public static class JpegSegments
{
    public const byte StartOfScan = 0xDA;
    public const int StartLength = 2;
    public const int MarkerSize = 1;

    private const byte MarkerPrefix = 0xFF;
    private const int SegmentLengthSize = 2;

    private static readonly byte[] _startOfImage = [0xFF, 0xD8];

    public static bool IsJpeg(ReadOnlySpan<byte> bytes)
    {
        return bytes.StartsWith(_startOfImage);
    }

    public static ReadOnlySpan<byte> FindFirst(ReadOnlySpan<byte> bytes, Predicate<byte> isWantedMarker)
    {
        ArgumentNullException.ThrowIfNull(isWantedMarker);

        if (!IsJpeg(bytes))
        {
            return [];
        }

        int markerPosition = FindMarker(bytes, StartLength);
        while (HasSegmentLength(bytes, markerPosition))
        {
            byte marker = bytes[markerPosition];
            int lengthPosition = markerPosition + MarkerSize;
            int segmentLength = BinaryPrimitives.ReadUInt16BigEndian(bytes[lengthPosition..]);
            int segmentEnd = lengthPosition + segmentLength;
            if (marker == StartOfScan || segmentLength < SegmentLengthSize || segmentEnd > bytes.Length)
            {
                return [];
            }

            if (isWantedMarker(marker))
            {
                int segmentStart = lengthPosition + SegmentLengthSize;
                return bytes[segmentStart..segmentEnd];
            }

            markerPosition = FindMarker(bytes, segmentEnd);
        }

        return [];
    }

    public static bool HasSegmentLength(ReadOnlySpan<byte> bytes, int markerPosition)
    {
        return markerPosition + MarkerSize + SegmentLengthSize <= bytes.Length;
    }

    public static int FindMarker(ReadOnlySpan<byte> bytes, int searchStart)
    {
        int position = searchStart;
        while (position < bytes.Length && bytes[position] != MarkerPrefix)
        {
            position++;
        }

        while (position < bytes.Length && bytes[position] == MarkerPrefix)
        {
            position++;
        }

        return position;
    }
}
