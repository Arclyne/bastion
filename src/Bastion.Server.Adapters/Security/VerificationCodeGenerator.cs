using System;
using System.Security.Cryptography;
using System.Text;
using Bastion.Domain.Accounts;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Adapters.Security;

public sealed class VerificationCodeGenerator : IVerificationCodeGenerator
{
    private const int MinimumKeyLength = 32;

    private readonly byte[] _codeKey;

    public VerificationCodeGenerator(byte[] codeKey)
    {
        ArgumentNullException.ThrowIfNull(codeKey);
        if (codeKey.Length < MinimumKeyLength)
        {
            throw new ArgumentException(
                $"The verification code key is too short. MinimumLength={MinimumKeyLength}; Length={codeKey.Length}",
                nameof(codeKey));
        }

        _codeKey = codeKey;
    }

    public GeneratedToken Generate()
    {
        string code = RandomNumberGenerator.GetString(VerificationCodePolicy.Alphabet, VerificationCodePolicy.Length);
        byte[] codeHash = Hash(code);
        return new GeneratedToken(code, codeHash);
    }

    public byte[] Hash(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        byte[] encodedCode = Encoding.UTF8.GetBytes(code);
        return HMACSHA256.HashData(_codeKey, encodedCode);
    }
}
