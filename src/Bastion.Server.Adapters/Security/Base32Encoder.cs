using System;
using System.Text;

namespace Bastion.Server.Adapters.Security;

public static class Base32Encoder
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int BitsPerCharacter = 5;
    private const int BitsPerByte = 8;
    private const int CharacterMask = 0x1F;

    public static string Encode(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var encodedText = new StringBuilder();
        int bitBuffer = 0;
        int bufferedBitCount = 0;
        foreach (byte value in data)
        {
            bitBuffer = (bitBuffer << BitsPerByte) | value;
            bufferedBitCount += BitsPerByte;
            while (bufferedBitCount >= BitsPerCharacter)
            {
                bufferedBitCount -= BitsPerCharacter;
                int characterIndex = (bitBuffer >> bufferedBitCount) & CharacterMask;
                encodedText.Append(Alphabet[characterIndex]);
            }
        }

        if (bufferedBitCount > 0)
        {
            int missingBitCount = BitsPerCharacter - bufferedBitCount;
            int characterIndex = (bitBuffer << missingBitCount) & CharacterMask;
            encodedText.Append(Alphabet[characterIndex]);
        }

        string encoded = encodedText.ToString();
        return encoded;
    }
}
