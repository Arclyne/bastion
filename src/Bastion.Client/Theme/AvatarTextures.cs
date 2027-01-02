using System;
using System.Globalization;
using System.IO;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using log4net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Theme;

public static class AvatarTextures
{
    private const string AvatarsDirectory = "Avatars";
    private const string IconFileNameFormat = "avatar_{0:00}.png";
    private const int IconCount = ProfilePolicy.LastIconId;
    private const int NoIcons = 0;
    private const int PhotoCacheCapacity = 64;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(AvatarTextures));

    private static Texture2D[] _icons = [];
    private static GraphicsDevice? _graphicsDevice;
    private static RecentPhotoCache<Texture2D>? _photos;

    public static void Initialize(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _graphicsDevice = game.GraphicsDevice;
        _photos = new RecentPhotoCache<Texture2D>(PhotoCacheCapacity, DecodePhoto);
        string avatarsPath = Path.Combine(AppContext.BaseDirectory, game.Content.RootDirectory, AvatarsDirectory);
        var icons = new Texture2D[IconCount];
        for (int iconIndex = 0; iconIndex < IconCount; iconIndex++)
        {
            int iconNumber = iconIndex + ProfilePolicy.FirstIconId;
            string fileName = string.Format(CultureInfo.InvariantCulture, IconFileNameFormat, iconNumber);
            icons[iconIndex] = TextureFiles.Load(Path.Combine(avatarsPath, fileName));
        }

        _icons = icons;
    }

    public static Texture2D GetIcon(byte iconId)
    {
        if (_icons.Length == NoIcons)
        {
            throw new InvalidOperationException("The avatar icons were not loaded.");
        }

        byte shownIconId = ProfilePolicy.IsPredefinedIcon(iconId) ? iconId : ProfilePolicy.FirstIconId;
        return _icons[shownIconId - ProfilePolicy.FirstIconId];
    }

    public static Lookup<Texture2D> GetPhoto(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);

        if (_photos is null)
        {
            throw new InvalidOperationException("The avatar textures were not initialized.");
        }

        return _photos.GetPhoto(png);
    }

    private static Lookup<Texture2D> DecodePhoto(byte[] png)
    {
        if (_graphicsDevice is null)
        {
            throw new InvalidOperationException("The avatar textures were not initialized.");
        }

        if (!ProfilePhotoPolicy.IsValidPhoto(png))
        {
            _logger.Warn($"A profile photo is not a whole photo; the icon is shown instead. ByteCount={png.Length}");
            return Lookup.Missing<Texture2D>("The photo is not a whole photo.");
        }

        try
        {
            using var pngStream = new MemoryStream(png);
            var photo = Texture2D.FromStream(_graphicsDevice, pngStream);
            return Lookup.Found(photo);
        }
        catch (InvalidOperationException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (ArgumentException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (NotSupportedException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
    }

    private static Lookup<Texture2D> ReportUnreadablePhoto(Exception cause)
    {
        _logger.Warn("A profile photo could not be decoded; the icon is shown instead.", cause);
        return Lookup.Missing<Texture2D>("The photo could not be decoded.");
    }
}
