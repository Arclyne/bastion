using System;

namespace Bastion.Server.Application.Profiles;

public sealed class ProfilePhotoFolderException : Exception
{
    private const string DefaultMessage = "The profile photo folder could not be used.";

    public ProfilePhotoFolderException()
        : base(DefaultMessage)
    {
    }

    public ProfilePhotoFolderException(string? message)
        : base(message)
    {
    }

    public ProfilePhotoFolderException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
