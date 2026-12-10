using System.ComponentModel.DataAnnotations;

namespace Bastion.Server.Adapters.Profiles;

public sealed class ProfilePhotoSettings
{
    public const string SectionName = "ProfilePhotos";

    private const string DefaultFolderPath = "ProfilePhotos";

    public ProfilePhotoSettings()
    {
        FolderPath = DefaultFolderPath;
    }

    [Required]
    public string FolderPath { get; init; }
}
