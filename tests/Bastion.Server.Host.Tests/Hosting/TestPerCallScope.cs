using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.ServiceModel;
using System.Threading.Tasks;
using Bastion.Contracts.MatchHistory;
using Bastion.Server.Host.MatchHistory;
using Bastion.Server.Host.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using ServerBehavior = CoreWCF.ServiceBehaviorAttribute;
using ServerInstanceMode = CoreWCF.InstanceContextMode;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class TestPerCallScope
{
    private const int FirstCallIndex = 0;
    private const int CallCount = 6;
    private const int FirstPageIndex = 0;
    private const string SessionToken = "open-session-token";

    private static readonly Type[] _serviceLocatorTypes = [typeof(IServiceScopeFactory), typeof(IServiceProvider)];

    private readonly PortInstanceLog _log = new();

    [Fact]
    public async Task ListMatchHistory_ParallelCalls_CreatesOnePortPerCall()
    {
        await CallInParallelAsync();

        Assert.Equal(CallCount, _log.CountCreated());
    }

    [Fact]
    public async Task ListMatchHistory_ParallelCalls_DisposesEachPortAfterItsCall()
    {
        await CallInParallelAsync();

        Assert.Equal(CallCount, _log.CountDisposed());
    }

    [Fact]
    public void HostAssembly_PerCallServices_AreFound()
    {
        IEnumerable<Type> perCallServices = ListPerCallServices();

        Assert.NotEmpty(perCallServices);
    }

    [Fact]
    public void PerCallServices_Constructors_TakeNoServiceLocator()
    {
        IEnumerable<string> offenders = ListPerCallServices()
            .Where(TakesServiceLocator)
            .Select(service => service.Name);

        Assert.Empty(offenders);
    }

    private async Task CallInParallelAsync()
    {
        await using MatchHistoryTestHost host = await MatchHistoryTestHost.StartAsync(_log);
        var binding = new NetTcpBinding(SecurityMode.None);
        var address = new EndpointAddress(host.EndpointAddress);
        using var factory = new ChannelFactory<IMatchHistoryService>(binding, address);
        IMatchHistoryService sharedChannel = factory.CreateChannel();
        Action callOnce = () => CallOnce(sharedChannel);
        IEnumerable<Task> calls = Enumerable.Range(FirstCallIndex, CallCount)
            .Select(_ => Task.Run(callOnce));
        await Task.WhenAll(calls);
        ((ICommunicationObject)sharedChannel).Close();
    }

    private static void CallOnce(IMatchHistoryService channel)
    {
        var selection = new MatchHistorySelection
        {
            GameMode = MatchHistoryModeFilter.Any,
            EndReason = MatchHistoryEndFilter.Any,
            PageIndex = FirstPageIndex,
        };
        channel.ListMatchHistory(SessionToken, selection);
    }

    private static IEnumerable<Type> ListPerCallServices()
    {
        Assembly hostAssembly = typeof(MatchHistoryService).Assembly;
        return hostAssembly.GetTypes()
            .Where(IsPerCallService);
    }

    private static bool IsPerCallService(Type type)
    {
        ServerBehavior? behavior = type.GetCustomAttribute<ServerBehavior>();
        return behavior is { InstanceContextMode: ServerInstanceMode.PerCall };
    }

    private static bool TakesServiceLocator(Type service)
    {
        return service.GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Any(parameter => _serviceLocatorTypes.Contains(parameter.ParameterType));
    }
}
