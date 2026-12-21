using Bastion.Client.Theme;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;

namespace Bastion.Client.Controls;

public sealed class LoadingSpinner : Panel, IUpdateEveryFrame
{
    private const float DegreesPerSecond = 360;
    private const float FullTurnDegrees = 360;

    private readonly SpriteRuntime _arc;

    public LoadingSpinner(float size)
    {
        Width = size;
        WidthUnits = DimensionUnitType.Absolute;
        Height = size;
        HeightUnits = DimensionUnitType.Absolute;
        SpriteRuntime track = CreateLayer(IconCatalog.LoadingTrack, size);
        _arc = CreateLayer(IconCatalog.LoadingArc, size);
        Visual.Children.Add(track);
        Visual.Children.Add(_arc);
    }

    public void Activity(double secondDifference)
    {
        float turnedDegrees = (float)(secondDifference * DegreesPerSecond);
        float rotation = (_arc.Rotation - turnedDegrees) % FullTurnDegrees;
        _arc.Rotation = rotation;
    }

    private static SpriteRuntime CreateLayer(Texture2D texture, float size)
    {
        return new SpriteRuntime
        {
            Texture = texture,
            Width = size,
            WidthUnits = DimensionUnitType.Absolute,
            Height = size,
            HeightUnits = DimensionUnitType.Absolute,
            XOrigin = HorizontalAlignment.Center,
            XUnits = GeneralUnitType.PixelsFromMiddle,
            YOrigin = VerticalAlignment.Center,
            YUnits = GeneralUnitType.PixelsFromMiddle,
        };
    }
}
