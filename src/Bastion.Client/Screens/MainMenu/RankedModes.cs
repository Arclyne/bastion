using System;
using System.Globalization;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Matchmaking;
using Bastion.Client.Networking.Rooms;
using Bastion.Client.Screens.MainMenu.Rooms;
using Bastion.Domain.Matches;
using Bastion.Domain.Matchmaking;

namespace Bastion.Client.Screens.MainMenu;

public static class RankedModes
{
    private const char FieldSeparator = ' ';
    private const int FieldCount = 2;
    private const int ModeField = 0;
    private const int ClockField = 1;

    public static RankedSearchChoice DefaultChoice { get; } =
        new RankedSearchChoice(RankedGameMode.Classic, MatchmakingPolicy.DefaultClockMinutes);

    public static PrivateRoomGameMode ToRoomMode(RankedGameMode mode)
    {
        switch (mode)
        {
            case RankedGameMode.Classic:
                return PrivateRoomGameMode.Classic;
            case RankedGameMode.FourPlayers:
                return PrivateRoomGameMode.FourPlayers;
            case RankedGameMode.Quick:
                return PrivateRoomGameMode.Quick;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported ranked game mode.");
        }
    }

    public static RankedGameMode ToRankedMode(PrivateRoomGameMode mode)
    {
        switch (mode)
        {
            case PrivateRoomGameMode.Classic:
                return RankedGameMode.Classic;
            case PrivateRoomGameMode.FourPlayers:
                return RankedGameMode.FourPlayers;
            case PrivateRoomGameMode.Quick:
                return RankedGameMode.Quick;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported room game mode.");
        }
    }

    public static string Describe(RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        PrivateRoomGameMode roomMode = ToRoomMode(choice.GameMode);
        return string.Format(
            CultureInfo.CurrentCulture,
            Strings.MatchSearchChoiceFormat,
            PrivateRoomModes.GetName(roomMode),
            PrivateRoomModes.GetBoardSize(roomMode),
            choice.ClockMinutes);
    }

    public static string FormatChoice(RankedSearchChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);

        string clockText = choice.ClockMinutes.ToString(CultureInfo.InvariantCulture);
        return string.Concat(choice.GameMode.ToString(), FieldSeparator, clockText);
    }

    public static RankedSearchChoice ParseChoice(string savedText)
    {
        ArgumentNullException.ThrowIfNull(savedText);

        string trimmedText = savedText.Trim();
        string[] fields = trimmedText.Split(FieldSeparator);
        if (fields.Length != FieldCount)
        {
            return DefaultChoice;
        }

        bool isKnownMode = Enum.TryParse(fields[ModeField], out RankedGameMode mode) && Enum.IsDefined(mode);
        bool isNumber = byte.TryParse(fields[ClockField], CultureInfo.InvariantCulture, out byte clockMinutes);
        if (!isKnownMode || !isNumber || !MatchClockPolicy.IsOfferedClock(clockMinutes))
        {
            return DefaultChoice;
        }

        return new RankedSearchChoice(mode, clockMinutes);
    }
}
