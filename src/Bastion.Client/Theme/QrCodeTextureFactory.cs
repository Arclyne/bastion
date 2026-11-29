using System;
using System.Collections;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using QRCoder;

namespace Bastion.Client.Theme;

public static class QrCodeTextureFactory
{
    private const int PixelsPerModule = 6;

    private static GraphicsDevice? _graphicsDevice;

    public static void Initialize(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        _graphicsDevice = graphicsDevice;
    }

    public static Texture2D Create(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_graphicsDevice is null)
        {
            throw new InvalidOperationException("The QR code factory was not initialized.");
        }

        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        List<BitArray> moduleRows = data.ModuleMatrix;
        int side = moduleRows.Count * PixelsPerModule;
        Color[] pixels = ToPixels(moduleRows, side);
        var texture = new Texture2D(_graphicsDevice, side, side);
        texture.SetData(pixels);
        return texture;
    }

    private static Color[] ToPixels(List<BitArray> moduleRows, int side)
    {
        var pixels = new Color[side * side];
        for (int y = 0; y < side; y++)
        {
            BitArray moduleRow = moduleRows[y / PixelsPerModule];
            for (int x = 0; x < side; x++)
            {
                bool isDarkModule = moduleRow[x / PixelsPerModule];
                pixels[(y * side) + x] = isDarkModule ? Color.Black : Color.White;
            }
        }

        return pixels;
    }
}
