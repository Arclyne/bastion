using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public sealed class HowToPlayPictureView : Panel
{
    private readonly SpriteRuntime _sprite;
    private HowToPlayPicture _picture;

    public HowToPlayPictureView(float width, float height)
    {
        Width = width;
        WidthUnits = DimensionUnitType.Absolute;
        Height = height;
        HeightUnits = DimensionUnitType.Absolute;
        _sprite = new SpriteRuntime
        {
            Width = ShapeFactory.FullPercentage,
            WidthUnits = DimensionUnitType.PercentageOfParent,
            Height = ShapeFactory.FullPercentage,
            HeightUnits = DimensionUnitType.PercentageOfParent,
        };
        Visual.Children.Add(_sprite);
        ShowPicture();
    }

    public HowToPlayPicture Picture
    {
        get => _picture;
        set
        {
            _picture = value;
            ShowPicture();
        }
    }

    private void ShowPicture()
    {
        _sprite.Texture = HowToPlayArt.GetPicture(_picture);
    }
}
