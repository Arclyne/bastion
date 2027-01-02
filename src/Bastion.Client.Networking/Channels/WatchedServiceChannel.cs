using System;
using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Client.Networking.Channels;

public sealed class WatchedServiceChannel<TContract> : IServiceChannel<TContract>
    where TContract : class
{
    private readonly IServiceChannel<TContract> _serviceChannel;
    private readonly IReconnectionRequester _reconnectionRequester;

    public WatchedServiceChannel(IServiceChannel<TContract> serviceChannel, IReconnectionRequester reconnectionRequester)
    {
        ArgumentNullException.ThrowIfNull(serviceChannel);
        ArgumentNullException.ThrowIfNull(reconnectionRequester);

        _serviceChannel = serviceChannel;
        _reconnectionRequester = reconnectionRequester;
    }

    public void Call(Action<TContract> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        Func<TContract, bool> completeOperation = service => CompleteOperation(operation, service);
        Call(completeOperation);
    }

    public TResult Call<TResult>(Func<TContract, TResult> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        int connectionNumber = _reconnectionRequester.ConnectionNumber;
        try
        {
            return _serviceChannel.Call(operation);
        }
        catch (EndpointNotFoundException)
        {
            _reconnectionRequester.RequestReconnection(connectionNumber);
            throw;
        }
        catch (FaultException<InvalidSessionFault>)
        {
            _reconnectionRequester.RequestReconnection(connectionNumber);
            throw;
        }
    }

    private static bool CompleteOperation(Action<TContract> operation, TContract service)
    {
        operation(service);
        return true;
    }
}
