using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Bastion.Domain.Profiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Theme;

public static class IconCatalog
{
    private const string IconsDirectory = "Icons";
    private const string LostConnectionFileName = "lost_connection.png";
    private const string RejoinFileName = "rejoin.png";
    private const string OpenEyeFileName = "eye.png";
    private const string ClosedEyeFileName = "eye_off.png";
    private const string PawnFileName = "pawn.png";
    private const string IconsNotLoadedMessage = "The icons were not loaded.";
    private const string SocialNetworkFileFormat = "social_{0}.png";

    private static readonly Dictionary<SocialNetwork, Texture2D> _socialNetworks = [];

    private static Texture2D? _lostConnection;
    private static Texture2D? _rejoin;
    private static Texture2D? _shownPassword;
    private static Texture2D? _hiddenPassword;
    private static Texture2D? _pawn;

    public static Texture2D LostConnection =>
        _lostConnection ?? throw new InvalidOperationException(IconsNotLoadedMessage);

    public static Texture2D Rejoin => _rejoin ?? throw new InvalidOperationException(IconsNotLoadedMessage);

    public static Texture2D ShownPassword =>
        _shownPassword ?? throw new InvalidOperationException(IconsNotLoadedMessage);

    public static Texture2D HiddenPassword =>
        _hiddenPassword ?? throw new InvalidOperationException(IconsNotLoadedMessage);

    public static Texture2D Pawn => _pawn ?? throw new InvalidOperationException(IconsNotLoadedMessage);

    public static Texture2D GetSocialNetwork(SocialNetwork network)
    {
        if (_socialNetworks.Count == 0)
        {
            throw new InvalidOperationException(IconsNotLoadedMessage);
        }

        return _socialNetworks[network];
    }

    public static void Initialize(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        string iconsPath = Path.Combine(AppContext.BaseDirectory, game.Content.RootDirectory, IconsDirectory);
        _lostConnection = TextureFiles.Load(Path.Combine(iconsPath, LostConnectionFileName));
        _rejoin = TextureFiles.Load(Path.Combine(iconsPath, RejoinFileName));
        _shownPassword = TextureFiles.Load(Path.Combine(iconsPath, OpenEyeFileName));
        _hiddenPassword = TextureFiles.Load(Path.Combine(iconsPath, ClosedEyeFileName));
        _pawn = TextureFiles.Load(Path.Combine(iconsPath, PawnFileName));
        foreach (SocialNetwork network in Enum.GetValues<SocialNetwork>())
        {
            string fileName = string.Format(
                CultureInfo.InvariantCulture,
                SocialNetworkFileFormat,
                network.ToString().ToLowerInvariant());
            _socialNetworks[network] = TextureFiles.Load(Path.Combine(iconsPath, fileName));
        }
    }
}
