using System;
using Bastion.Contracts;
using CoreWCF;

namespace Bastion.Server.Host;

public static class ServiceBindings
{
    private const int ReceiveTimeoutMinutes = 30;
    private const int SendTimeoutMinutes = 1;
    private const int NotificationReceiveTimeoutMinutes = 3;
    private const int NotificationSendTimeoutSeconds = 10;

    private static readonly TimeSpan _receiveTimeout = TimeSpan.FromMinutes(ReceiveTimeoutMinutes);
    private static readonly TimeSpan _sendTimeout = TimeSpan.FromMinutes(SendTimeoutMinutes);
    private static readonly TimeSpan _notificationReceiveTimeout = TimeSpan.FromMinutes(NotificationReceiveTimeoutMinutes);
    private static readonly TimeSpan _notificationSendTimeout = TimeSpan.FromSeconds(NotificationSendTimeoutSeconds);

    public static NetTcpBinding CreateStandardBinding()
    {
        return CreateSecureBinding(_receiveTimeout, _sendTimeout);
    }

    public static NetTcpBinding CreateLargeMessageBinding()
    {
        NetTcpBinding binding = CreateStandardBinding();
        binding.MaxReceivedMessageSize = EndpointCatalog.LargeMessageByteCount;
        binding.MaxBufferSize = EndpointCatalog.LargeMessageByteCount;
        binding.ReaderQuotas.MaxArrayLength = EndpointCatalog.LargeMessageByteCount;
        return binding;
    }

    public static NetTcpBinding CreateNotificationBinding()
    {
        return CreateSecureBinding(_notificationReceiveTimeout, _notificationSendTimeout);
    }

    private static NetTcpBinding CreateSecureBinding(TimeSpan receiveTimeout, TimeSpan sendTimeout)
    {
        var binding = new NetTcpBinding(SecurityMode.Transport)
        {
            ReceiveTimeout = receiveTimeout,
            SendTimeout = sendTimeout,
        };
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        return binding;
    }
}
