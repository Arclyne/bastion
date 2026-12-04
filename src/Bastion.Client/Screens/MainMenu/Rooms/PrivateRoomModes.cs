using System;
using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Rooms;

namespace Bastion.Client.Screens.MainMenu.Rooms;

public static class PrivateRoomModes
{
    private const int TwoSeats = 2;
    private const int FourSeats = 4;
    private const int LargeBoardSize = 9;
    private const int SmallBoardSize = 7;
    private const byte ClassicWalls = 10;
    private const byte FourPlayersWalls = 5;
    private const byte QuickWalls = 6;
    private const string UnsupportedModeMessage = "Unsupported room game mode.";

    public static IReadOnlyList<PrivateRoomGameMode> All { get; } =
    [
        PrivateRoomGameMode.Classic,
        PrivateRoomGameMode.FourPlayers,
        PrivateRoomGameMode.Quick,
    ];

    public static PrivateRoomGameMode FindMode(int seatCount, int boardSize)
    {
        if (seatCount == FourSeats)
        {
            return PrivateRoomGameMode.FourPlayers;
        }

        return boardSize == SmallBoardSize ? PrivateRoomGameMode.Quick : PrivateRoomGameMode.Classic;
    }

    public static int GetSeatCount(PrivateRoomGameMode mode)
    {
        return mode == PrivateRoomGameMode.FourPlayers ? FourSeats : TwoSeats;
    }

    public static int GetBoardSize(PrivateRoomGameMode mode)
    {
        return mode == PrivateRoomGameMode.Quick ? SmallBoardSize : LargeBoardSize;
    }

    public static byte GetProposedWalls(PrivateRoomGameMode mode)
    {
        return mode switch
        {
            PrivateRoomGameMode.Classic => ClassicWalls,
            PrivateRoomGameMode.FourPlayers => FourPlayersWalls,
            PrivateRoomGameMode.Quick => QuickWalls,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, UnsupportedModeMessage),
        };
    }

    public static string GetName(PrivateRoomGameMode mode)
    {
        return mode switch
        {
            PrivateRoomGameMode.Classic => Strings.RoomClassicName,
            PrivateRoomGameMode.FourPlayers => Strings.RoomFourPlayersName,
            PrivateRoomGameMode.Quick => Strings.RoomQuickName,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, UnsupportedModeMessage),
        };
    }
}
