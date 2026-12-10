using System;
using Bastion.Client.Localization;
using Bastion.Client.Screens.MainMenu.HowToPlay;
using Bastion.Client.Theme;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.HowToPlay;

public sealed class TestHowToPlayViewModel
{
    private const int MoveLessonIndex = 0;
    private const int WallLessonIndex = 1;
    private const int JumpLessonIndex = 2;
    private const int FourPlayersLessonIndex = 6;
    private const int MissingLessonIndex = 7;
    private const int NegativeLessonIndex = -1;
    private const int WallLessonNumber = 2;
    private const int LessonCount = 7;
    private const int FirstPageNumber = 1;
    private const int WallPageCount = 3;

    private readonly HowToPlayViewModel _viewModel = new();

    [Fact]
    public void Open_Closed_ShowsTheCatalog()
    {
        _viewModel.Open();

        Assert.Equal((true, true), (_viewModel.IsOpen, _viewModel.IsCatalogShown));
    }

    [Fact]
    public void Open_LessonWasShownBeforeClosing_ShowsTheCatalog()
    {
        _viewModel.Open();
        _viewModel.OpenLesson(WallLessonIndex);
        _viewModel.Close();

        _viewModel.Open();

        Assert.True(_viewModel.IsCatalogShown);
    }

    [Fact]
    public void OpenLesson_WallLesson_ShowsItsFirstPage()
    {
        _viewModel.Open();

        _viewModel.OpenLesson(WallLessonIndex);

        Assert.Equal(
            (true, nameof(Strings.HowToPlayWallTitle), nameof(Strings.HowToPlayGrooveTitle), true),
            (_viewModel.IsLessonShown, _viewModel.LessonTitleKey, _viewModel.PageTitleKey, _viewModel.CanGoToPreviousPage));
    }

    [Theory]
    [InlineData(NegativeLessonIndex)]
    [InlineData(MissingLessonIndex)]
    public void OpenLesson_IndexOutsideTheCatalog_Throws(int lessonIndex)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _viewModel.OpenLesson(lessonIndex));
    }

    [Fact]
    public void GoForward_FirstOfThreePages_ShowsTheSecondPage()
    {
        _viewModel.OpenLesson(WallLessonIndex);

        _viewModel.GoForward();

        Assert.Equal(
            (nameof(Strings.HowToPlayRotationTitle), true, true),
            (_viewModel.PageTitleKey, _viewModel.ShowsWallKeys, _viewModel.CanGoToPreviousPage));
    }

    [Fact]
    public void GoForward_LastPageOfALesson_ShowsTheNextLesson()
    {
        _viewModel.OpenLesson(JumpLessonIndex);

        _viewModel.GoForward();

        Assert.Equal(
            (nameof(Strings.HowToPlayBlockLessonTitle), nameof(Strings.HowToPlayTrapTitle)),
            (_viewModel.LessonTitleKey, _viewModel.PageTitleKey));
    }

    [Fact]
    public void GoForward_LastPageOfTheLastLesson_ShowsTheCatalog()
    {
        _viewModel.Open();
        _viewModel.OpenLesson(FourPlayersLessonIndex);

        _viewModel.GoForward();

        Assert.Equal((true, true), (_viewModel.IsOpen, _viewModel.IsCatalogShown));
    }

    [Fact]
    public void GoForward_FirstOfThreePages_OffersTheNextPage()
    {
        _viewModel.OpenLesson(WallLessonIndex);

        _viewModel.GoForward();

        Assert.Equal(Strings.HowToPlayNextButton, _viewModel.NextButtonText);
    }

    [Fact]
    public void GoForward_SecondToLastPage_OffersTheNextLesson()
    {
        _viewModel.OpenLesson(WallLessonIndex);
        _viewModel.GoForward();

        _viewModel.GoForward();

        string expectedText = HowToPlayText.DescribeNextLesson(HowToPlayLessons.All[JumpLessonIndex]);
        Assert.Equal(expectedText, _viewModel.NextButtonText);
    }

    [Fact]
    public void GoForward_LastPageOfALesson_ShowsTheNextLessonPicture()
    {
        _viewModel.OpenLesson(JumpLessonIndex);

        _viewModel.GoForward();

        Assert.Equal(HowToPlayPicture.TrappedPawn, _viewModel.PagePicture);
    }

    [Fact]
    public void OpenLesson_FourPlayersLesson_OffersTheCatalog()
    {
        _viewModel.OpenLesson(FourPlayersLessonIndex);

        Assert.Equal(Strings.HowToPlayCatalogButton, _viewModel.NextButtonText);
    }

    [Fact]
    public void OpenLesson_WallLesson_NumbersTheLessonAndPage()
    {
        _viewModel.OpenLesson(WallLessonIndex);

        string expectedLessonText = HowToPlayText.DescribeLessonNumber(WallLessonNumber, LessonCount);
        string expectedPageText = HowToPlayText.DescribePageNumber(FirstPageNumber, WallPageCount);
        Assert.Equal((expectedLessonText, expectedPageText), (_viewModel.LessonNumberText, _viewModel.PageNumberText));
    }

    [Fact]
    public void GoToPreviousPage_SecondPage_ShowsTheFirstPage()
    {
        _viewModel.OpenLesson(MoveLessonIndex);
        _viewModel.GoForward();

        _viewModel.GoToPreviousPage();

        Assert.Equal(nameof(Strings.HowToPlayGoalTitle), _viewModel.PageTitleKey);
    }

    [Fact]
    public void GoToPreviousPage_FirstPageOfWallLesson_ShowsTheLastPageOfMoveLesson()
    {
        _viewModel.OpenLesson(WallLessonIndex);

        _viewModel.GoToPreviousPage();

        Assert.Equal(
            (nameof(Strings.HowToPlayMoveTitle), nameof(Strings.HowToPlayStepTitle)),
            (_viewModel.LessonTitleKey, _viewModel.PageTitleKey));
    }

    [Fact]
    public void OpenLesson_MoveLesson_CannotGoToPreviousPage()
    {
        _viewModel.OpenLesson(MoveLessonIndex);

        Assert.False(_viewModel.CanGoToPreviousPage);
    }

    [Fact]
    public void GoToPreviousPage_FirstPage_StaysOnTheFirstPage()
    {
        _viewModel.OpenLesson(MoveLessonIndex);

        _viewModel.GoToPreviousPage();

        Assert.Equal(nameof(Strings.HowToPlayGoalTitle), _viewModel.PageTitleKey);
    }

    [Fact]
    public void ShowCatalog_LessonShown_ShowsTheCatalog()
    {
        _viewModel.Open();
        _viewModel.OpenLesson(MoveLessonIndex);

        _viewModel.ShowCatalog();

        Assert.Equal((true, true), (_viewModel.IsOpen, _viewModel.IsCatalogShown));
    }

    [Fact]
    public void GoBack_LessonShown_ShowsTheCatalog()
    {
        _viewModel.Open();
        _viewModel.OpenLesson(MoveLessonIndex);

        _viewModel.GoBack();

        Assert.Equal((true, true), (_viewModel.IsOpen, _viewModel.IsCatalogShown));
    }

    [Fact]
    public void GoBack_CatalogShown_Closes()
    {
        _viewModel.Open();

        _viewModel.GoBack();

        Assert.False(_viewModel.IsOpen);
    }

    [Fact]
    public void Close_LessonShown_Closes()
    {
        _viewModel.Open();
        _viewModel.OpenLesson(MoveLessonIndex);

        _viewModel.Close();

        Assert.False(_viewModel.IsOpen);
    }
}
