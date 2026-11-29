using System;
using Bastion.Client.Networking.Channels;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeServiceChannel<TContract> : IServiceChannel<TContract>
    where TContract : class
{
    private readonly TContract _service;

    public FakeServiceChannel(TContract service)
    {
        _service = service;
    }

    public void Call(Action<TContract> operation)
    {
        operation(_service);
    }

    public TResult Call<TResult>(Func<TContract, TResult> operation)
    {
        return operation(_service);
    }
}
