using System;
using System.Collections.Generic;
using System.IO;
using Gum.Renderables;
using Gum.Wireframe;
using KernSmith.Gum;
using Microsoft.Xna.Framework;

namespace Bastion.Client.Theme;

public static class ThemeInitializer
{
    private const string FontsDirectory = "Fonts";
    private const int SingleFaceIndex = 0;

    private static readonly Dictionary<string, string> _fontFileNamesByFamily = new()
    {
        [FontCatalog.SemiBold] = "Nunito-SemiBold.woff",
        [FontCatalog.Bold] = "Nunito-Bold.woff",
        [FontCatalog.ExtraBold] = "Nunito-ExtraBold.woff",
        [FontCatalog.Display] = "Fredoka-Bold.woff",
    };

    public static void Initialize(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        string fontsPath = Path.Combine(AppContext.BaseDirectory, game.Content.RootDirectory, FontsDirectory);
        foreach (KeyValuePair<string, string> fontFile in _fontFileNamesByFamily)
        {
            string fontPath = Path.Combine(fontsPath, fontFile.Value);
            byte[] fontData = File.ReadAllBytes(fontPath);
            KernSmithFontCreator.RegisterFont(fontFile.Key, fontData, style: null, SingleFaceIndex);
        }

        CustomSetPropertyOnRenderable.InMemoryFontCreator = new KernSmithFontCreator(game.GraphicsDevice);
        ShapeRenderer.Self.Initialize(game.GraphicsDevice, game.Content);
        IconCatalog.Initialize(game);
        EntranceArt.Initialize(game);
        HowToPlayArt.Initialize(game);
        AvatarTextures.Initialize(game);
        QrCodeTextureFactory.Initialize(game.GraphicsDevice);
    }
}
