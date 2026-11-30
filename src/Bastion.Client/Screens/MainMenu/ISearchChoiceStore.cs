using Bastion.Client.Networking.Matchmaking;

namespace Bastion.Client.Screens.MainMenu;

public interface ISearchChoiceStore
{
    RankedSearchChoice LoadChoice(string nickname);

    void SaveChoice(string nickname, RankedSearchChoice choice);
}
