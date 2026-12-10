using System;
using System.Globalization;
using Bastion.Client.Theme;
using Gum.Forms.Controls;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public static class HowToPlayCardView
{
    private const float CardWidth = 204;
    private const float CardHeight = 216;
    private const float PictureWidth = 138;
    private const float PictureHeight = 90;
    private const float PictureY = 8;
    private const float TextX = 12;
    private const float TextY = PictureY + PictureHeight + 8;
    private const float TextWidth = CardWidth - (TextX * HorizontalSideCount);
    private const float TextSpacing = 4;
    private const float NumberSpacing = 8;
    private const int HorizontalSideCount = 2;
    private const float NumberWidth = 16;
    private const float TitleWidth = TextWidth - NumberWidth - NumberSpacing;
    private const int FirstPageIndex = 0;

    public static float Width => CardWidth;

    public static float Height => CardHeight;

    public static Button Create(HowToPlayLesson lesson, int lessonNumber, EventHandler handleClick)
    {
        ArgumentNullException.ThrowIfNull(lesson);
        ArgumentNullException.ThrowIfNull(handleClick);

        Button button = ViewFactory.CreateButton(string.Empty, CardWidth, CardHeight);
        ButtonSkin.CreateAndAttach(button, ButtonLookCatalog.Secondary);
        button.Click += handleClick;
        button.Visual.ExposeChildrenEvents = false;
        HowToPlayPictureView pictureView = CreatePicture(lesson);
        StackPanel textStackPanel = CreateText(lesson, lessonNumber);
        button.AddChild(pictureView);
        button.AddChild(textStackPanel);
        return button;
    }

    private static HowToPlayPictureView CreatePicture(HowToPlayLesson lesson)
    {
        HowToPlayPage firstPage = lesson.Pages[FirstPageIndex];
        var pictureView = new HowToPlayPictureView(PictureWidth, PictureHeight)
        {
            Picture = firstPage.Picture,
        };
        ViewFactory.CenterHorizontally(pictureView);
        pictureView.Y = PictureY;
        return pictureView;
    }

    private static StackPanel CreateText(HowToPlayLesson lesson, int lessonNumber)
    {
        string numberText = lessonNumber.ToString(CultureInfo.CurrentCulture);
        Label numberLabel = ViewFactory.CreateUntranslatedLabel(numberText, TextStyleCatalog.RoomHostChip);
        Label titleLabel = ViewFactory.CreateLabel(lesson.TitleKey, TextStyleCatalog.HowToPlayCardTitle, TitleWidth);
        var titleStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = NumberSpacing,
        };
        titleStackPanel.AddChild(numberLabel);
        titleStackPanel.AddChild(titleLabel);
        Label summaryLabel = ViewFactory.CreateLabel(lesson.SummaryKey, TextStyleCatalog.RoomModeDetail, TextWidth);
        string pageCountText = HowToPlayText.DescribePageCount(lesson);
        Label pageCountLabel = ViewFactory.CreateUntranslatedLabel(pageCountText, TextStyleCatalog.RoomModeCaption);
        var textStackPanel = new StackPanel
        {
            X = TextX,
            Y = TextY,
            Spacing = TextSpacing,
        };
        textStackPanel.AddChild(titleStackPanel);
        textStackPanel.AddChild(summaryLabel);
        textStackPanel.AddChild(pageCountLabel);
        return textStackPanel;
    }
}
