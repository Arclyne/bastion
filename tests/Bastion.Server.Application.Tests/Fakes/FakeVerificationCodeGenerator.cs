using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeVerificationCodeGenerator : IVerificationCodeGenerator
{
    public const string Code = "482913";

    private static readonly byte[] _codeHash = [4, 8, 2];
    private static readonly byte[] _otherCodeHash = [9];

    public GeneratedToken Generate()
    {
        byte[] codeHash = Hash(Code);
        return new GeneratedToken(Code, codeHash);
    }

    public byte[] Hash(string code)
    {
        if (code == Code)
        {
            return _codeHash;
        }

        return _otherCodeHash;
    }
}
