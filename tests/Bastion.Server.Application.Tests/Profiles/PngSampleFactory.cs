using System;
using System.Buffers.Binary;

namespace Bastion.Server.Application.Tests.Profiles;

public static class PngSampleFactory
{
    private const int HeaderDataLength = 13;
    private const int HeaderTotalLength = 25;
    private const int LengthOffset = 8;
    private const int TypeOffset = 12;
    private const int WidthOffset = 16;
    private const int HeightOffset = 20;
    private const int BodyPadding = 100;

    private static readonly byte[] _signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] _headerType = [0x49, 0x48, 0x44, 0x52];

    public static byte[] Create(int width, int height)
    {
        byte[] png = new byte[HeaderTotalLength + BodyPadding];
        _signature.CopyTo(png, index: 0);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(LengthOffset), HeaderDataLength);
        _headerType.CopyTo(png, TypeOffset);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(WidthOffset), width);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(HeightOffset), height);
        return png;
    }
}
