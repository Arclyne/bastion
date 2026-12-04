using Bastion.Domain.Profiles;

namespace Bastion.Client.Screens;

public interface IWebBrowser
{
    void Open(SocialProfileLink profileLink);
}
