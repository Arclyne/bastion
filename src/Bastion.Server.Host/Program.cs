using System;
using System.IO;
using Bastion.Contracts;
using Bastion.Server.Adapters;
using CoreWCF.Configuration;
using log4net;
using log4net.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bastion.Server.Host;

public static class Program
{
    private const string ConnectionStringName = "Bastion";
    private const string NetTcpPortKey = "Server:NetTcpPort";
    private const string TwoFactorKeyKey = "Security:TwoFactorKey";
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
        byte[] twoFactorKey = GetTwoFactorKey(builder.Configuration);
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
        XmlConfigurator.Configure(LogManager.GetRepository(typeof(Program).Assembly), configurationFile);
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

    private static byte[] GetTwoFactorKey(IConfiguration configuration)
    {
        string? encodedKey = configuration[TwoFactorKeyKey];
        if (string.IsNullOrWhiteSpace(encodedKey))
        {
            throw new InvalidOperationException($"The two-factor key is not configured. Key={TwoFactorKeyKey}");
        }

        try
        {
            return Convert.FromBase64String(encodedKey);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException($"The two-factor key is not valid Base64. Key={TwoFactorKeyKey}", ex);
        }
    }

    private static void ConfigureServiceModel(IServiceBuilder serviceBuilder, ServerCertificate certificate)
    {
        serviceBuilder.AddBastionServices();
        certificate.ApplyTo(serviceBuilder);
    }
}
