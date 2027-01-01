using System.Threading.Tasks;

namespace Bastion.Client.Screens;

public interface IAcceptingScreen
{
    Task AcceptTopmost();
}
