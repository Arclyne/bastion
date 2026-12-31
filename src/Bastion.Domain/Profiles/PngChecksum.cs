using System;

namespace Bastion.Domain.Profiles;

public static class PngChecksum
{
    private const uint Polynomial = 0xEDB88320;
    private const uint InitialValue = uint.MaxValue;
    private const uint LastBit = 1;
    private const int BitsPerByte = 8;
    private const int ByteValueCount = byte.MaxValue + 1;

    private static readonly uint[] _remaindersByByte = CreateRemainders();

    public static uint Calculate(ReadOnlySpan<byte> bytes)
    {
        uint checksum = InitialValue;
        foreach (byte value in bytes)
        {
            uint remainder = _remaindersByByte[(checksum ^ value) & byte.MaxValue];
            checksum = remainder ^ (checksum >> BitsPerByte);
        }

        return ~checksum;
    }

    private static uint[] CreateRemainders()
    {
        uint[] remainders = new uint[ByteValueCount];
        for (uint value = 0; value < ByteValueCount; value++)
        {
            remainders[value] = CalculateRemainder(value);
        }

        return remainders;
    }

    private static uint CalculateRemainder(uint value)
    {
        uint remainder = value;
        for (int bitIndex = 0; bitIndex < BitsPerByte; bitIndex++)
        {
            bool isLastBitSet = (remainder & LastBit) == LastBit;
            remainder >>= 1;
            if (isLastBitSet)
            {
                remainder ^= Polynomial;
            }
        }

        return remainder;
    }
}
