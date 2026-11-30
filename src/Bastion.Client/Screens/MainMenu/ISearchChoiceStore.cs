using Bastion.Client.Networking.Matchmaking;

namespace Bastion.Client.Screens.MainMenu;

public interface ISearchChoiceStore
{
    RankedSearchChoice LoadChoice();

    void SaveChoice(RankedSearchChoice choice);
}
