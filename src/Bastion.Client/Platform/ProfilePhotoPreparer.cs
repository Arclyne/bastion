using System;
using System.Collections.Generic;
using System.IO;
using Bastion.Client.Screens;
using Bastion.Domain.Profiles;
using log4net;
using Microsoft.Xna.Framework.Graphics;

namespace Bastion.Client.Platform;

public sealed class ProfilePhotoPreparer : IPhotoPreparer
{
    private const string JpegExtension = ".jpg";
    private const string LongJpegExtension = ".jpeg";

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfilePhotoPreparer));

    private static readonly HashSet<string> _supportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ProfilePhotoPolicy.FileExtension,
        JpegExtension,
        LongJpegExtension,
    };

    private readonly GraphicsDevice _graphicsDevice;

    public ProfilePhotoPreparer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        _graphicsDevice = graphicsDevice;
    }

    public PreparedPhoto Prepare(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        string extension = Path.GetExtension(filePath);
        if (!_supportedExtensions.Contains(extension))
        {
            return PreparedPhoto.Rejected(PhotoDefect.UnsupportedFile);
        }

        try
        {
            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
            {
                return PreparedPhoto.Rejected(PhotoDefect.Unreadable);
            }

            if (fileInfo.Length > PreparedPhoto.MaximumSourceByteCount)
            {
                return PreparedPhoto.Rejected(PhotoDefect.TooLarge);
            }

            byte[] fileBytes = File.ReadAllBytes(filePath);
            return PrepareCheckedBytes(fileBytes);
        }
        catch (IOException ex)
        {
            return RejectUnreadable(ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            return RejectUnreadable(ex);
        }
        catch (InvalidOperationException ex)
        {
            return RejectUnreadable(ex);
        }
        catch (ArgumentException ex)
        {
            return RejectUnreadable(ex);
        }
        catch (NotSupportedException ex)
        {
            return RejectUnreadable(ex);
        }
        catch (OutOfMemoryException ex)
        {
            _logger.Warn("There was not enough memory to open the chosen photo.", ex);
            return PreparedPhoto.Rejected(PhotoDefect.TooManyPixels);
        }
    }

    private static PreparedPhoto RejectUnreadable(Exception cause)
    {
        _logger.Warn("The chosen photo could not be read.", cause);
        return PreparedPhoto.Rejected(PhotoDefect.Unreadable);
    }

    private PreparedPhoto PrepareCheckedBytes(byte[] fileBytes)
    {
        PhotoDefect defect = ImageFileCheck.FindDefect(fileBytes);
        if (defect != PhotoDefect.None)
        {
            _logger.Warn($"The chosen photo was not opened. Defect={defect}; ByteCount={fileBytes.Length}");
            return PreparedPhoto.Rejected(defect);
        }

        return PrepareBytes(fileBytes);
    }

    private PreparedPhoto PrepareBytes(byte[] fileBytes)
    {
        SourcePixels source = Decode(fileBytes);
        byte[] squareRgba = PhotoSquareSampler.SampleRoundSquare(source, ProfilePhotoPolicy.SidePixels);
        byte[] png = EncodePng(squareRgba);
        if (png.Length > ProfilePhotoPolicy.MaximumByteCount)
        {
            return PreparedPhoto.Rejected(PhotoDefect.TooLarge);
        }

        return PreparedPhoto.Ready(png);
    }

    private SourcePixels Decode(byte[] fileBytes)
    {
        using var fileStream = new MemoryStream(fileBytes);
        using var texture = Texture2D.FromStream(_graphicsDevice, fileStream);
        byte[] rgba = new byte[texture.Width * texture.Height * PhotoSquareSampler.ChannelCount];
        texture.GetData(rgba);
        int orientation = JpegOrientationReader.ReadOrientation(fileBytes);
        return new SourcePixels
        {
            Rgba = rgba,
            Width = texture.Width,
            Height = texture.Height,
            Orientation = orientation,
        };
    }

    private byte[] EncodePng(byte[] squareRgba)
    {
        const int Side = ProfilePhotoPolicy.SidePixels;
        using var square = new Texture2D(_graphicsDevice, Side, Side);
        square.SetData(squareRgba);
        using var pngStream = new MemoryStream();
        square.SaveAsPng(pngStream, Side, Side);
        return pngStream.ToArray();
    }
}
