using System;
using System.Globalization;
using Bastion.Client.Localization;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public static class HowToPlayText
{
    private const int OnePage = 1;

    public static string DescribePageCount(HowToPlayLesson lesson)
    {
        ArgumentNullException.ThrowIfNull(lesson);

        int pageCount = lesson.Pages.Count;
        if (pageCount == OnePage)
        {
            return Strings.HowToPlayOnePage;
        }

        return string.Format(CultureInfo.CurrentCulture, Strings.HowToPlayPageCountFormat, pageCount);
    }

    public static string DescribeLessonNumber(int lessonNumber, int lessonCount)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.HowToPlayLessonNumberFormat, lessonNumber, lessonCount);
    }

    public static string DescribePageNumber(int pageNumber, int pageCount)
    {
        return string.Format(CultureInfo.CurrentCulture, Strings.HowToPlayPageNumberFormat, pageNumber, pageCount);
    }

    public static string DescribeNextLesson(HowToPlayLesson nextLesson)
    {
        ArgumentNullException.ThrowIfNull(nextLesson);

        string nextLessonTitle = Strings.ResourceManager.GetString(nextLesson.TitleKey, CultureInfo.CurrentUICulture)
            ?? nextLesson.TitleKey;
        return string.Format(CultureInfo.CurrentCulture, Strings.HowToPlayNextLessonFormat, nextLessonTitle);
    }
}
