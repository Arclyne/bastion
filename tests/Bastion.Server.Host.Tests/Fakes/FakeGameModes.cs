using Bastion.Domain.GameModes;

namespace Bastion.Server.Host.Tests.Fakes;

public static class FakeGameModes
{
    public const byte ClassicBoardSize = 9;
    public const byte QuickBoardSize = 7;

    private const byte ClassicId = 1;
    private const byte FourPlayersId = 2;
    private const byte QuickId = 3;
    private const byte TwoPlayers = 2;
    private const byte FourPlayers = 4;
    private const byte ClassicWalls = 10;
    private const byte FourPlayersWalls = 5;
    private const byte QuickWalls = 6;

    public static GameMode CreateClassic()
    {
        return new GameMode
        {
            GameModeId = ClassicId,
            Code = GameModeCode.Classic,
            BoardSize = ClassicBoardSize,
            PlayerCount = TwoPlayers,
            WallsPerPlayer = ClassicWalls,
            IsActive = true,
        };
    }

    public static GameMode CreateFourPlayers()
    {
        return new GameMode
        {
            GameModeId = FourPlayersId,
            Code = GameModeCode.FourPlayers,
            BoardSize = ClassicBoardSize,
            PlayerCount = FourPlayers,
            WallsPerPlayer = FourPlayersWalls,
            IsActive = true,
        };
    }

    public static GameMode CreateQuick()
    {
        return new GameMode
        {
            GameModeId = QuickId,
            Code = GameModeCode.Quick,
            BoardSize = QuickBoardSize,
            PlayerCount = TwoPlayers,
            WallsPerPlayer = QuickWalls,
            IsActive = true,
        };
    }
}
