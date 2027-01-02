using System;
using Bastion.Domain.Matches;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Theme;

public static class Palette
{
    private const byte FocusHaloAlpha = 0x29;
    private const byte ErrorHaloAlpha = 0x1A;
    private const byte ReachableSquareAlpha = 0xC8;
    private const byte VacatedSquareAlpha = 0x58;
    private const byte HeroIconFillAlpha = 0x29;
    private const byte HeroUnavailableIconFillAlpha = 0x80;
    private const byte EntranceVeilStrongAlpha = 0xEB;
    private const byte EntranceVeilSoftAlpha = 0xBF;
    private const byte EntranceVeilClearAlpha = 0x00;
    private const byte MenuVeilTopAlpha = 0x4D;
    private const byte MenuVeilBottomAlpha = 0x24;

    private static readonly Color _pawnBlue = new(0x2F, 0x6F, 0xB8);
    private static readonly Color _pawnRed = new(0xC2, 0x3B, 0x2E);
    private static readonly Color _pawnGreen = new(0x2E, 0x8B, 0x57);
    private static readonly Color _pawnYellow = new(0xD9, 0xA4, 0x1C);

    public static Color Background { get; } = new(0xF6, 0xF1, 0xE6);

    public static Color Card { get; } = new(0xFF, 0xFD, 0xF8);

    public static Color White { get; } = new(0xFF, 0xFF, 0xFF);

    public static Color Ink { get; } = new(0x2A, 0x1F, 0x1A);

    public static Color Body { get; } = new(0x5A, 0x4A, 0x40);

    public static Color Muted { get; } = new(0x8A, 0x7A, 0x6E);

    public static Color Placeholder { get; } = new(0xA8, 0x99, 0x8C);

    public static Color Accent { get; } = new(0x9C, 0x4F, 0x3E);

    public static Color AccentLight { get; } = new(0xB3, 0x5A, 0x45);

    public static Color AccentDark { get; } = new(0x73, 0x36, 0x28);

    public static Color AccentSoft { get; } = new(0xF0, 0xC4, 0x88);

    public static Color Border { get; } = new(0xE6, 0xDA, 0xCA);

    public static Color BorderStrong { get; } = new(0xD8, 0xC8, 0xB3);

    public static Color ButtonEdge { get; } = new(0xE2, 0xD4, 0xC1);

    public static Color Error { get; } = new(0xB3, 0x26, 0x1E);

    public static Color Shadow { get; } = new(0x3C, 0x23, 0x14, 0x48);

    public static Color BorderHover { get; } = new(0xC9, 0xB7, 0x9F);

    public static Color AccentHover { get; } = new(0xBF, 0x65, 0x4F);

    public static Color AccentHoverEnd { get; } = new(0xA8, 0x56, 0x43);

    public static Color SurfaceHover { get; } = new(0xFB, 0xF7, 0xF0);

    public static Color Selected { get; } = new(0xF6, 0xEE, 0xE4);

    public static Color Disabled { get; } = new(0xF4, 0xEE, 0xE5);

    public static Color FocusHalo { get; } = new(Accent, FocusHaloAlpha);

    public static Color ErrorHalo { get; } = new(Error, ErrorHaloAlpha);

    public static Color ErrorSoft { get; } = new(0xFD, 0xEC, 0xEA);

    public static Color Warning { get; } = new(0x8A, 0x5A, 0x00);

    public static Color WarningSoft { get; } = new(0xFF, 0xF4, 0xDC);

    public static Color InfoSoft { get; } = new(0xEA, 0xF2, 0xFA);

    public static Color RejoinSoft { get; } = new(0xFF, 0xF4, 0xE6);

    public static Color Info { get; } = new(0x2F, 0x5E, 0x8A);

    public static Color ProgressTrack { get; } = new(0xF1, 0xE7, 0xDA);

    public static Color Success { get; } = new(0x11, 0x70, 0x4F);

    public static Color SuccessSoft { get; } = new(0xE6, 0xF4, 0xEE);

    public static Color Overlay { get; } = new(0x1E, 0x12, 0x0A, 0x73);

    public static Color IdentityAccent { get; } = new(0xD8, 0x5A, 0x30);

    public static Color ReachableSquare { get; } = new(AccentSoft, ReachableSquareAlpha);

    public static Color VacatedSquare { get; } = new(White, VacatedSquareAlpha);

    public static Color NewestWall { get; } = AccentSoft;

    public static Color Wall { get; } = new(0x8B, 0x5A, 0x3C);

    public static Color PendingWall { get; } = new(0xC9, 0x8B, 0x4E);

    public static Color ValidWallGhost { get; } = new(0x3F, 0xA3, 0x6B);

    public static Color InvalidWallGhost { get; } = new(0xC2, 0x3B, 0x2E);

    public static Color AvatarFill { get; } = new(0xFB, 0xEC, 0xDA);

    public static Color HeroIconFill { get; } = new(White, HeroIconFillAlpha);

    public static Color HeroDetail { get; } = new(0xFF, 0xF2, 0xEC);

    public static Color Wood { get; } = new(0xC9, 0x9A, 0x5B);

    public static Color HeroQueued { get; } = new(0xFF, 0xF6, 0xEA);

    public static Color HeroQueuedEnd { get; } = new(0xF6, 0xE7, 0xD3);

    public static Color HeroUnavailable { get; } = new(0xE4, 0xD9, 0xCB);

    public static Color HeroUnavailableEnd { get; } = new(0xDD, 0xD1, 0xC2);

    public static Color HeroUnavailableInk { get; } = new(0x9A, 0x8B, 0x7E);

    public static Color HeroUnavailableIconFill { get; } = new(White, HeroUnavailableIconFillAlpha);

    public static Color EntranceVeilStrong { get; } = new(Background, EntranceVeilStrongAlpha);

    public static Color EntranceVeilSoft { get; } = new(Background, EntranceVeilSoftAlpha);

    public static Color EntranceVeilClear { get; } = new(Background, EntranceVeilClearAlpha);

    public static Color MenuVeilTop { get; } = new(Background, MenuVeilTopAlpha);

    public static Color MenuVeilBottom { get; } = new(Shadow, MenuVeilBottomAlpha);

    public static Color MenuVeilBottomClear { get; } = new(Shadow, EntranceVeilClearAlpha);

    public static Color QuietHover { get; } = new(0xFB, 0xF6, 0xEE);

    public static Color GetPawnColor(PawnSymbol symbol)
    {
        return symbol switch
        {
            PawnSymbol.Blue => _pawnBlue,
            PawnSymbol.Red => _pawnRed,
            PawnSymbol.Green => _pawnGreen,
            PawnSymbol.Yellow => _pawnYellow,
            _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Unsupported pawn symbol."),
        };
    }
}
