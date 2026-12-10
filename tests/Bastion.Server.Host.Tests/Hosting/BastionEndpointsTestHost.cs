using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using CoreWCF;
using CoreWCF.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class BastionEndpointsTestHost : IAsyncDisposable
{
    public const string CertificateName = "localhost";

    private const int AnyFreePort = 0;
    private const int CertificateValidDays = 1;

    private readonly WebApplication _application;
    private readonly X509Certificate2 _certificate;

    private BastionEndpointsTestHost(WebApplication application, X509Certificate2 certificate, int port)
    {
        _application = application;
        _certificate = certificate;
        Port = port;
    }

    public int Port { get; }

    public static async Task<BastionEndpointsTestHost> StartAsync()
    {
        int port = FindFreePort();
        X509Certificate2 certificate = CreateCertificate();
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseNetTcp(port);
        builder.Services.AddServiceModelServices();
        WebApplication application = builder.Build();
        Action<ServiceHostBase> applyCertificate = host => host.Credentials.ServiceCertificate.Certificate = certificate;
        application.UseServiceModel(serviceBuilder => serviceBuilder
            .AddBastionServices()
            .ConfigureAllServiceHostBase(applyCertificate));
        await application.StartAsync();
        return new BastionEndpointsTestHost(application, certificate, port);
    }

    public async ValueTask DisposeAsync()
    {
        await _application.StopAsync();
        await _application.DisposeAsync();
        _certificate.Dispose();
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create();
        var request = new CertificateRequest($"CN={CertificateName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        DateTimeOffset notBefore = now.AddDays(-CertificateValidDays);
        DateTimeOffset notAfter = now.AddDays(CertificateValidDays);
        using X509Certificate2 certificate = request.CreateSelfSigned(notBefore, notAfter);
        byte[] exportedCertificate = certificate.Export(X509ContentType.Pfx);
        return X509CertificateLoader.LoadPkcs12(exportedCertificate, password: null);
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, AnyFreePort);
        listener.Start();
        var endpoint = (IPEndPoint)listener.LocalEndpoint;
        int port = endpoint.Port;
        listener.Stop();
        return port;
    }
}
