namespace Bastion.Client.Platform;

public sealed record SourcePixels
{
    public required byte[] Rgba { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    public required int Orientation { get; init; }
}
