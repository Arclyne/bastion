using System;
using System.Buffers.Binary;

namespace Bastion.Client.Platform;

public static class JpegSegments
{
    private const byte MarkerPrefix = 0xFF;
    private const byte StartOfScan = 0xDA;
    private const int MarkerSize = 1;
    private const int SegmentLengthSize = 2;

    private static readonly byte[] _startOfImage = [0xFF, 0xD8];

    public static ReadOnlySpan<byte> FindFirst(ReadOnlySpan<byte> bytes, Predicate<byte> isWantedMarker)
    {
        ArgumentNullException.ThrowIfNull(isWantedMarker);

        if (!bytes.StartsWith(_startOfImage))
        {
            return [];
        }

        int markerPosition = FindMarker(bytes, _startOfImage.Length);
        while (markerPosition + MarkerSize + SegmentLengthSize <= bytes.Length)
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

    private static int FindMarker(ReadOnlySpan<byte> bytes, int searchStart)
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
