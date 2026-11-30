using System;
using System.IdentityModel.Selectors;
using System.IdentityModel.Tokens;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using log4net;

namespace Bastion.Client.Networking.Channels;

public sealed class ThumbprintX509CertificateValidator : X509CertificateValidator
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ThumbprintX509CertificateValidator));

    private readonly string _expectedThumbprint;

    public ThumbprintX509CertificateValidator(string expectedThumbprint)
    {
        ArgumentNullException.ThrowIfNull(expectedThumbprint);

        _expectedThumbprint = expectedThumbprint;
    }

    public override void Validate(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);

        string thumbprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        bool isExpectedConfigured = _expectedThumbprint.Length > 0;
        bool isTrusted = isExpectedConfigured
            && string.Equals(thumbprint, _expectedThumbprint, StringComparison.OrdinalIgnoreCase);
        if (!isTrusted)
        {
            _logger.Error(
                "The server certificate was rejected. "
                + $"Thumbprint={thumbprint}; ExpectedThumbprintConfigured={isExpectedConfigured}");
            throw new SecurityTokenValidationException(
                $"The server certificate is not trusted. Thumbprint={thumbprint}");
        }
    }
}
