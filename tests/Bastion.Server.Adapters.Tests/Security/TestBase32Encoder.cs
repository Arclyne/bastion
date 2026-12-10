using System.Text;
using Bastion.Server.Adapters.Security;
using Xunit;

namespace Bastion.Server.Adapters.Tests.Security;

public sealed class TestBase32Encoder
{
    [Theory]
    [InlineData("", "")]
    [InlineData("f", "MY")]
    [InlineData("fo", "MZXQ")]
    [InlineData("foo", "MZXW6")]
    [InlineData("foob", "MZXW6YQ")]
    [InlineData("fooba", "MZXW6YTB")]
    [InlineData("foobar", "MZXW6YTBOI")]
    public void Encode_RfcSample_MatchesTheRfcWithoutPadding(string text, string expectedEncoding)
    {
        byte[] data = Encoding.ASCII.GetBytes(text);

        string encoding = Base32Encoder.Encode(data);

        Assert.Equal(expectedEncoding, encoding);
    }
}
