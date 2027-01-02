using System.Collections.Generic;

namespace Bastion.Server.Application.Sessions;

public interface ISessionChannelCloser
{
    void CloseSessionChannels(IReadOnlyCollection<int> sessionIds);

    void CloseAccountChannels(int accountId);
}
