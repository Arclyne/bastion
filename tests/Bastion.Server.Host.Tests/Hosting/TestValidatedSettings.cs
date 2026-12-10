using System;
using System.Collections.Generic;
using System.Globalization;
using Bastion.Contracts;
using Bastion.Server.Adapters.Mail;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class TestValidatedSettings
{
    private const string NetTcpPortKey = "Server:NetTcpPort";
    private const string TwoFactorKeyKey = "Security:TwoFactorKey";
    private const string VerificationCodeKeyKey = "Security:VerificationCodeKey";
    private const string DeliveryModeKey = "Mail:DeliveryMode";
    private const string SenderAddressKey = "Mail:SenderAddress";
    private const string SmtpHostKey = "Mail:SmtpHost";
    private const string ValidKey = "AAECAwQFBgcICQoLDA0ODw==";
    private const string NotBase64Key = "not base64!";
    private const string SenderAddress = "bastion@example.com";
    private const string SmtpHost = "smtp.example.com";
    private const string SmtpMode = "Smtp";
    private const string FolderMode = "Folder";

    [Theory]
    [InlineData(EndpointCatalog.FirstRegisteredPort)]
    [InlineData(EndpointCatalog.LastRegisteredPort)]
    public void Load_PortAtRegisteredBoundary_ReturnsPort(int port)
    {
        IConfiguration configuration = CreateConfiguration((NetTcpPortKey, FormatPort(port)));

        ServerSettings settings = ValidatedSettings.Load<ServerSettings>(configuration, ServerSettings.SectionName);

        Assert.Equal(port, settings.NetTcpPort);
    }

    [Theory]
    [InlineData(EndpointCatalog.FirstRegisteredPort - 1)]
    [InlineData(EndpointCatalog.LastRegisteredPort + 1)]
    public void Load_PortOutsideRegisteredRange_ThrowsNamingSection(int port)
    {
        IConfiguration configuration = CreateConfiguration((NetTcpPortKey, FormatPort(port)));

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<ServerSettings>(configuration, ServerSettings.SectionName));

        Assert.Contains($"Section={ServerSettings.SectionName}", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MissingPort_Throws()
    {
        IConfiguration configuration = CreateConfiguration();

        Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<ServerSettings>(configuration, ServerSettings.SectionName));
    }

    [Theory]
    [InlineData("")]
    [InlineData(NotBase64Key)]
    public void Load_SecurityKeyMissingOrNotBase64_ThrowsNamingKey(string twoFactorKey)
    {
        IConfiguration configuration = CreateConfiguration(
            (TwoFactorKeyKey, twoFactorKey),
            (VerificationCodeKeyKey, ValidKey));

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<SecuritySettings>(configuration, SecuritySettings.SectionName));

        Assert.Contains(nameof(SecuritySettings.TwoFactorKey), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_SmtpModeWithoutHost_ThrowsNamingHost()
    {
        IConfiguration configuration = CreateConfiguration(
            (DeliveryModeKey, SmtpMode),
            (SenderAddressKey, SenderAddress));

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<MailSettings>(configuration, MailSettings.SectionName));

        Assert.Contains("SMTP host", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_FolderModeWithoutPickupFolder_ThrowsNamingPickupFolder()
    {
        IConfiguration configuration = CreateConfiguration(
            (DeliveryModeKey, FolderMode),
            (SenderAddressKey, SenderAddress));

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<MailSettings>(configuration, MailSettings.SectionName));

        Assert.Contains("pickup folder", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_MailWithoutSenderAddress_ThrowsNamingSenderAddress()
    {
        IConfiguration configuration = CreateConfiguration(
            (DeliveryModeKey, SmtpMode),
            (SmtpHostKey, SmtpHost));

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ValidatedSettings.Load<MailSettings>(configuration, MailSettings.SectionName));

        Assert.Contains(nameof(MailSettings.SenderAddress), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_CompleteSmtpMail_ReturnsHost()
    {
        IConfiguration configuration = CreateConfiguration(
            (DeliveryModeKey, SmtpMode),
            (SenderAddressKey, SenderAddress),
            (SmtpHostKey, SmtpHost));

        MailSettings settings = ValidatedSettings.Load<MailSettings>(configuration, MailSettings.SectionName);

        Assert.Equal(SmtpHost, settings.SmtpHost);
    }

    private static string FormatPort(int port)
    {
        return port.ToString(CultureInfo.InvariantCulture);
    }

    private static IConfiguration CreateConfiguration(params (string Key, string Value)[] entries)
    {
        var values = new Dictionary<string, string?>();
        foreach ((string key, string value) in entries)
        {
            values[key] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}
