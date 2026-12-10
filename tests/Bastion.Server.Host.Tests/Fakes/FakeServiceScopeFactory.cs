using System;
using Microsoft.Extensions.DependencyInjection;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeServiceScopeFactory : IServiceScopeFactory
{
    private const string ServiceNotSupported = "The scope only provides the port the Host service asks for.";

    private readonly Type _serviceType;
    private readonly object _service;

    private FakeServiceScopeFactory(Type serviceType, object service)
    {
        _serviceType = serviceType;
        _service = service;
    }

    public int DisposedScopeCount { get; private set; }

    public static FakeServiceScopeFactory Providing<TService>(TService service)
        where TService : notnull
    {
        return new FakeServiceScopeFactory(typeof(TService), service);
    }

    public IServiceScope CreateScope()
    {
        return new FakeServiceScope(this);
    }

    public object ProvideService(Type serviceType)
    {
        if (serviceType != _serviceType)
        {
            throw new NotSupportedException(ServiceNotSupported);
        }

        return _service;
    }

    public void RecordDisposedScope()
    {
        DisposedScopeCount++;
    }
}
