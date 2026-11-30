using Bastion.Domain.Moderation;

namespace Bastion.Server.Application.Moderation;

public interface ISanctionNotifier
{
    void NotifySanctionApplied(Sanction sanction);
}
