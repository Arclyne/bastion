using Bastion.Client.Networking.Channels;
using Bastion.Contracts.Sessions;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeSessionChannelFactory : ISessionChannelFactory
{
    public FakeSessionChannel Channel { get; set; } = new();

    public ISessionService CreateChannel()
    {
        return Channel;
    }
}
