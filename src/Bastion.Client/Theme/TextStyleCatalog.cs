namespace Bastion.Client.Theme;

public static class TextStyleCatalog
{
    public static TextStyle Title { get; } = new TextStyle(FontCatalog.Display, fontSize: 34, Palette.Ink);

    public static TextStyle Tagline { get; } = new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.Muted);

    public static TextStyle FieldLabel { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Body);

    public static TextStyle FieldText { get; } = new TextStyle(FontCatalog.Bold, fontSize: 16, Palette.Ink);

    public static TextStyle Placeholder { get; } = new TextStyle(
        FontCatalog.SemiBold,
        fontSize: 15,
        Palette.Placeholder);

    public static TextStyle FieldError { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Error);

    public static TextStyle PrimaryButton { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.White);

    public static TextStyle SecondaryButton { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SmallButton { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 14, Palette.Body);

    public static TextStyle Picker { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Body);

    public static TextStyle Divider { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Muted);

    public static TextStyle Hint { get; } = new TextStyle(FontCatalog.SemiBold, fontSize: 13, Palette.Muted);

    public static TextStyle PasswordRuleMet { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Success);

    public static TextStyle NoticeTitle { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 14, Palette.Ink);

    public static TextStyle NoticeMessage { get; } = new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.Ink);

    public static TextStyle DialogTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 21, Palette.Ink);

    public static TextStyle DialogMessage { get; } = new TextStyle(FontCatalog.SemiBold, fontSize: 15, Palette.Body);

    public static TextStyle MenuTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 30, Palette.Ink);

    public static TextStyle MenuTagline { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Muted);

    public static TextStyle HeroTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 23, Palette.White);

    public static TextStyle HeroDetail { get; } = new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.HeroDetail);

    public static TextStyle IdentityName { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 17, Palette.Ink);

    public static TextStyle IdentityDetail { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle SectionLabel { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Muted);

    public static TextStyle ChatAuthor { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Ink);

    public static TextStyle ChatOwnAuthor { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Accent);

    public static TextStyle Version { get; } = new TextStyle(FontCatalog.Bold, fontSize: 12, Palette.Muted);

    public static TextStyle MatchEndKind { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 12, Palette.Accent);

    public static TextStyle MatchEndTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 40, Palette.Ink);

    public static TextStyle MatchEndReason { get; } = new TextStyle(FontCatalog.Bold, fontSize: 16, Palette.Body);

    public static TextStyle MatchEndElo { get; } = new TextStyle(FontCatalog.Display, fontSize: 28, Palette.Ink);

    public static TextStyle EloGain { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Success);

    public static TextStyle EloLoss { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Error);

    public static TextStyle MatchEndSummary { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle DangerButton { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Error);

    public static TextStyle RunningClock { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 17, Palette.Ink);

    public static TextStyle WaitingClock { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 17, Palette.Muted);

    public static TextStyle LowClock { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 17, Palette.Error);

    public static TextStyle BadgeTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 22, Palette.Ink);

    public static TextStyle BadgeDetail { get; } = new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.Body);

    public static TextStyle BadgeNote { get; } = new TextStyle(FontCatalog.SemiBold, fontSize: 13, Palette.Muted);

    public static TextStyle CountdownRunning { get; } =
        new TextStyle(FontCatalog.ExtraBold, fontSize: 24, Palette.Warning);

    public static TextStyle CountdownEnding { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 24, Palette.Accent);

    public static TextStyle RivalAwayTitle { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle RivalAwayDetail { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Body);

    public static TextStyle PlayerAway { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Warning);

    public static TextStyle PlayerDrawOffer { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 13, Palette.Info);

    public static TextStyle RoomTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 26, Palette.Ink);

    public static TextStyle RoomHostChip { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 12, Palette.Accent);

    public static TextStyle RoomReadyChip { get; } =
        new TextStyle(FontCatalog.ExtraBold, fontSize: 12, Palette.Success);

    public static TextStyle RoomWaitingChip { get; } =
        new TextStyle(FontCatalog.ExtraBold, fontSize: 12, Palette.Warning);

    public static TextStyle RoomFriendlyChip { get; } =
        new TextStyle(FontCatalog.ExtraBold, fontSize: 12, Palette.Info);

    public static TextStyle RoomValue { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomCodeLetter { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 22, Palette.Ink);

    public static TextStyle JoinCodeLetter { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 28, Palette.Ink);

    public static TextStyle RoomFooterPositive { get; } =
        new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.Success);

    public static TextStyle RoomFooterNeutral { get; } = new TextStyle(FontCatalog.Bold, fontSize: 14, Palette.Body);

    public static TextStyle RoomModeName { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomModeDetail { get; } = new TextStyle(FontCatalog.Bold, fontSize: 12, Palette.Body);

    public static TextStyle RoomModeCaption { get; } = new TextStyle(FontCatalog.Bold, fontSize: 12, Palette.Muted);

    public static TextStyle RoomStepperValue { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 20, Palette.Ink);

    public static TextStyle RoomClockSelected { get; } =
        new TextStyle(FontCatalog.ExtraBold, fontSize: 15, Palette.White);

    public static TextStyle RoomClockIdle { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 15, Palette.Ink);

    public static TextStyle RoomFriendly { get; } = new TextStyle(FontCatalog.Bold, fontSize: 13, Palette.Info);

    public static TextStyle RoomSeatName { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle RoomFreeSeat { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Body);

    public static TextStyle LeaderboardTitle { get; } = new TextStyle(FontCatalog.Display, fontSize: 21, Palette.Ink);

    public static TextStyle LeaderboardPosition { get; } = new TextStyle(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Muted);

    public static TextStyle LeaderboardTopPosition { get; } = new TextStyle(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Accent);

    public static TextStyle LeaderboardNickname { get; } = new TextStyle(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Ink);

    public static TextStyle LeaderboardElo { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SettingsRowTitle { get; } = new TextStyle(FontCatalog.ExtraBold, fontSize: 16, Palette.Ink);

    public static TextStyle SettingsRowDetail { get; } = new TextStyle(
        FontCatalog.SemiBold,
        fontSize: 13,
        Palette.Muted);

    public static TextStyle SettingsSectionItem { get; } = new TextStyle(
        FontCatalog.ExtraBold,
        fontSize: 15,
        Palette.Accent);
}
