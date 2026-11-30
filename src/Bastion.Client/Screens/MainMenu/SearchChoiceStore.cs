using System;
using System.IO;
using Bastion.Client.Networking.Matchmaking;
using log4net;

namespace Bastion.Client.Screens.MainMenu;

public sealed class SearchChoiceStore : ISearchChoiceStore
{
    private const string SettingsDirectoryName = "Bastion";
    private const string FileName = "search.txt";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(SearchChoiceStore));

    private readonly string _directoryPath;
    private readonly string _filePath;

    public SearchChoiceStore()
    {
        _directoryPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            SettingsDirectoryName);
        _filePath = Path.Combine(_directoryPath, FileName);
    }

    public RankedSearchChoice LoadChoice()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return RankedModes.DefaultChoice;
            }

            string savedText = File.ReadAllText(_filePath);
            return RankedModes.ParseChoice(savedText);
        }
        catch (UnauthorizedAccessException ex)
        {
            LogFailure("loaded", ex);
            return RankedModes.DefaultChoice;
        }
        catch (IOException ex)
        {
            LogFailure("loaded", ex);
            return RankedModes.DefaultChoice;
        }
    }

    public void SaveChoice(RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        try
        {
            Directory.CreateDirectory(_directoryPath);
            File.WriteAllText(_filePath, RankedModes.FormatChoice(choice));
        }
        catch (UnauthorizedAccessException ex)
        {
            LogFailure("saved", ex);
        }
        catch (IOException ex)
        {
            LogFailure("saved", ex);
        }
    }

    private void LogFailure(string action, Exception cause)
    {
        _logger.Error($"The last search choice could not be {action}. Path={_filePath}", cause);
    }
}
