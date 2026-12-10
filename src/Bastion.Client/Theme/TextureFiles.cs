using System;
using System.IO;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Content;

namespace Bastion.Client.Theme;

public static class TextureFiles
{
    public static Texture2D Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        Texture2D? texture = LoaderManager.Self.LoadContent<Texture2D>(path);
        return texture ?? throw new FileNotFoundException("The texture file was not found.", path);
    }
}
