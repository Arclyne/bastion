using Microsoft.Xna.Framework;

namespace Bastion.Client.Theme;

public static class ButtonLookCatalog
{
    private const float ButtonRadius = 14;
    private const float PillRadius = ScreenMetrics.MenuPillHeight / RadiiPerHeight;
    private const int RadiiPerHeight = 2;
    private const float PrimaryEdge = 4;
    private const float SecondaryEdge = 2;
    private const float PillShadowOffsetY = 6;
    private const float PillShadowBlur = 16;
    private const float HeroRadius = 18;
    private const float HeroEdge = 5;
    private const float PlainRadius = 18;

    public static ButtonLook Primary { get; } = new()
    {
        Fill = Palette.AccentLight,
        FillEnd = Palette.Accent,
        HoverFill = Palette.AccentHover,
        HoverFillEnd = Palette.AccentHoverEnd,
        ShadowColor = Palette.AccentDark,
        ShadowOffsetY = PrimaryEdge,
        ShouldSinkWhenPressed = true,
        Radius = ButtonRadius,
        Text = TextStyleCatalog.PrimaryButton,
    };

    public static ButtonLook Hero { get; } = Primary with
    {
        ShadowOffsetY = HeroEdge,
        Radius = HeroRadius,
        Text = TextStyleCatalog.HeroTitle,
        DisabledFill = Palette.HeroUnavailable,
        DisabledFillEnd = Palette.HeroUnavailableEnd,
        DisabledShadowColor = Color.Transparent,
    };

    public static ButtonLook Secondary { get; } = new()
    {
        Fill = Palette.White,
        HoverFill = Palette.SurfaceHover,
        SelectedFill = Palette.Selected,
        Border = Palette.BorderStrong,
        HoverBorder = Palette.BorderHover,
        ShadowColor = Palette.ButtonEdge,
        ShadowOffsetY = SecondaryEdge,
        ShouldSinkWhenPressed = true,
        Radius = ButtonRadius,
        Text = TextStyleCatalog.SecondaryButton,
    };

    public static ButtonLook Pill { get; } = new()
    {
        Fill = Palette.Card,
        HoverFill = Palette.White,
        Border = Palette.Border,
        HoverBorder = Palette.BorderHover,
        ShadowColor = Palette.Shadow,
        ShadowOffsetY = PillShadowOffsetY,
        ShadowBlur = PillShadowBlur,
        Radius = PillRadius,
        Text = TextStyleCatalog.SmallButton,
    };

    public static ButtonLook Plain { get; } = new()
    {
        Fill = Color.Transparent,
        HoverFill = Palette.QuietHover,
        ShadowColor = Color.Transparent,
        Radius = PlainRadius,
        Text = TextStyleCatalog.PlainButton,
    };

    public static ButtonLook Danger { get; } = Secondary with
    {
        Text = TextStyleCatalog.DangerButton,
    };
}
