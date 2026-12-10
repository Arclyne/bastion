using System;
using Bastion.Client.Networking.Profiles;
using Bastion.Domain.Matches;
using Gum.Mvvm;

namespace Bastion.Client.Screens.Matches.Versus;

public sealed class VersusPlayer : ViewModel
{
    public VersusPlayer(string nickname, string eloText, PawnSymbol pawnSymbol, PlayerAvatar avatar)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(eloText);
        ArgumentNullException.ThrowIfNull(avatar);

        Nickname = nickname;
        EloText = eloText;
        PawnSymbol = pawnSymbol;
        Avatar = avatar;
        PhotoBytes = [];
    }

    public string Nickname { get; }

    public string EloText { get; }

    public PawnSymbol PawnSymbol { get; }

    public PlayerAvatar Avatar { get; }

    public byte IconId => Avatar.IconId;

    public byte[] PhotoBytes
    {
        get => Get<byte[]>();
        private set => Set(value);
    }

    public void ShowPhoto(byte[] photo)
    {
        ArgumentNullException.ThrowIfNull(photo);

        PhotoBytes = photo;
    }
}
