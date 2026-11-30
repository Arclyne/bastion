using System;

namespace Bastion.Client.Screens;

public sealed record PreparedPhoto
{
    public const long MaximumSourceByteCount = 20 * 1024 * 1024;

    private PreparedPhoto(byte[] png, PhotoDefect defect)
    {
        Png = png;
        Defect = defect;
    }

    public byte[] Png { get; }

    public PhotoDefect Defect { get; }

    public bool IsReady => Defect == PhotoDefect.None;

    public static PreparedPhoto Ready(byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);

        return new PreparedPhoto(png, PhotoDefect.None);
    }

    public static PreparedPhoto Rejected(PhotoDefect defect)
    {
        if (defect == PhotoDefect.None)
        {
            throw new ArgumentOutOfRangeException(nameof(defect), defect, "A rejected photo needs a defect.");
        }

        return new PreparedPhoto([], defect);
    }
}
