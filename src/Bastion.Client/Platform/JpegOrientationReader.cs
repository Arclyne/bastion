using System;
using System.Buffers.Binary;

namespace Bastion.Client.Platform;

public static class JpegOrientationReader
{
    public const int UprightOrientation = 1;

    private const int LastOrientation = 8;
    private const int ByteOrderPosition = 0;
    private const byte ExifSegment = 0xE1;
    private const int ExifHeaderLength = 6;
    private const int ByteOrderLength = 2;
    private const int FirstDirectoryOffsetPosition = 4;
    private const int DirectoryEntryCountSize = 2;
    private const int DirectoryEntrySize = 12;
    private const int ValueOffsetInEntry = 8;
    private const ushort OrientationTag = 0x0112;
    private const byte LittleEndianMark = 0x49;

    private static readonly byte[] _exifHeader = [0x45, 0x78, 0x69, 0x66, 0x00, 0x00];

    public static int ReadOrientation(byte[] jpeg)
    {
        ArgumentNullException.ThrowIfNull(jpeg);

        ReadOnlySpan<byte> exifSegment = JpegSegments.FindFirst(jpeg, IsExifMarker);
        return ReadExifOrientation(exifSegment);
    }

    private static bool IsExifMarker(byte marker)
    {
        return marker == ExifSegment;
    }

    private static int ReadExifOrientation(ReadOnlySpan<byte> segment)
    {
        bool hasExifHeader = segment.Length >= ExifHeaderLength + ByteOrderLength
            && segment[..ExifHeaderLength].SequenceEqual(_exifHeader);
        if (!hasExifHeader)
        {
            return UprightOrientation;
        }

        ReadOnlySpan<byte> tiff = segment[ExifHeaderLength..];
        bool isLittleEndian = tiff[ByteOrderPosition] == LittleEndianMark;
        if (tiff.Length < FirstDirectoryOffsetPosition + sizeof(uint))
        {
            return UprightOrientation;
        }

        uint storedDirectoryOffset = ReadUInt32(tiff[FirstDirectoryOffsetPosition..], isLittleEndian);
        if (storedDirectoryOffset + DirectoryEntryCountSize > tiff.Length)
        {
            return UprightOrientation;
        }

        int directoryOffset = (int)storedDirectoryOffset;

        int entryCount = ReadUInt16(tiff[directoryOffset..], isLittleEndian);
        int entryPosition = directoryOffset + DirectoryEntryCountSize;
        for (int entryIndex = 0; entryIndex < entryCount; entryIndex++)
        {
            if (entryPosition + DirectoryEntrySize > tiff.Length)
            {
                return UprightOrientation;
            }

            ushort tag = ReadUInt16(tiff[entryPosition..], isLittleEndian);
            if (tag == OrientationTag)
            {
                int orientation = ReadUInt16(tiff[(entryPosition + ValueOffsetInEntry)..], isLittleEndian);
                return orientation is >= UprightOrientation and <= LastOrientation ? orientation : UprightOrientation;
            }

            entryPosition += DirectoryEntrySize;
        }

        return UprightOrientation;
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, bool isLittleEndian)
    {
        return isLittleEndian
            ? BinaryPrimitives.ReadUInt16LittleEndian(bytes)
            : BinaryPrimitives.ReadUInt16BigEndian(bytes);
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, bool isLittleEndian)
    {
        return isLittleEndian
            ? BinaryPrimitives.ReadUInt32LittleEndian(bytes)
            : BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }
}
