using System;
using System.IO;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Theme;

public static class EntranceArt
{
    private const string EntranceDirectory = "Entrance";
    private const string BoardFileName = "board.jpg";
    private const string LogoFileName = "logo.png";
    private const string ArtNotLoadedMessage = "The entrance art was not loaded.";

    private static Texture2D? _board;
    private static Texture2D? _logo;

    public static Texture2D Board => _board ?? throw new InvalidOperationException(ArtNotLoadedMessage);

    public static Texture2D Logo => _logo ?? throw new InvalidOperationException(ArtNotLoadedMessage);

    public static Panel CreateLogo(float size)
    {
        var logoPanel = new Panel
        {
            Width = size,
            WidthUnits = DimensionUnitType.Absolute,
            Height = size,
            HeightUnits = DimensionUnitType.Absolute,
        };
        var sprite = new SpriteRuntime
        {
            Texture = Logo,
            Width = ShapeFactory.FullPercentage,
            WidthUnits = DimensionUnitType.PercentageOfParent,
            Height = ShapeFactory.FullPercentage,
            HeightUnits = DimensionUnitType.PercentageOfParent,
        };
        logoPanel.Visual.Children.Add(sprite);
        return logoPanel;
    }

    public static void Initialize(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        string entrancePath = Path.Combine(AppContext.BaseDirectory, game.Content.RootDirectory, EntranceDirectory);
        _board = Texture2D.FromFile(game.GraphicsDevice, Path.Combine(entrancePath, BoardFileName));
        _logo = Texture2D.FromFile(game.GraphicsDevice, Path.Combine(entrancePath, LogoFileName));
    }
}
