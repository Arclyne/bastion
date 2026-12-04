using Bastion.Client.Theme;
using Bastion.Domain.Profiles;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Controls;

public sealed class SocialNetworkIconView : Panel
{
    private readonly SpriteRuntime _sprite;
    private SocialNetwork _network;

    public SocialNetworkIconView(float size)
    {
        Width = size;
        WidthUnits = DimensionUnitType.Absolute;
        Height = size;
        HeightUnits = DimensionUnitType.Absolute;
        _sprite = new SpriteRuntime
        {
            Width = size,
            WidthUnits = DimensionUnitType.Absolute,
            Height = size,
            HeightUnits = DimensionUnitType.Absolute,
            Texture = IconCatalog.GetSocialNetwork(_network),
        };
        Visual.Children.Add(_sprite);
    }

    public SocialNetwork Network
    {
        get => _network;
        set
        {
            _network = value;
            _sprite.Texture = IconCatalog.GetSocialNetwork(value);
        }
    }
}
