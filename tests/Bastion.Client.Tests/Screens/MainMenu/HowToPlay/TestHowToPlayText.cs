using System;
using System.Globalization;
using Bastion.Client.Screens.MainMenu.HowToPlay;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.HowToPlay;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestHowToPlayText : IDisposable
{
    private const string SpanishCultureName = "es-MX";
    private const int JumpLessonIndex = 2;
    private const int WallLessonIndex = 1;
    private const int BlockLessonIndex = 3;
    private const int SecondLessonNumber = 2;
    private const int LessonCount = 7;
    private const int FirstPageNumber = 1;
    private const int PageCount = 3;

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;
    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;

    public TestHowToPlayText()
    {
        var spanish = CultureInfo.GetCultureInfo(SpanishCultureName);
        CultureInfo.CurrentUICulture = spanish;
        CultureInfo.CurrentCulture = spanish;
    }

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _originalUiCulture;
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Theory]
    [InlineData(JumpLessonIndex, "1 página")]
    [InlineData(WallLessonIndex, "3 páginas")]
    public void DescribePageCount_Lesson_CountsItsPages(int lessonIndex, string expectedText)
    {
        HowToPlayLesson lesson = HowToPlayLessons.All[lessonIndex];

        string pageCountText = HowToPlayText.DescribePageCount(lesson);

        Assert.Equal(expectedText, pageCountText);
    }

    [Fact]
    public void DescribeLessonNumber_SecondOfSeven_WritesTheLessonNumber()
    {
        string lessonNumberText = HowToPlayText.DescribeLessonNumber(SecondLessonNumber, LessonCount);

        Assert.Equal("LECCIÓN 2 DE 7", lessonNumberText);
    }

    [Fact]
    public void DescribePageNumber_FirstOfThree_WritesThePageNumber()
    {
        string pageNumberText = HowToPlayText.DescribePageNumber(FirstPageNumber, PageCount);

        Assert.Equal("Página 1 de 3", pageNumberText);
    }

    [Fact]
    public void DescribeNextLesson_BlockLesson_NamesTheLesson()
    {
        HowToPlayLesson nextLesson = HowToPlayLessons.All[BlockLessonIndex];

        string nextLessonText = HowToPlayText.DescribeNextLesson(nextLesson);

        Assert.Equal("Siguiente: Bloquear sin encerrar →", nextLessonText);
    }
}
