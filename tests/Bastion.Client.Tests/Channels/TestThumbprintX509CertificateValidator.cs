using System;
using System.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Bastion.Client.Networking.Channels;
using Xunit;

namespace Bastion.Client.Tests.Channels;

public sealed class TestThumbprintX509CertificateValidator
{
    private const string SubjectName = "CN=localhost";
    private const string OtherThumbprint = "00";

    [Fact]
    public void Validate_MatchingThumbprint_DoesNotThrow()
    {
        using X509Certificate2 certificate = CreateCertificate();
        var validator = new ThumbprintX509CertificateValidator(GetThumbprint(certificate));

        Exception? failure = Record.Exception(() => validator.Validate(certificate));

        Assert.Null(failure);
    }

    [Fact]
    public void Validate_LowercaseThumbprint_DoesNotThrow()
    {
        using X509Certificate2 certificate = CreateCertificate();
        var validator = new ThumbprintX509CertificateValidator(GetThumbprint(certificate).ToLowerInvariant());

        Exception? failure = Record.Exception(() => validator.Validate(certificate));

        Assert.Null(failure);
    }

    [Fact]
    public void Validate_DifferentThumbprint_ThrowsSecurityTokenValidationException()
    {
        using X509Certificate2 certificate = CreateCertificate();
        var validator = new ThumbprintX509CertificateValidator(OtherThumbprint);

        Assert.Throws<SecurityTokenValidationException>(() => validator.Validate(certificate));
    }

    [Fact]
    public void Validate_MissingThumbprint_ThrowsSecurityTokenValidationException()
    {
        using X509Certificate2 certificate = CreateCertificate();
        var validator = new ThumbprintX509CertificateValidator(string.Empty);

        Assert.Throws<SecurityTokenValidationException>(() => validator.Validate(certificate));
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest(SubjectName, key, HashAlgorithmName.SHA256);
        DateTimeOffset notBefore = DateTimeOffset.UnixEpoch;
        DateTimeOffset notAfter = notBefore.AddYears(100);
        return request.CreateSelfSigned(notBefore, notAfter);
    }

    private static string GetThumbprint(X509Certificate2 certificate)
    {
        return certificate.GetCertHashString(HashAlgorithmName.SHA256);
    }
}
