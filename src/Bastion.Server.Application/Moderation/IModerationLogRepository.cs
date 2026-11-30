using Bastion.Domain.Moderation;

namespace Bastion.Server.Application.Moderation;

public interface IModerationLogRepository
{
    void Add(ModerationLogEntry entry);
}
