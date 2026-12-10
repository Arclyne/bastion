using System.Collections.Generic;
using Bastion.Client.Localization;
using Bastion.Client.Theme;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public static class HowToPlayLessons
{
    private const bool WithWallKeys = true;
    private const bool WithoutWallKeys = false;

    public static IReadOnlyList<HowToPlayLesson> All { get; } =
    [
        new HowToPlayLesson(
            nameof(Strings.HowToPlayMoveTitle),
            nameof(Strings.HowToPlayMoveSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.GoalRow,
                    nameof(Strings.HowToPlayGoalTitle),
                    nameof(Strings.HowToPlayGoalText),
                    WithoutWallKeys),
                new HowToPlayPage(
                    HowToPlayPicture.OneStep,
                    nameof(Strings.HowToPlayStepTitle),
                    nameof(Strings.HowToPlayStepText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlayWallTitle),
            nameof(Strings.HowToPlayWallSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.WallGroove,
                    nameof(Strings.HowToPlayGrooveTitle),
                    nameof(Strings.HowToPlayGrooveText),
                    WithoutWallKeys),
                new HowToPlayPage(
                    HowToPlayPicture.StandingWall,
                    nameof(Strings.HowToPlayRotationTitle),
                    nameof(Strings.HowToPlayRotationText),
                    WithWallKeys),
                new HowToPlayPage(
                    HowToPlayPicture.CrossedWalls,
                    nameof(Strings.HowToPlayCrossingTitle),
                    nameof(Strings.HowToPlayCrossingText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlayJumpLessonTitle),
            nameof(Strings.HowToPlayJumpLessonSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.Jump,
                    nameof(Strings.HowToPlayJumpTitle),
                    nameof(Strings.HowToPlayJumpText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlayBlockLessonTitle),
            nameof(Strings.HowToPlayBlockLessonSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.TrappedPawn,
                    nameof(Strings.HowToPlayTrapTitle),
                    nameof(Strings.HowToPlayTrapText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlayPathLessonTitle),
            nameof(Strings.HowToPlayPathLessonSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.StepCount,
                    nameof(Strings.HowToPlayCountTitle),
                    nameof(Strings.HowToPlayCountText),
                    WithoutWallKeys),
                new HowToPlayPage(
                    HowToPlayPicture.Detour,
                    nameof(Strings.HowToPlayDetourTitle),
                    nameof(Strings.HowToPlayDetourText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlaySupplyLessonTitle),
            nameof(Strings.HowToPlaySupplyLessonSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.WallSupply,
                    nameof(Strings.HowToPlaySupplyTitle),
                    nameof(Strings.HowToPlaySupplyText),
                    WithoutWallKeys),
            ]),
        new HowToPlayLesson(
            nameof(Strings.HowToPlayFourLessonTitle),
            nameof(Strings.HowToPlayFourLessonSummary),
            [
                new HowToPlayPage(
                    HowToPlayPicture.FourPlayers,
                    nameof(Strings.HowToPlayFourTitle),
                    nameof(Strings.HowToPlayFourText),
                    WithoutWallKeys),
            ]),
    ];
}
