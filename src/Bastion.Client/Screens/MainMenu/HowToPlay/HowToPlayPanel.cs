using System;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public sealed class HowToPlayPanel : Panel
{
    private const float PanelWidth = 920;
    private const float PanelHeight = 560;
    private const float PaddingX = 28;
    private const float PaddingTop = 26;
    private const float PaddingBottom = 28;
    private const float ContentWidth = PanelWidth - (PaddingX * HorizontalSideCount);
    private const float ContentHeight = PanelHeight - PaddingTop - PaddingBottom;
    private const float SectionSpacing = 16;
    private const float CloseButtonSize = 44;
    private const float HeaderTextSpacing = 4;
    private const int CardsPerRow = 4;
    private const int FirstLessonIndex = 0;
    private const int OneLesson = 1;
    private const float CardColumnSpacing = 16;
    private const float CardRowSpacing = 14;
    private const float BackButtonWidth = 160;
    private const float NavigationButtonHeight = 48;
    private const float PreviousButtonWidth = 150;
    private const float NextButtonWidth = 300;
    private const float NavigationSpacing = 12;
    private const float PictureWidth = 517;
    private const float PictureHeight = 337;
    private const float BodySpacing = 28;
    private const float PageTextWidth = ContentWidth - PictureWidth - BodySpacing;
    private const float PageTextSpacing = 12;
    private const float KeyChipHeight = 26;
    private const float KeyChipPaddingX = 8;
    private const float KeyChipRadius = 7;
    private const float KeyChipBorderWidth = 1.5f;
    private const float KeySpacing = 6;
    private const float KeyGroupSpacing = 16;
    private const int HorizontalSideCount = 2;

    private readonly HowToPlayViewModel _viewModel;

    public HowToPlayPanel(HowToPlayViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        BindingContext = viewModel;
        Width = PanelWidth;
        WidthUnits = DimensionUnitType.Absolute;
        Height = PanelHeight;
        HeightUnits = DimensionUnitType.Absolute;
        Anchor(Gum.Wireframe.Anchor.Center);
        StackPanel catalogStackPanel = CreateCatalog();
        Panel lessonPanel = CreateLesson();
        AddChild(catalogStackPanel);
        AddChild(lessonPanel);
        CardSkin.Apply(Visual);
    }

    private StackPanel CreateCatalog()
    {
        var catalogStackPanel = new StackPanel
        {
            X = PaddingX,
            Y = PaddingTop,
            Spacing = SectionSpacing,
        };
        catalogStackPanel.SetBinding(nameof(IsVisible), nameof(HowToPlayViewModel.IsCatalogShown));
        Panel headerPanel = CreateCatalogHeader();
        StackPanel cardsStackPanel = CreateCards();
        catalogStackPanel.AddChild(headerPanel);
        catalogStackPanel.AddChild(cardsStackPanel);
        return catalogStackPanel;
    }

    private Panel CreateCatalogHeader()
    {
        Label titleLabel = ViewFactory.CreateLabel(nameof(Strings.HowToPlayTitle), TextStyleCatalog.MenuTitle);
        Label subtitleLabel = ViewFactory.CreateLabel(nameof(Strings.HowToPlaySubtitle), TextStyleCatalog.MenuTagline);
        var textStackPanel = new StackPanel
        {
            Spacing = HeaderTextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(subtitleLabel);
        ViewFactory.CenterVertically(textStackPanel);
        Panel headerPanel = CreateHeaderRow();
        headerPanel.AddChild(textStackPanel);
        headerPanel.AddChild(CreateCloseButton());
        return headerPanel;
    }

    private StackPanel CreateCards()
    {
        var cardsStackPanel = new StackPanel
        {
            Spacing = CardRowSpacing,
        };
        for (int firstIndex = FirstLessonIndex; firstIndex < _viewModel.Lessons.Count; firstIndex += CardsPerRow)
        {
            StackPanel rowStackPanel = CreateCardRow(firstIndex);
            cardsStackPanel.AddChild(rowStackPanel);
        }

        return cardsStackPanel;
    }

    private StackPanel CreateCardRow(int firstIndex)
    {
        var rowStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = CardColumnSpacing,
        };
        int endIndex = Math.Min(firstIndex + CardsPerRow, _viewModel.Lessons.Count);
        for (int lessonIndex = firstIndex; lessonIndex < endIndex; lessonIndex++)
        {
            Button cardButton = CreateCard(lessonIndex);
            rowStackPanel.AddChild(cardButton);
        }

        return rowStackPanel;
    }

    private Button CreateCard(int lessonIndex)
    {
        HowToPlayLesson lesson = _viewModel.Lessons[lessonIndex];
        int lessonNumber = lessonIndex + OneLesson;
        EventHandler openLesson = (_, _) => _viewModel.OpenLesson(lessonIndex);
        return HowToPlayCardView.Create(lesson, lessonNumber, openLesson);
    }

    private Panel CreateLesson()
    {
        var lessonPanel = new Panel
        {
            X = PaddingX,
            Y = PaddingTop,
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = ContentHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        lessonPanel.SetBinding(nameof(IsVisible), nameof(HowToPlayViewModel.IsLessonShown));
        var lessonStackPanel = new StackPanel
        {
            Spacing = SectionSpacing,
        };
        lessonStackPanel.AddChild(CreateLessonHeader());
        lessonStackPanel.AddChild(CreatePageBody());
        lessonPanel.AddChild(lessonStackPanel);
        lessonPanel.AddChild(CreateNavigation());
        return lessonPanel;
    }

    private Panel CreateLessonHeader()
    {
        Button backButton = ViewFactory.CreateButton(
            nameof(Strings.HowToPlayBackButton),
            BackButtonWidth,
            CloseButtonSize);
        ButtonSkin.CreateAndAttach(backButton, ButtonLookCatalog.Pill);
        ViewFactory.CenterVertically(backButton);
        backButton.Click += HandleBackClick;
        Label lessonNumberLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(HowToPlayViewModel.LessonNumberText),
            TextStyleCatalog.StepKicker);
        Label lessonTitleLabel = ViewFactory.CreateLabel(string.Empty, TextStyleCatalog.BadgeTitle);
        lessonTitleLabel.SetBinding(nameof(Label.Text), nameof(HowToPlayViewModel.LessonTitleKey));
        var titleStackPanel = new StackPanel
        {
            X = BackButtonWidth + SectionSpacing,
            Spacing = HeaderTextSpacing,
        };
        titleStackPanel.AddChild(lessonNumberLabel);
        titleStackPanel.AddChild(lessonTitleLabel);
        ViewFactory.CenterVertically(titleStackPanel);
        Panel headerPanel = CreateHeaderRow();
        headerPanel.AddChild(backButton);
        headerPanel.AddChild(titleStackPanel);
        headerPanel.AddChild(CreateCloseButton());
        return headerPanel;
    }

    private void HandleBackClick(object? sender, EventArgs e)
    {
        _viewModel.ShowCatalog();
    }

    private static StackPanel CreatePageBody()
    {
        var pictureView = new HowToPlayPictureView(PictureWidth, PictureHeight);
        pictureView.SetBinding(nameof(HowToPlayPictureView.Picture), nameof(HowToPlayViewModel.PagePicture));
        var bodyStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = BodySpacing,
        };
        bodyStackPanel.AddChild(pictureView);
        bodyStackPanel.AddChild(CreatePageText());
        return bodyStackPanel;
    }

    private static StackPanel CreatePageText()
    {
        Label titleLabel = ViewFactory.CreateBoundLabel(
            nameof(HowToPlayViewModel.PageTitleKey),
            TextStyleCatalog.HowToPlayPageTitle,
            PageTextWidth);
        Label textLabel = ViewFactory.CreateBoundLabel(
            nameof(HowToPlayViewModel.PageTextKey),
            TextStyleCatalog.HowToPlayPageText,
            PageTextWidth);
        StackPanel keysStackPanel = CreateWallKeys();
        var textStackPanel = new StackPanel
        {
            Spacing = PageTextSpacing,
        };
        textStackPanel.AddChild(titleLabel);
        textStackPanel.AddChild(textLabel);
        textStackPanel.AddChild(keysStackPanel);
        return textStackPanel;
    }

    private static StackPanel CreateWallKeys()
    {
        var keysStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = KeyGroupSpacing,
        };
        keysStackPanel.SetBinding(nameof(IsVisible), nameof(HowToPlayViewModel.ShowsWallKeys));
        keysStackPanel.AddChild(CreateKey(nameof(Strings.HowToPlayRotateKey), nameof(Strings.HowToPlayRotateAction)));
        keysStackPanel.AddChild(CreateKey(nameof(Strings.HowToPlayPlaceKey), nameof(Strings.HowToPlayPlaceAction)));
        keysStackPanel.AddChild(CreateKey(nameof(Strings.HowToPlayCancelKey), nameof(Strings.HowToPlayCancelAction)));
        return keysStackPanel;
    }

    private static StackPanel CreateKey(string keyTextKey, string actionTextKey)
    {
        var chipPanel = new Panel
        {
            Width = KeyChipPaddingX,
            WidthUnits = DimensionUnitType.RelativeToChildren,
            Height = KeyChipHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        RectangleRuntime background = ShapeFactory.CreateRounded(Palette.White, KeyChipRadius);
        background.StrokeColor = Palette.BorderStrong;
        background.StrokeWidth = KeyChipBorderWidth;
        ShapeFactory.InsertBehindContent(chipPanel.Visual, background);
        Label keyLabel = ViewFactory.CreateLabel(keyTextKey, TextStyleCatalog.HowToPlayKey);
        keyLabel.X = KeyChipPaddingX / HorizontalSideCount;
        ViewFactory.CenterVertically(keyLabel);
        chipPanel.AddChild(keyLabel);
        Label actionLabel = ViewFactory.CreateLabel(actionTextKey, TextStyleCatalog.Hint);
        ViewFactory.CenterVertically(actionLabel);
        var keyStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = KeySpacing,
        };
        keyStackPanel.AddChild(chipPanel);
        keyStackPanel.AddChild(actionLabel);
        return keyStackPanel;
    }

    private Panel CreateNavigation()
    {
        Label pageNumberLabel = ViewFactory.CreateBoundUntranslatedLabel(
            nameof(HowToPlayViewModel.PageNumberText),
            TextStyleCatalog.SectionLabel);
        ViewFactory.CenterVertically(pageNumberLabel);
        Button previousButton = ViewFactory.CreateButton(
            nameof(Strings.HowToPlayPreviousButton),
            PreviousButtonWidth,
            NavigationButtonHeight);
        ButtonSkin.CreateAndAttach(previousButton, ButtonLookCatalog.Secondary);
        previousButton.SetBinding(nameof(IsEnabled), nameof(HowToPlayViewModel.CanGoToPreviousPage));
        previousButton.Click += HandlePreviousClick;
        Button nextButton = ViewFactory.CreateBoundUntranslatedButton(
            nameof(HowToPlayViewModel.NextButtonText),
            NextButtonWidth,
            NavigationButtonHeight);
        ButtonSkin.CreateAndAttach(nextButton, ButtonLookCatalog.Primary);
        nextButton.Click += HandleNextClick;
        var buttonsStackPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = NavigationSpacing,
        };
        buttonsStackPanel.AddChild(previousButton);
        buttonsStackPanel.AddChild(nextButton);
        buttonsStackPanel.Anchor(Gum.Wireframe.Anchor.Right);
        var navigationPanel = new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = NavigationButtonHeight,
            HeightUnits = DimensionUnitType.Absolute,
        };
        navigationPanel.Anchor(Gum.Wireframe.Anchor.Bottom);
        navigationPanel.AddChild(pageNumberLabel);
        navigationPanel.AddChild(buttonsStackPanel);
        return navigationPanel;
    }

    private void HandlePreviousClick(object? sender, EventArgs e)
    {
        _viewModel.GoToPreviousPage();
    }

    private void HandleNextClick(object? sender, EventArgs e)
    {
        _viewModel.GoForward();
    }

    private Button CreateCloseButton()
    {
        Button closeButton = ViewFactory.CreateButton(
            nameof(Strings.HowToPlayCloseButton),
            CloseButtonSize,
            CloseButtonSize);
        ButtonSkin.CreateAndAttach(closeButton, ButtonLookCatalog.Pill);
        closeButton.Anchor(Gum.Wireframe.Anchor.Right);
        closeButton.Click += HandleCloseClick;
        return closeButton;
    }

    private void HandleCloseClick(object? sender, EventArgs e)
    {
        _viewModel.Close();
    }

    private static Panel CreateHeaderRow()
    {
        return new Panel
        {
            Width = ContentWidth,
            WidthUnits = DimensionUnitType.Absolute,
            Height = CloseButtonSize,
            HeightUnits = DimensionUnitType.Absolute,
        };
    }
}
