using System;
using System.IO;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Bastion.Domain.Text;
using Bastion.Logging;
using log4net;
using log4net.Config;
using log4net.Repository;

namespace Bastion.Client;

public static class Program
{
    private const string LogConfigurationFileName = "log4net.config";
    private const string IncidentPattern = "IncidentId=[0-9a-f]{32}";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(Program));
    private static readonly Regex _incidentPattern = TextPattern.Create(IncidentPattern);

    public static void Main()
    {
        ConfigureLogging();
        AppDomain.CurrentDomain.UnhandledException += LogUnhandledException;

        using var game = new BastionGame();
        game.Run();
    }

    private static void ConfigureLogging()
    {
        string configurationPath = Path.Combine(AppContext.BaseDirectory, LogConfigurationFileName);
        var configurationFile = new FileInfo(configurationPath);
        ILoggerRepository loggerRepository = LogManager.GetRepository(typeof(Program).Assembly);
        XmlConfigurator.Configure(loggerRepository, configurationFile);
        loggerRepository.RendererMap.Put(typeof(Exception), new SafeExceptionRenderer(DescribeNetworkDetail));
    }

    private static string DescribeNetworkDetail(Exception failure)
    {
        if (failure is SocketException socketError)
        {
            string socketDetail = $"SocketError={socketError.SocketErrorCode}";
            return socketDetail;
        }

        return FindIncidentId(failure.Message);
    }

    private static string FindIncidentId(string failureMessage)
    {
        Match incidentMatch = _incidentPattern.Match(failureMessage);
        string incidentId = incidentMatch.Success ? incidentMatch.Value : string.Empty;
        return incidentId;
    }

    private static void LogUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception;
        _logger.Fatal("The game stopped because of an unhandled exception.", exception);
    }
}
