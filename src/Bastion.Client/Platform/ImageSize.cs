namespace Bastion.Client.Platform;

public readonly record struct ImageSize(long Width, long Height)
{
    public const long MaximumSide = 16_384;
    public const long MaximumPixelCount = 52_000_000;

    public bool IsTooLarge
    {
        get
        {
            bool isTooLong = Width > MaximumSide || Height > MaximumSide;
            return isTooLong || Width * Height > MaximumPixelCount;
        }
    }
}
