using System;
using System.Collections.Generic;
using System.IO;
using Bastion.Client.Screens.MainMenu.HowToPlay;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Theme;

public static class HowToPlayArt
{
    private const string HowToPlayDirectory = "HowToPlay";
    private const string PictureExtension = ".png";

    private static readonly Dictionary<HowToPlayPicture, Texture2D> _pictures = [];

    public static Texture2D GetPicture(HowToPlayPicture picture)
    {
        if (!_pictures.TryGetValue(picture, out Texture2D? texture))
        {
            throw new InvalidOperationException("The how-to-play pictures were not loaded.");
        }

        return texture;
    }

    public static void Initialize(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        string picturesPath = Path.Combine(AppContext.BaseDirectory, game.Content.RootDirectory, HowToPlayDirectory);
        foreach (HowToPlayPicture picture in Enum.GetValues<HowToPlayPicture>())
        {
            string fileName = picture + PictureExtension;
            _pictures[picture] = TextureFiles.Load(Path.Combine(picturesPath, fileName));
        }
    }
}
