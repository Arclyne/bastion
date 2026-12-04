using System;
using System.ServiceModel;
using Bastion.Client.Networking.Sessions;
using Bastion.Contracts.Sessions;

namespace Bastion.Client.Networking.Channels;

public static class ServiceFailureTranslator
{
    public static Exception ToServiceCallException(Exception cause)
    {
        ArgumentNullException.ThrowIfNull(cause);

        return cause switch
        {
            EndpointNotFoundException => new ServerUnreachableException(cause),
            FaultException<InvalidSessionFault> => new InvalidSessionException(cause),
            FaultException => new ServerErrorException(cause),
            CommunicationException or TimeoutException => new ConnectionLostException(cause),
            _ => throw new ArgumentException($"Unsupported exception type. Type={cause.GetType().Name}", nameof(cause)),
        };
    }
}
