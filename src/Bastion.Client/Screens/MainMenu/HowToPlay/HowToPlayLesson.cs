using System.Collections.Generic;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public sealed record HowToPlayLesson(string TitleKey, string SummaryKey, IReadOnlyList<HowToPlayPage> Pages);
