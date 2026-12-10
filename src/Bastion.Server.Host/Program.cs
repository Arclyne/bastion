using System;
using System.Globalization;
using System.IO;
using System.Net;
using Bastion.Contracts;
using Bastion.Logging;
using Bastion.Server.Adapters;
using Bastion.Server.Adapters.Mail;
using Bastion.Server.Adapters.Profiles;
using CoreWCF.Configuration;
using log4net;
using log4net.Config;
using log4net.Repository;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bastion.Server.Host;

public static class Program
{
    private const string ConnectionStringName = "Bastion";
    private const string NetTcpPortKey = "Server:NetTcpPort";
    private const string TwoFactorKeyKey = "Security:TwoFactorKey";
    private const string VerificationCodeKeyKey = "Security:VerificationCodeKey";
    private const string LogConfigurationFileName = "log4net.config";
    private const string ServiceModelConfigurationFileName = "ServiceModel.config";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(Program));

    public static void Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        ConfigureLogging();
        AppDomain.CurrentDomain.UnhandledException += LogUnhandledException;
        var options = new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        };
        WebApplicationBuilder builder = WebApplication.CreateBuilder(options);
        builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);

        string connectionString = GetConnectionString(builder.Configuration);
        int netTcpPort = GetNetTcpPort(builder.Configuration);
        byte[] twoFactorKey = GetSecurityKey(builder.Configuration, TwoFactorKeyKey);
        byte[] verificationCodeKey = GetSecurityKey(builder.Configuration, VerificationCodeKeyKey);
        MailSettings mailSettings = GetMailSettings(builder.Configuration, builder.Environment);
        ProfilePhotoSettings photoSettings = GetProfilePhotoSettings(builder.Configuration);
        using var certificate = ServerCertificate.Load(builder.Configuration);

        builder.Logging.ClearProviders();
        var log4NetOptions = new Log4NetProviderOptions
        {
            ExternalConfigurationSetup = true,
        };
        builder.Logging.AddLog4Net(log4NetOptions);
        builder.WebHost.UseNetTcp(netTcpPort);
        builder.Services.AddServiceModelServices();
        builder.Services.AddServiceModelConfigurationManagerFile(
            Path.Combine(AppContext.BaseDirectory, ServiceModelConfigurationFileName));
        builder.Services.AddBastionAdapters(connectionString, twoFactorKey);
        builder.Services.AddBastionVerificationCodes(verificationCodeKey);
        builder.Services.AddBastionMail(mailSettings);
        builder.Services.AddBastionProfilePhotos(photoSettings);
        builder.Services.AddBastionApplication();
        builder.Services.AddBastionHost();

        using WebApplication app = builder.Build();
        app.UseServiceModel(serviceBuilder => ConfigureServiceModel(serviceBuilder, certificate));
        app.Start();
        _logger.Info($"Game server started. NetTcpPort={netTcpPort}");
        app.WaitForShutdown();
    }

    private static void ConfigureLogging()
    {
        var configurationFile = new FileInfo(Path.Combine(AppContext.BaseDirectory, LogConfigurationFileName));
        ILoggerRepository loggerRepository = LogManager.GetRepository(typeof(Program).Assembly);
        XmlConfigurator.Configure(loggerRepository, configurationFile);
        loggerRepository.RendererMap.Put(typeof(Exception), new SafeExceptionRenderer(DescribeSqlError));
    }

    private static string DescribeSqlError(Exception failure)
    {
        if (failure is not SqlException sqlError)
        {
            return string.Empty;
        }

        string errorNumber = sqlError.Number.ToString(CultureInfo.InvariantCulture);
        string sqlDetail = $"SqlError={errorNumber}";
        return sqlDetail;
    }

    private static void LogUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception;
        _logger.Fatal("The game server stopped because of an unhandled exception.", exception);
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The connection string is not configured. ConnectionStringName={ConnectionStringName}");
        }

        return connectionString;
    }

    private static int GetNetTcpPort(IConfiguration configuration)
    {
        int netTcpPort = configuration.GetValue<int>(NetTcpPortKey);
        if (!EndpointCatalog.IsRegisteredPort(netTcpPort))
        {
            throw new InvalidOperationException(
                $"The net.tcp port is missing or is not a registered port. Key={NetTcpPortKey}; Port={netTcpPort}; "
                + $"FirstPort={EndpointCatalog.FirstRegisteredPort}; LastPort={EndpointCatalog.LastRegisteredPort}");
        }

        return netTcpPort;
    }

    private static byte[] GetSecurityKey(IConfiguration configuration, string configurationKey)
    {
        string? encodedKey = configuration[configurationKey];
        if (string.IsNullOrWhiteSpace(encodedKey))
        {
            throw new InvalidOperationException($"A security key is not configured. Key={configurationKey}");
        }

        try
        {
            return Convert.FromBase64String(encodedKey);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"A security key is not valid Base64. Key={configurationKey}", ex);
        }
    }

    private static ProfilePhotoSettings GetProfilePhotoSettings(IConfiguration configuration)
    {
        IConfigurationSection photoSection = configuration.GetSection(ProfilePhotoSettings.SectionName);
        ProfilePhotoSettings? photoSettings = photoSection.Get<ProfilePhotoSettings>();
        return photoSettings ?? new ProfilePhotoSettings();
    }

    private static MailSettings GetMailSettings(IConfiguration configuration, IHostEnvironment environment)
    {
        IConfigurationSection mailSection = configuration.GetSection(MailSettings.SectionName);
        MailSettings mailSettings = mailSection.Get<MailSettings>()
            ?? throw new InvalidOperationException(
                $"The mail settings are not configured. Section={MailSettings.SectionName}");

        RequireMailSetting(mailSettings.SenderAddress, nameof(MailSettings.SenderAddress));
        if (mailSettings.DeliveryMode == MailDeliveryMode.Smtp)
        {
            RequireMailSetting(mailSettings.SmtpHost, nameof(MailSettings.SmtpHost));
            RequireSmtpPort(mailSettings.SmtpPort);
        }

        bool isFolderOutsideDevelopment = mailSettings.DeliveryMode == MailDeliveryMode.Folder
            && !environment.IsDevelopment();
        if (isFolderOutsideDevelopment)
        {
            throw new InvalidOperationException(
                $"The folder mail mode only runs in development. Environment={environment.EnvironmentName}");
        }

        return mailSettings;
    }

    private static void RequireMailSetting(string value, string settingName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"A mail setting is missing. Key={MailSettings.SectionName}:{settingName}");
        }
    }

    private static void RequireSmtpPort(int smtpPort)
    {
        if (smtpPort is <= IPEndPoint.MinPort or > IPEndPoint.MaxPort)
        {
            throw new InvalidOperationException(
                $"The SMTP port is not valid. Key={MailSettings.SectionName}:{nameof(MailSettings.SmtpPort)}; "
                + $"Port={smtpPort}");
        }
    }

    private static void ConfigureServiceModel(IServiceBuilder serviceBuilder, ServerCertificate certificate)
    {
        serviceBuilder.AddBastionServices();
        certificate.ApplyTo(serviceBuilder);
    }
}
