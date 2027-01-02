using System;
using Bastion.Client.Localization;
using Gum.Mvvm;

namespace Bastion.Client.Screens.MainMenu.History;

public sealed class RivalOptionViewModel : ViewModel
{
    public RivalOptionViewModel()
    {
        Nickname = string.Empty;
        DisplayName = string.Empty;
    }

    public string Nickname
    {
        get => Get<string>();
        private set => Set(value);
    }

    public string DisplayName
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(Nickname))]
    public bool IsShown => Nickname.Length > 0;

    public void Show(string nickname)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        Nickname = nickname;
        DisplayName = PlayerNameText.Show(nickname);
    }
}
