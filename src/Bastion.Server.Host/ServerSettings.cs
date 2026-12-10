using System.ComponentModel.DataAnnotations;
using Bastion.Contracts;

namespace Bastion.Server.Host;

public sealed class ServerSettings
{
    public const string SectionName = "Server";

    [Range(EndpointCatalog.FirstRegisteredPort, EndpointCatalog.LastRegisteredPort)]
    public int NetTcpPort { get; init; }
}
