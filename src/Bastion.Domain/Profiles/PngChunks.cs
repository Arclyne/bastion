using System;
using System.Buffers.Binary;

namespace Bastion.Domain.Profiles;

public static class PngChunks
{
    public const int SignatureLength = 8;
    public const int LengthSize = 4;
    public const int PrefixLength = LengthSize + TypeSize;
    public const int ChecksumSize = 4;
    public const int Overhead = PrefixLength + ChecksumSize;

    private const int TypeSize = 4;
    private const int NoData = 0;

    private static readonly byte[] _signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] _headerStart = [0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];
    private static readonly byte[] _dataStart = [0x00, 0x00, 0x00, 0x00, 0x49, 0x44, 0x41, 0x54];
    private static readonly byte[] _endStart = [0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44];

    public static ReadOnlySpan<byte> GetSignature()
    {
        return _signature;
    }

    public static ReadOnlySpan<byte> GetHeaderStart()
    {
        return _headerStart;
    }

    public static ReadOnlySpan<byte> GetDataStart()
    {
        return _dataStart;
    }

    public static ReadOnlySpan<byte> GetEndStart()
    {
        return _endStart;
    }

    public static bool HasHeaderFirst(ReadOnlySpan<byte> image)
    {
        return image.StartsWith(_signature) && image[SignatureLength..].StartsWith(_headerStart);
    }

    public static bool IsWhole(ReadOnlySpan<byte> chunks)
    {
        if (chunks.Length < Overhead)
        {
            return false;
        }

        int dataLength = BinaryPrimitives.ReadInt32BigEndian(chunks);
        return dataLength >= NoData && dataLength <= chunks.Length - Overhead;
    }

    public static bool HasType(ReadOnlySpan<byte> chunks, ReadOnlySpan<byte> type)
    {
        return chunks.Length >= PrefixLength && chunks[LengthSize..].StartsWith(type);
    }

    public static bool IsData(ReadOnlySpan<byte> chunks)
    {
        return HasType(chunks, _dataStart.AsSpan(LengthSize));
    }

    public static bool IsEnd(ReadOnlySpan<byte> chunks)
    {
        return HasType(chunks, _endStart.AsSpan(LengthSize));
    }

    public static ReadOnlySpan<byte> GetData(ReadOnlySpan<byte> chunks)
    {
        int dataLength = BinaryPrimitives.ReadInt32BigEndian(chunks);
        return chunks.Slice(PrefixLength, dataLength);
    }

    public static ReadOnlySpan<byte> SkipFirst(ReadOnlySpan<byte> chunks)
    {
        int dataLength = BinaryPrimitives.ReadInt32BigEndian(chunks);
        return chunks[(Overhead + dataLength)..];
    }
}
