using System;
using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Client.Theme;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public sealed class HowToPlayViewModel : ViewModel
{
    private const int FirstIndex = 0;
    private const int OneStep = 1;

    private int _lessonIndex;
    private int _pageIndex;

    public HowToPlayViewModel()
    {
        Lessons = HowToPlayLessons.All;
        ShowPage(FirstIndex, FirstIndex);
    }

    public IReadOnlyList<HowToPlayLesson> Lessons { get; }

    public bool IsOpen
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public bool IsLessonShown
    {
        get => Get<bool>();
        private set => Set(value);
    }

    [DependsOn(nameof(IsLessonShown))]
    public bool IsCatalogShown => !IsLessonShown;

    public string LessonNumberText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string LessonTitleKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public HowToPlayPicture PagePicture
    {
        get => Get<HowToPlayPicture>();
        private set => Set(value);
    }

    public string PageTitleKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string PageTextKey
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool ShowsWallKeys
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string PageNumberText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public bool CanGoToPreviousPage
    {
        get => Get<bool>();
        private set => Set(value);
    }

    public string NextButtonText
    {
        get => Get<string>();
        private set => Set(value);
    }

    public void Open()
    {
        IsLessonShown = false;
        IsOpen = true;
    }

    public void Close()
    {
        IsOpen = false;
    }

    public void OpenLesson(int lessonIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lessonIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(lessonIndex, Lessons.Count);

        ShowPage(lessonIndex, FirstIndex);
        IsLessonShown = true;
    }

    public void GoToPreviousPage()
    {
        if (!CanGoToPreviousPage)
        {
            return;
        }

        if (_pageIndex > FirstIndex)
        {
            ShowPage(_lessonIndex, _pageIndex - OneStep);
            return;
        }

        int previousLessonIndex = _lessonIndex - OneStep;
        int previousLastPageIndex = Lessons[previousLessonIndex].Pages.Count - OneStep;
        ShowPage(previousLessonIndex, previousLastPageIndex);
    }

    public void GoForward()
    {
        if (!IsLastPage())
        {
            ShowPage(_lessonIndex, _pageIndex + OneStep);
            return;
        }

        if (!IsLastLesson())
        {
            ShowPage(_lessonIndex + OneStep, FirstIndex);
            return;
        }

        IsLessonShown = false;
    }

    public void ShowCatalog()
    {
        IsLessonShown = false;
    }

    public void GoBack()
    {
        if (IsLessonShown)
        {
            IsLessonShown = false;
            return;
        }

        IsOpen = false;
    }

    private void ShowPage(int lessonIndex, int pageIndex)
    {
        _lessonIndex = lessonIndex;
        _pageIndex = pageIndex;
        HowToPlayLesson lesson = Lessons[lessonIndex];
        HowToPlayPage page = lesson.Pages[pageIndex];
        LessonNumberText = HowToPlayText.DescribeLessonNumber(lessonIndex + OneStep, Lessons.Count);
        LessonTitleKey = lesson.TitleKey;
        PagePicture = page.Picture;
        PageTitleKey = page.TitleKey;
        PageTextKey = page.TextKey;
        ShowsWallKeys = page.ShowsWallKeys;
        PageNumberText = HowToPlayText.DescribePageNumber(pageIndex + OneStep, lesson.Pages.Count);
        CanGoToPreviousPage = pageIndex > FirstIndex || lessonIndex > FirstIndex;
        NextButtonText = DescribeNextButton();
    }

    private string DescribeNextButton()
    {
        if (!IsLastPage())
        {
            return Strings.HowToPlayNextButton;
        }

        if (!IsLastLesson())
        {
            HowToPlayLesson nextLesson = Lessons[_lessonIndex + OneStep];
            return HowToPlayText.DescribeNextLesson(nextLesson);
        }

        return Strings.HowToPlayCatalogButton;
    }

    private bool IsLastPage()
    {
        int lastPageIndex = Lessons[_lessonIndex].Pages.Count - OneStep;
        return _pageIndex == lastPageIndex;
    }

    private bool IsLastLesson()
    {
        int lastLessonIndex = Lessons.Count - OneStep;
        return _lessonIndex == lastLessonIndex;
    }
}
