namespace Bastion.Client.Theme;

public static class TextStyleCatalog
{
    public static TextStyle Title { get; } = new(FontCatalog.Display, fontSize: 34, Palette.Ink);

    public static TextStyle Tagline { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.Muted);

    public static TextStyle EntranceTitle { get; } = new(FontCatalog.Display, fontSize: 46, Palette.Ink);

    public static TextStyle EntranceTagline { get; } = new(FontCatalog.Bold, fontSize: 15, Palette.Muted);

    public static TextStyle EntranceQuestion { get; } = new(FontCatalog.Display, fontSize: 32, Palette.Ink);

    public static TextStyle StepKicker { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Accent);

    public static TextStyle CheckBoxText { get; } = new(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle PlainButton { get; } = new(FontCatalog.ExtraBold, fontSize: 14, Palette.Accent);

    public static TextStyle FieldLabel { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Body);

    public static TextStyle FieldText { get; } = new(FontCatalog.Bold, fontSize: 16, Palette.Ink);

    public static TextStyle Placeholder { get; } = new(
        FontCatalog.SemiBold,
        fontSize: 15,
        Palette.Placeholder);

    public static TextStyle FieldError { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Error);

    public static TextStyle PrimaryButton { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.White);

    public static TextStyle SecondaryButton { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SmallButton { get; } = new(FontCatalog.ExtraBold, fontSize: 14, Palette.Body);

    public static TextStyle HoverHint { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.White);

    public static TextStyle Picker { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Body);

    public static TextStyle Divider { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Muted);

    public static TextStyle Hint { get; } = new(FontCatalog.SemiBold, fontSize: 13, Palette.Muted);

    public static TextStyle PasswordRuleMet { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Success);

    public static TextStyle NoticeTitle { get; } = new(FontCatalog.ExtraBold, fontSize: 14, Palette.Ink);

    public static TextStyle NoticeMessage { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.Ink);

    public static TextStyle DialogTitle { get; } = new(FontCatalog.Display, fontSize: 21, Palette.Ink);

    public static TextStyle DialogMessage { get; } = new(FontCatalog.SemiBold, fontSize: 15, Palette.Body);

    public static TextStyle MenuTitle { get; } = new(FontCatalog.Display, fontSize: 30, Palette.Ink);

    public static TextStyle MenuTagline { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Muted);

    public static TextStyle HeroTitle { get; } = new(FontCatalog.Display, fontSize: 23, Palette.White);

    public static TextStyle HeroDetail { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.HeroDetail);

    public static TextStyle SearchToastTitle { get; } = new(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle SearchToastDetail { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle SearchToastElapsed { get; } = new(FontCatalog.ExtraBold, fontSize: 18, Palette.Accent);

    public static TextStyle HeroQueuedTitle { get; } = new(FontCatalog.Display, fontSize: 23, Palette.AccentDark);

    public static TextStyle HeroQueuedDetail { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.Body);

    public static TextStyle HeroUnavailableTitle { get; } = new(
        FontCatalog.Display,
        fontSize: 23,
        Palette.HeroUnavailableInk);

    public static TextStyle HeroUnavailableDetail { get; } = new(
        FontCatalog.Bold,
        fontSize: 14,
        Palette.HeroUnavailableInk);

    public static TextStyle IdentityName { get; } = new(FontCatalog.ExtraBold, fontSize: 17, Palette.Ink);

    public static TextStyle IdentityDetail { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle SectionLabel { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Muted);

    public static TextStyle ChatAuthor { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Ink);

    public static TextStyle ChatOwnAuthor { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Accent);

    public static TextStyle Version { get; } = new(FontCatalog.Bold, fontSize: 12, Palette.Muted);

    public static TextStyle MatchEndKind { get; } = new(FontCatalog.ExtraBold, fontSize: 12, Palette.Accent);

    public static TextStyle MatchEndTitle { get; } = new(FontCatalog.Display, fontSize: 40, Palette.Ink);

    public static TextStyle MatchEndReason { get; } = new(FontCatalog.Bold, fontSize: 16, Palette.Body);

    public static TextStyle MatchEndElo { get; } = new(FontCatalog.Display, fontSize: 28, Palette.Ink);

    public static TextStyle EloGain { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Success);

    public static TextStyle EloLoss { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Error);

    public static TextStyle MatchEndSummary { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle DangerButton { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Error);

    public static TextStyle RunningClock { get; } = new(FontCatalog.ExtraBold, fontSize: 17, Palette.Ink);

    public static TextStyle WaitingClock { get; } = new(FontCatalog.ExtraBold, fontSize: 17, Palette.Muted);

    public static TextStyle LowClock { get; } = new(FontCatalog.ExtraBold, fontSize: 17, Palette.Error);

    public static TextStyle BadgeTitle { get; } = new(FontCatalog.Display, fontSize: 22, Palette.Ink);

    public static TextStyle BadgeDetail { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.Body);

    public static TextStyle BadgeNote { get; } = new(FontCatalog.SemiBold, fontSize: 13, Palette.Muted);

    public static TextStyle CountdownRunning { get; } =
        new(FontCatalog.ExtraBold, fontSize: 24, Palette.Warning);

    public static TextStyle CountdownEnding { get; } = new(FontCatalog.ExtraBold, fontSize: 24, Palette.Accent);

    public static TextStyle RivalAwayTitle { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle RivalAwayDetail { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle PlayerAway { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Warning);

    public static TextStyle PlayerDrawOffer { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Info);

    public static TextStyle RoomTitle { get; } = new(FontCatalog.Display, fontSize: 26, Palette.Ink);

    public static TextStyle RoomHostChip { get; } = new(FontCatalog.ExtraBold, fontSize: 12, Palette.Accent);

    public static TextStyle RoomReadyChip { get; } =
        new(FontCatalog.ExtraBold, fontSize: 12, Palette.Success);

    public static TextStyle RoomWaitingChip { get; } =
        new(FontCatalog.ExtraBold, fontSize: 12, Palette.Warning);

    public static TextStyle RoomFriendlyChip { get; } =
        new(FontCatalog.ExtraBold, fontSize: 12, Palette.Info);

    public static TextStyle RoomValue { get; } = new(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomCodeLetter { get; } = new(FontCatalog.ExtraBold, fontSize: 22, Palette.Ink);

    public static TextStyle JoinCodeLetter { get; } = new(FontCatalog.ExtraBold, fontSize: 28, Palette.Ink);

    public static TextStyle RoomFooterPositive { get; } =
        new(FontCatalog.Bold, fontSize: 14, Palette.Success);

    public static TextStyle RoomFooterNeutral { get; } = new(FontCatalog.Bold, fontSize: 14, Palette.Body);

    public static TextStyle RoomModeName { get; } = new(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomModeDetail { get; } = new(FontCatalog.Bold, fontSize: 12, Palette.Body);

    public static TextStyle RoomModeCaption { get; } = new(FontCatalog.Bold, fontSize: 12, Palette.Muted);

    public static TextStyle RoomStepperValue { get; } = new(FontCatalog.ExtraBold, fontSize: 20, Palette.Ink);

    public static TextStyle RoomClockSelected { get; } =
        new(FontCatalog.ExtraBold, fontSize: 15, Palette.White);

    public static TextStyle RoomClockIdle { get; } = new(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomFriendly { get; } = new(FontCatalog.Bold, fontSize: 13, Palette.Info);

    public static TextStyle RoomSeatName { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle RoomFreeSeat { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Body);

    public static TextStyle LeaderboardTitle { get; } = new(FontCatalog.Display, fontSize: 21, Palette.Ink);

    public static TextStyle LongNickname { get; } = new(FontCatalog.Display, fontSize: 17, Palette.Ink);

    public static TextStyle LeaderboardPosition { get; } = new(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Muted);

    public static TextStyle LeaderboardTopPosition { get; } = new(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Accent);

    public static TextStyle LeaderboardNickname { get; } = new(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Ink);

    public static TextStyle LeaderboardElo { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SettingsRowTitle { get; } = new(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SettingsRowDetail { get; } = new(
        FontCatalog.SemiBold,
        fontSize: 13,
        Palette.Muted);

    public static TextStyle SettingsSectionItem { get; } = new(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Accent);

    public static TextStyle HowToPlayCardTitle { get; } = new(FontCatalog.Display, fontSize: 17, Palette.Ink);

    public static TextStyle HowToPlayPageTitle { get; } = new(FontCatalog.Display, fontSize: 25, Palette.Ink);

    public static TextStyle HowToPlayPageText { get; } = new(FontCatalog.SemiBold, fontSize: 16, Palette.Body);

    public static TextStyle HowToPlayKey { get; } = new(FontCatalog.ExtraBold, fontSize: 13, Palette.Ink);
}
