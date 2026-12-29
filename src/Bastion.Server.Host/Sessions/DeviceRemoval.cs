namespace Bastion.Server.Host.Sessions;

public sealed record DeviceRemoval
{
    public static DeviceRemoval NotFound { get; } = new();

    public bool IsRemoved { get; init; }

    public bool HasPlayingDevice { get; init; }

    public bool HasOtherDevices { get; init; }
}
