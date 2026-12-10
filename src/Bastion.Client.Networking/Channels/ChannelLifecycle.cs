using System;
using System.ServiceModel;
using System.ServiceModel.Security;
using Bastion.Contracts;
using log4net;

namespace Bastion.Client.Networking.Channels;

public static class ChannelLifecycle
{
    private const string ServerCertificateName = "bastion-server";
    private const int OpenTimeoutSeconds = 10;
    private const int CloseTimeoutSeconds = 5;
    private const int SendTimeoutSeconds = 20;
    private const int ReceiveTimeoutMinutes = 30;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ChannelLifecycle));
    private static readonly TimeSpan _openTimeout = TimeSpan.FromSeconds(OpenTimeoutSeconds);
    private static readonly TimeSpan _closeTimeout = TimeSpan.FromSeconds(CloseTimeoutSeconds);
    private static readonly TimeSpan _sendTimeout = TimeSpan.FromSeconds(SendTimeoutSeconds);
    private static readonly TimeSpan _receiveTimeout = TimeSpan.FromMinutes(ReceiveTimeoutMinutes);

    public static NetTcpBinding CreateBinding()
    {
        var binding = new NetTcpBinding(SecurityMode.Transport)
        {
            OpenTimeout = _openTimeout,
            CloseTimeout = _closeTimeout,
            SendTimeout = _sendTimeout,
            ReceiveTimeout = _receiveTimeout,
        };
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        return binding;
    }

    public static NetTcpBinding CreateLargeMessageBinding()
    {
        NetTcpBinding binding = CreateBinding();
        binding.MaxReceivedMessageSize = EndpointCatalog.LargeMessageByteCount;
        binding.MaxBufferSize = EndpointCatalog.LargeMessageByteCount;
        binding.ReaderQuotas.MaxArrayLength = EndpointCatalog.LargeMessageByteCount;
        return binding;
    }

    public static EndpointAddress CreateAddress(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        Uri address = ServerAddress.Create(path);
        var identity = new DnsEndpointIdentity(ServerCertificateName);
        return new EndpointAddress(address, identity);
    }

    public static void ApplyCertificateValidation(ChannelFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var certificateValidator = new ThumbprintX509CertificateValidator(ServerAddress.GetCertificateThumbprint());
        var certificateAuthentication = new X509ServiceCertificateAuthentication
        {
            CertificateValidationMode = X509CertificateValidationMode.Custom,
            CustomCertificateValidator = certificateValidator,
        };
        factory.Credentials.ServiceCertificate.SslCertificateAuthentication = certificateAuthentication;
    }

    public static TResult CallAndClose<TContract, TResult>(TContract channel, Func<TContract, TResult> operation)
        where TContract : class
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(operation);

        var communicationObject = (ICommunicationObject)channel;
        TResult result;
        bool isAnswered = false;
        try
        {
            result = operation(channel);
            isAnswered = true;
        }
        finally
        {
            if (!isAnswered)
            {
                communicationObject.Abort();
            }
        }

        CloseOrAbort(communicationObject);
        return result;
    }

    public static void CloseOrAbort(ICommunicationObject channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        if (channel.State != CommunicationState.Opened)
        {
            channel.Abort();
            return;
        }

        try
        {
            channel.Close();
        }
        catch (CommunicationException ex)
        {
            LogAndAbort(channel, ex);
        }
        catch (TimeoutException ex)
        {
            LogAndAbort(channel, ex);
        }
    }

    private static void LogAndAbort(ICommunicationObject channel, Exception cause)
    {
        _logger.Warn("The channel could not be closed and was aborted.", cause);
        channel.Abort();
    }
}
