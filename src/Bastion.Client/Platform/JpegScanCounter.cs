using System;
using System.Buffers.Binary;

namespace Bastion.Client.Platform;

public static class JpegScanCounter
{
    private const byte EndOfImage = 0xD9;
    private const byte FirstRestartMarker = 0xD0;
    private const byte LastRestartMarker = 0xD7;
    private const byte EscapedPixelByte = 0x00;

    public static int CountScans(ReadOnlySpan<byte> jpeg)
    {
        int scanCount = 0;
        int markerPosition = JpegSegments.FindMarker(jpeg, JpegSegments.StartLength);
        while (JpegSegments.HasSegmentLength(jpeg, markerPosition) && jpeg[markerPosition] != EndOfImage)
        {
            byte marker = jpeg[markerPosition];
            if (marker == JpegSegments.StartOfScan)
            {
                scanCount++;
            }

            int searchStart = markerPosition + JpegSegments.MarkerSize;
            if (!IsPixelData(marker))
            {
                searchStart += BinaryPrimitives.ReadUInt16BigEndian(jpeg[searchStart..]);
            }

            markerPosition = JpegSegments.FindMarker(jpeg, searchStart);
        }

        return scanCount;
    }

    private static bool IsPixelData(byte marker)
    {
        return marker is EscapedPixelByte or (>= FirstRestartMarker and <= LastRestartMarker);
    }
}
