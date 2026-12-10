using System;
using System.Collections.ObjectModel;
using System.Data.Common;
using Bastion.Server.Application.Matches;
using Bastion.Server.Application.Rooms;
using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Description;
using CoreWCF.Dispatcher;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace Bastion.Server.Host.Common;

public sealed class ServiceFailureHandler : IServiceBehavior, IErrorHandler
{
    public const string ServerFailureReason = "The server could not complete the request.";

    private const string IncidentIdFormat = "N";
    private const string UnknownAction = "unknown";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ServiceFailureHandler));

    public void Validate(ServiceDescription serviceDescription, ServiceHostBase serviceHostBase)
    {
    }

    public void AddBindingParameters(
        ServiceDescription serviceDescription,
        ServiceHostBase serviceHostBase,
        Collection<ServiceEndpoint> endpoints,
        BindingParameterCollection bindingParameters)
    {
    }

    public void ApplyDispatchBehavior(ServiceDescription serviceDescription, ServiceHostBase serviceHostBase)
    {
        ArgumentNullException.ThrowIfNull(serviceHostBase);

        foreach (ChannelDispatcherBase dispatcherBase in serviceHostBase.ChannelDispatchers)
        {
            if (dispatcherBase is ChannelDispatcher channelDispatcher)
            {
                channelDispatcher.ErrorHandlers.Add(this);
            }
        }
    }

    public void ProvideFault(Exception error, MessageVersion version, ref Message fault)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(version);

        if (error is FaultException)
        {
            return;
        }

        string incidentId = Guid.NewGuid().ToString(IncidentIdFormat);
        LogFailure(error, incidentId);
        var serverFailure = new FaultException($"{ServerFailureReason} IncidentId={incidentId}");
        MessageFault messageFault = serverFailure.CreateMessageFault();
        fault = Message.CreateMessage(version, messageFault, serverFailure.Action);
    }

    public bool HandleError(Exception error)
    {
        return false;
    }

    private static void LogFailure(Exception error, string incidentId)
    {
        string action = OperationContext.Current?.IncomingMessageHeaders?.Action ?? UnknownAction;
        string context = $"Action={action}; IpAddress={CallerAddress.GetCurrent()}; IncidentId={incidentId}";
        if (IsStorageFailure(error))
        {
            _logger.Error($"A service operation could not read or save its data. {context}", error);
            return;
        }

        _logger.Error($"A service operation failed unexpectedly. {context}", error);
    }

    private static bool IsStorageFailure(Exception error)
    {
        return error is DbException
            or DbUpdateException
            or MatchRepositoryException
            or RoomRepositoryException;
    }
}
