using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using Bastion.Domain.Common;

namespace Bastion.Domain.Profiles;

public static class PngPhotoContent
{
    private const int HeaderDataStart = PngChunks.SignatureLength + PngChunks.PrefixLength;
    private const int ChannelCount = 4;
    private const int FilterLength = 1;
    private const int RowLength = FilterLength + (ProfilePhotoPolicy.SidePixels * ChannelCount);
    private const int PixelDataLength = RowLength * ProfilePhotoPolicy.SidePixels;
    private const int NoMoreBytes = -1;
    private const byte LastFilter = 4;
    private const string NotWholePhotoMessage = "The file is not a whole PNG photo.";

    private static readonly byte[] _headerData =
    [
        0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x00, 0x08, 0x06, 0x00, 0x00, 0x00,
    ];

    public static Lookup<byte[]> ReadPixels(byte[] photo)
    {
        ArgumentNullException.ThrowIfNull(photo);

        ReadOnlySpan<byte> bytes = photo;
        int headerEnd = HeaderDataStart + _headerData.Length + PngChunks.ChecksumSize;
        if (bytes.Length < headerEnd || !HasPhotoHeader(bytes))
        {
            return Lookup.Missing<byte[]>(NotWholePhotoMessage);
        }

        ReadOnlySpan<byte> chunks = bytes[headerEnd..];
        using var compressedPixels = new MemoryStream();
        while (PngChunks.IsWhole(chunks) && PngChunks.IsData(chunks))
        {
            compressedPixels.Write(PngChunks.GetData(chunks));
            chunks = PngChunks.SkipFirst(chunks);
        }

        bool isOnlyTheEndLeft = chunks.Length == PngChunks.Overhead && chunks.StartsWith(PngChunks.GetEndStart());
        if (!isOnlyTheEndLeft)
        {
            return Lookup.Missing<byte[]>(NotWholePhotoMessage);
        }

        compressedPixels.Position = 0;
        return ReadEveryPixel(compressedPixels);
    }

    public static byte[] Write(byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);

        if (pixels.Length != PixelDataLength)
        {
            throw new ArgumentException("The pixels do not fill the photo.", nameof(pixels));
        }

        using var photo = new MemoryStream();
        photo.Write(PngChunks.GetSignature());
        WriteChunk(photo, [.. PngChunks.GetHeaderStart(), .. _headerData]);
        WriteChunk(photo, CreateDataChunk(pixels));
        WriteChunk(photo, PngChunks.GetEndStart());
        return photo.ToArray();
    }

    private static bool HasPhotoHeader(ReadOnlySpan<byte> bytes)
    {
        return PngChunks.HasHeaderFirst(bytes) && bytes[HeaderDataStart..].StartsWith(_headerData);
    }

    private static Lookup<byte[]> ReadEveryPixel(Stream compressedPixels)
    {
        byte[] pixels = new byte[PixelDataLength];
        try
        {
            using var pixelStream = new ZLibStream(compressedPixels, CompressionMode.Decompress);
            int readLength = pixelStream.ReadAtLeast(pixels, PixelDataLength, throwOnEndOfStream: false);
            bool hasMoreBytes = pixelStream.ReadByte() != NoMoreBytes;
            if (readLength < PixelDataLength || hasMoreBytes || !HasKnownFilters(pixels))
            {
                return Lookup.Missing<byte[]>(NotWholePhotoMessage);
            }

            return Lookup.Found(pixels);
        }
        catch (InvalidDataException)
        {
            return Lookup.Missing<byte[]>(NotWholePhotoMessage);
        }
        catch (IOException)
        {
            return Lookup.Missing<byte[]>(NotWholePhotoMessage);
        }
    }

    private static bool HasKnownFilters(byte[] pixels)
    {
        for (int rowStart = 0; rowStart < PixelDataLength; rowStart += RowLength)
        {
            if (pixels[rowStart] > LastFilter)
            {
                return false;
            }
        }

        return true;
    }

    private static byte[] CreateDataChunk(byte[] pixels)
    {
        using var chunk = new MemoryStream();
        chunk.Write(PngChunks.GetDataStart());
        using (var compressor = new ZLibStream(chunk, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(pixels);
        }

        byte[] dataChunk = chunk.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(dataChunk, dataChunk.Length - PngChunks.PrefixLength);
        return dataChunk;
    }

    private static void WriteChunk(Stream photo, ReadOnlySpan<byte> chunk)
    {
        ReadOnlySpan<byte> checkedBytes = chunk[PngChunks.LengthSize..];
        byte[] checksum = new byte[PngChunks.ChecksumSize];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, PngChecksum.Calculate(checkedBytes));
        photo.Write(chunk);
        photo.Write(checksum);
    }
}
