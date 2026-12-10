using System;
using System.ServiceModel;
using System.ServiceModel.Security;
using System.Threading.Tasks;
using Bastion.Contracts;
using Bastion.Contracts.Accounts.Login;
using Xunit;

namespace Bastion.Server.Host.Tests.Hosting;

public sealed class TestServiceEndpoints
{
    private const string UnknownPath = "unknown";

    public static TheoryData<string> EndpointPaths =>
    [
        EndpointCatalog.AccountsPath,
        EndpointCatalog.TwoFactorPath,
        EndpointCatalog.AccountSettingsPath,
        EndpointCatalog.ProfilesPath,
        EndpointCatalog.MatchHistoryPath,
        EndpointCatalog.ReportsPath,
        EndpointCatalog.RoomInvitationsPath,
        EndpointCatalog.SessionsPath,
        EndpointCatalog.ChatPath,
        EndpointCatalog.MatchmakingPath,
        EndpointCatalog.MatchesPath,
        EndpointCatalog.FriendsPath,
        EndpointCatalog.ConversationsPath,
        EndpointCatalog.RoomsPath,
        EndpointCatalog.LeaderboardPath,
        EndpointCatalog.RegistrationsPath,
    ];

    [Theory]
    [MemberData(nameof(EndpointPaths))]
    public async Task AddBastionServices_CatalogPath_AcceptsSecureChannel(string path)
    {
        await using BastionEndpointsTestHost host = await BastionEndpointsTestHost.StartAsync();

        CommunicationState state = OpenChannel(host.Port, path);

        Assert.Equal(CommunicationState.Opened, state);
    }

    [Fact]
    public async Task AddBastionServices_PathOutsideCatalog_RejectsChannel()
    {
        await using BastionEndpointsTestHost host = await BastionEndpointsTestHost.StartAsync();

        Action openUnknown = () => OpenChannel(host.Port, UnknownPath);

        Assert.Throws<EndpointNotFoundException>(openUnknown);
    }

    private static CommunicationState OpenChannel(int port, string path)
    {
        var binding = new NetTcpBinding(SecurityMode.Transport);
        binding.Security.Transport.ClientCredentialType = TcpClientCredentialType.None;
        Uri uri = EndpointCatalog.CreateAddress(EndpointCatalog.DefaultHost, port, path);
        var identity = new DnsEndpointIdentity(BastionEndpointsTestHost.CertificateName);
        var address = new EndpointAddress(uri, identity);
        using var factory = new ChannelFactory<IAccountService>(binding, address);
        factory.Credentials.ServiceCertificate.SslCertificateAuthentication = new X509ServiceCertificateAuthentication
        {
            CertificateValidationMode = X509CertificateValidationMode.None,
        };
        try
        {
            var channel = (ICommunicationObject)factory.CreateChannel();
            channel.Open();
            CommunicationState state = channel.State;
            channel.Abort();
            return state;
        }
        finally
        {
            factory.Abort();
        }
    }
}
