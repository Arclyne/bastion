using System;
using System.Globalization;
using Bastion.Client.Screens.MainMenu.Chat;
using Bastion.Client.Tests.Fakes;
using Bastion.Client.Tests.Localization;
using Xunit;

namespace Bastion.Client.Tests.Screens.MainMenu.Chat;

[Collection(nameof(GlobalCultureCollectionDefinition))]
public sealed class TestChatTimeText : IDisposable
{
    private const string SpanishCultureName = "es-MX";
    private const string TwentyFourHourFormat = "HH:mm";

    private static readonly DateTime _afternoonMoment = new(2026, 12, 11, 18, 37, 0, DateTimeKind.Utc);

    private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
    private readonly ManualTimeProvider _timeProvider = new(_afternoonMoment);

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _originalCulture;
    }

    [Fact]
    public void FormatMoment_AfternoonInSpanish_UsesTwentyFourHourClock()
    {
        CultureInfo.CurrentCulture = new CultureInfo(SpanishCultureName);
        DateTime localMoment = TimeZoneInfo.ConvertTimeFromUtc(_afternoonMoment, _timeProvider.LocalTimeZone);
        string expectedTime = localMoment.ToString(TwentyFourHourFormat, CultureInfo.InvariantCulture);

        string shownMoment = ChatTimeText.FormatMoment(_afternoonMoment, _timeProvider);

        Assert.EndsWith(expectedTime, shownMoment, StringComparison.Ordinal);
    }
}
