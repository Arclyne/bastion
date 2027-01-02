using System;
using Bastion.Client.Screens;
using Bastion.Domain.Common;

namespace Bastion.Client.Platform;

public static class ImageFileCheck
{
    private const byte ProgressiveFrameMarker = 0xC2;
    private const int MaximumScanCount = 4;
    private const int MaximumProgressiveScanCount = 20;

    public static PhotoDefect FindDefect(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);

        Lookup<ImageSize> foundSize = ImageSizeReader.ReadSize(image);
        if (!foundSize.IsFound)
        {
            return PhotoDefect.Unreadable;
        }

        ImageSize size = foundSize.GetValue();
        if (size.IsTooLarge)
        {
            return PhotoDefect.TooManyPixels;
        }

        if (!IsSafeToOpen(image, size))
        {
            return PhotoDefect.Unreadable;
        }

        return PhotoDefect.None;
    }

    private static bool IsSafeToOpen(byte[] image, ImageSize size)
    {
        if (!JpegSegments.IsJpeg(image))
        {
            return PngPixelData.IsWithinSize(image, size);
        }

        ReadOnlySpan<byte> progressiveFrame = JpegSegments.FindFirst(image, IsProgressiveFrame);
        int maximumScanCount = progressiveFrame.IsEmpty ? MaximumScanCount : MaximumProgressiveScanCount;
        return JpegScanCounter.CountScans(image) <= maximumScanCount;
    }

    private static bool IsProgressiveFrame(byte marker)
    {
        return marker == ProgressiveFrameMarker;
    }
}
