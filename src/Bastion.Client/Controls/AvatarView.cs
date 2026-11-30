using System;
using Bastion.Client.Theme;
using Bastion.Domain.Common;
using Bastion.Domain.Profiles;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Controls;

public sealed class AvatarView : Panel
{
    private const int SideCount = 2;
    private const int NoPhotoBytes = 0;

    private readonly SpriteRuntime _sprite;
    private Texture2D? _photoTexture;
    private byte _iconId;
    private byte[] _photo;

    public AvatarView(float size, Color ringColor, float ringWidth)
    {
        Width = size;
        WidthUnits = DimensionUnitType.Absolute;
        Height = size;
        HeightUnits = DimensionUnitType.Absolute;
        RectangleRuntime circle = ShapeFactory.CreateCircle(Palette.AvatarFill, size);
        circle.StrokeColor = ringColor;
        circle.StrokeWidth = ringWidth;
        ShapeFactory.InsertBehindContent(Visual, circle);
        float imageSize = size - (ringWidth * SideCount);
        _sprite = new SpriteRuntime
        {
            Width = imageSize,
            WidthUnits = DimensionUnitType.Absolute,
            Height = imageSize,
            HeightUnits = DimensionUnitType.Absolute,
            XOrigin = HorizontalAlignment.Center,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
        Visual.Children.Add(_sprite);
        _iconId = ProfilePolicy.FirstIconId;
        _photo = [];
        ShowAvatar();
    }

    public byte IconId
    {
        get => _iconId;
        set
        {
            _iconId = value;
            ShowAvatar();
        }
    }

    public byte[] Photo
    {
        get => _photo;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            _photo = value;
            ShowAvatar();
        }
    }

    private void ShowAvatar()
    {
        _photoTexture?.Dispose();
        _photoTexture = null;
        if (_photo.Length > NoPhotoBytes)
        {
            Lookup<Texture2D> decodedPhoto = AvatarTextures.DecodePhoto(_photo);
            if (decodedPhoto.IsFound)
            {
                _photoTexture = decodedPhoto.GetValue();
                _sprite.Texture = _photoTexture;
                return;
            }
        }

        _sprite.Texture = AvatarTextures.GetIcon(_iconId);
    }
}
