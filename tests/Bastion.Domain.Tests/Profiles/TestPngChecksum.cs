using System.Text;
using Bastion.Domain.Profiles;
using Xunit;

namespace Bastion.Domain.Tests.Profiles;

public sealed class TestPngChecksum
{
    [Theory]
    [InlineData("IEND", 0xAE426082)]
    [InlineData("123456789", 0xCBF43926)]
    [InlineData("", 0)]
    public void Calculate_KnownText_ReturnsItsPublishedChecksum(string text, uint expectedChecksum)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);

        uint checksum = PngChecksum.Calculate(bytes);

        Assert.Equal(expectedChecksum, checksum);
    }
}
