using System;
using System.IO;
using System.IO.Compression;
using Bastion.Domain.Profiles;

namespace Bastion.Client.Platform;

public static class PngPixelData
{
    private const long MaximumBytesPerPixel = 9;
    private const int BufferLength = 64 * 1024;
    private const int NoBytes = 0;

    private static readonly byte[] _otherCompressionChunkType = [0x43, 0x67, 0x42, 0x49];

    public static bool IsWithinSize(byte[] png, ImageSize size)
    {
        ArgumentNullException.ThrowIfNull(png);

        using var compressedPixels = new MemoryStream();
        ReadOnlySpan<byte> chunks = png.AsSpan(PngChunks.SignatureLength);
        while (!PngChunks.IsEnd(chunks))
        {
            if (!PngChunks.IsWhole(chunks) || PngChunks.HasType(chunks, _otherCompressionChunkType))
            {
                return false;
            }

            if (PngChunks.IsData(chunks))
            {
                compressedPixels.Write(PngChunks.GetData(chunks));
            }

            chunks = PngChunks.SkipFirst(chunks);
        }

        compressedPixels.Position = 0;
        long maximumByteCount = size.Width * size.Height * MaximumBytesPerPixel;
        return IsDecompressedWithin(compressedPixels, maximumByteCount);
    }

    private static bool IsDecompressedWithin(Stream compressedPixels, long maximumByteCount)
    {
        byte[] buffer = new byte[BufferLength];
        long byteCount = 0;
        try
        {
            using var pixelStream = new ZLibStream(compressedPixels, CompressionMode.Decompress);
            int readLength = pixelStream.Read(buffer);
            while (readLength > NoBytes && byteCount <= maximumByteCount)
            {
                byteCount += readLength;
                readLength = pixelStream.Read(buffer);
            }

            return byteCount <= maximumByteCount;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
