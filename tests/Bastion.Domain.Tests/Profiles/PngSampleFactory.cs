using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace Bastion.Domain.Tests.Profiles;

public static class PngSampleFactory
{
    private const int ChannelCount = 4;
    private const int FilterLength = 1;
    private const int HeaderDataLength = 13;
    private const int HeightOffset = 4;
    private const int BitDepthOffset = 8;
    private const int ColorTypeOffset = 9;
    private const byte EightBits = 8;
    private const byte RedGreenBlueAlpha = 6;

    private static readonly byte[] _signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] _headerType = [0x49, 0x48, 0x44, 0x52];
    private static readonly byte[] _dataType = [0x49, 0x44, 0x41, 0x54];
    private static readonly byte[] _endType = [0x49, 0x45, 0x4E, 0x44];
    private static readonly byte[] _uncheckedChecksum = [0x00, 0x00, 0x00, 0x00];

    public static byte[] Create(int width, int height)
    {
        byte[] rows = new byte[height * (FilterLength + (width * ChannelCount))];
        byte[] pixels = Compress(rows);
        return CreateWithPixels(width, height, [pixels]);
    }

    public static byte[] CreateWithPixels(int width, int height, byte[][] pixelChunks)
    {
        ArgumentNullException.ThrowIfNull(pixelChunks);

        byte[] header = new byte[HeaderDataLength];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(HeightOffset), height);
        header[BitDepthOffset] = EightBits;
        header[ColorTypeOffset] = RedGreenBlueAlpha;
        using var png = new MemoryStream();
        png.Write(_signature);
        WriteChunk(png, _headerType, header);
        foreach (byte[] pixelChunk in pixelChunks)
        {
            WriteChunk(png, _dataType, pixelChunk);
        }

        WriteChunk(png, _endType, []);
        return png.ToArray();
    }

    public static byte[] Compress(byte[] content)
    {
        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(content);
        }

        return compressed.ToArray();
    }

    private static void WriteChunk(Stream png, byte[] type, byte[] content)
    {
        byte[] length = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(length, content.Length);
        png.Write(length);
        png.Write(type);
        png.Write(content);
        png.Write(_uncheckedChecksum);
    }
}
