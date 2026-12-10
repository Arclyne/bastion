using System;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeServiceScope : IServiceScope, IServiceProvider
{
    private readonly FakeServiceScopeFactory _scopeFactory;

    public FakeServiceScope(FakeServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public IServiceProvider ServiceProvider
    {
        get
        {
            return this;
        }
    }

    public object GetService(Type serviceType)
    {
        return _scopeFactory.ProvideService(serviceType);
    }

    public void Dispose()
    {
        _scopeFactory.RecordDisposedScope();
    }
}
