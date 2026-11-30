using System;
using System.Globalization;
using System.IO;
using Bastion.Client.Networking.Matchmaking;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class SearchChoiceStore : ISearchChoiceStore
{
    private const string SettingsDirectoryName = "Bastion";
    private const string FileNameFormat = "search-{0}.txt";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(SearchChoiceStore));

    private readonly string _directoryPath;

    public SearchChoiceStore()
    {
        _directoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            SettingsDirectoryName);
    }

    public RankedSearchChoice LoadChoice(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        string filePath = GetFilePath(nickname);
        try
        {
            if (!File.Exists(filePath))
            {
                return RankedModes.DefaultChoice;
            }

            string savedText = File.ReadAllText(filePath);
            return RankedModes.ParseChoice(savedText);
        }
        catch (UnauthorizedAccessException ex)
        {
            LogFailure("loaded", filePath, ex);
            return RankedModes.DefaultChoice;
        }
        catch (IOException ex)
        {
            LogFailure("loaded", filePath, ex);
            return RankedModes.DefaultChoice;
        }
    }

    public void SaveChoice(string nickname, RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(choice);

        string filePath = GetFilePath(nickname);
        try
        {
            Directory.CreateDirectory(_directoryPath);
            File.WriteAllText(filePath, RankedModes.FormatChoice(choice));
        }
        catch (UnauthorizedAccessException ex)
        {
            LogFailure("saved", filePath, ex);
        }
        catch (IOException ex)
        {
            LogFailure("saved", filePath, ex);
        }
    }

    private static void LogFailure(string action, string filePath, Exception cause)
    {
        _logger.Error($"The last search choice could not be {action}. Path={filePath}", cause);
    }

    private string GetFilePath(string nickname)
    {
        string fileName = string.Format(CultureInfo.InvariantCulture, FileNameFormat, nickname.ToLowerInvariant());
        return Path.Combine(_directoryPath, fileName);
    }
}
