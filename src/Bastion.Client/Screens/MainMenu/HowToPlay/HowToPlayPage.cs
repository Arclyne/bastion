using Bastion.Client.Theme;

namespace Bastion.Client.Screens.MainMenu.HowToPlay;

public sealed record HowToPlayPage(HowToPlayPicture Picture, string TitleKey, string TextKey, bool ShowsWallKeys);
