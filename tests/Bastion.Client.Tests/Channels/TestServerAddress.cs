using System;
using System.Globalization;
using Bastion.Client.Networking.Channels;
using Bastion.Contracts;
using Xunit;

namespace Bastion.Client.Tests.Channels;

[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class TestServerAddress : IDisposable
{
    private const string PortVariable = "BASTION_SERVER_PORT";
    private const string NotNumberPort = "eight thousand";

    private readonly string? _originalPort = Environment.GetEnvironmentVariable(PortVariable);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(PortVariable, _originalPort);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_PortNotSet_UsesDefaultPort(string? portText)
    {
        Environment.SetEnvironmentVariable(PortVariable, portText);

        Uri address = ServerAddress.Create(EndpointCatalog.AccountsPath);

        Assert.Equal(EndpointCatalog.DefaultPort, address.Port);
    }

    [Theory]
    [InlineData(EndpointCatalog.FirstRegisteredPort)]
    [InlineData(EndpointCatalog.LastRegisteredPort)]
    public void Create_PortAtRegisteredBoundary_UsesThatPort(int port)
    {
        Environment.SetEnvironmentVariable(PortVariable, port.ToString(CultureInfo.InvariantCulture));

        Uri address = ServerAddress.Create(EndpointCatalog.AccountsPath);

        Assert.Equal(port, address.Port);
    }

    [Theory]
    [InlineData(NotNumberPort)]
    [InlineData("1023")]
    [InlineData("49152")]
    public void Create_PortNotRegistered_ThrowsNamingVariable(string portText)
    {
        Environment.SetEnvironmentVariable(PortVariable, portText);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => ServerAddress.Create(EndpointCatalog.AccountsPath));

        Assert.Contains($"Variable={PortVariable}", failure.Message, StringComparison.Ordinal);
    }
}
