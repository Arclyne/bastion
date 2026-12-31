using System;
using System.Globalization;
using System.Threading.Tasks;
using Bastion.Client.Localization;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Settings;

public sealed class ProfilePhotoViewModel : ViewModel
{
    private const int NoPhotoBytes = 0;
    private const long BytesPerMegabyte = 1024 * 1024;

    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfilePhotoViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly IPhotoDropSource _photoDrops;
    private readonly IPhotoPreparer _photoPreparer;
    private byte[] _savedPhoto = [];
    private byte[] _pendingPhoto = [];
    private bool _isListening;
    private int _readNumber;

    public ProfilePhotoViewModel(
        LoggedInSession session,
        IProfileClient profiles,
        IPhotoDropSource photoDrops,
        IPhotoPreparer photoPreparer)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(photoDrops);
        ArgumentNullException.ThrowIfNull(photoPreparer);

        _session = session;
        _profiles = profiles;
        _photoDrops = photoDrops;
        _photoPreparer = photoPreparer;
        PhotoBytes = [];
        ErrorText = string.Empty;
    }

    public byte[] PhotoBytes
    {
        get => Get<byte[]>();
        private set => Set(value);
    }

    [DependsOn(nameof(PhotoBytes))]
    public bool HasPhoto => PhotoBytes.Length > NoPhotoBytes;

    public string ErrorText
    {
        get => Get<string>();
        private set => Set(value);
    }

    [DependsOn(nameof(ErrorText))]
    public bool HasError => ErrorText.Length > 0;

    private bool HasSavedPhoto
    {
        get => Get<bool>();
        set => Set(value);
    }

    [DependsOn(nameof(PhotoBytes))]
    [DependsOn(nameof(HasSavedPhoto))]
    [DependsOn(nameof(PendingChange))]
    public bool CanRemove => HasPhoto || (HasSavedPhoto && PendingChange != PhotoChange.Removal);

    public PhotoChange PendingChange
    {
        get => Get<PhotoChange>();
        private set => Set(value);
    }

    [DependsOn(nameof(PendingChange))]
    public bool HasChanges => PendingChange != PhotoChange.None;

    public async Task ShowSavedPhoto(string photoId)
    {
        ArgumentNullException.ThrowIfNull(photoId);

        _readNumber++;
        int readNumber = _readNumber;
        ForgetChanges();
        _savedPhoto = [];
        PhotoBytes = [];
        HasSavedPhoto = photoId.Length > 0;
        if (!HasSavedPhoto)
        {
            return;
        }

        try
        {
            string sessionToken = _session.Token;
            string nickname = _session.Nickname;
            byte[] savedPhoto = await Task.Run(() => _profiles.GetPhoto(sessionToken, nickname));
            ShowReadPhoto(savedPhoto, readNumber);
        }
        catch (ProfileRejectedException ex)
        {
            ReportUnreadablePhoto(ex, readNumber);
        }
        catch (ServerUnreachableException ex)
        {
            ReportUnreadablePhoto(ex, readNumber);
        }
        catch (ConnectionLostException ex)
        {
            ReportUnreadablePhoto(ex, readNumber);
        }
        catch (ServerErrorException ex)
        {
            ReportUnreadablePhoto(ex, readNumber);
        }
    }

    private void ShowReadPhoto(byte[] savedPhoto, int readNumber)
    {
        if (readNumber != _readNumber)
        {
            return;
        }

        _savedPhoto = savedPhoto;
        PhotoBytes = savedPhoto;
    }

    public void StartListening()
    {
        if (_isListening)
        {
            return;
        }

        _photoDrops.PhotoDropped += HandlePhotoDropped;
        _isListening = true;
    }

    public void StopListening()
    {
        _photoDrops.PhotoDropped -= HandlePhotoDropped;
        _isListening = false;
    }

    public void UsePhotoFile(string filePath)
    {
        ArgumentNullException.ThrowIfNull(filePath);

        PreparedPhoto preparedPhoto = _photoPreparer.Prepare(filePath);
        if (!preparedPhoto.IsReady)
        {
            ErrorText = DescribeDefect(preparedPhoto.Defect);
            return;
        }

        _pendingPhoto = preparedPhoto.Png;
        PendingChange = PhotoChange.NewPhoto;
        ErrorText = string.Empty;
        PhotoBytes = preparedPhoto.Png;
    }

    public void UseIcon()
    {
        _pendingPhoto = [];
        ErrorText = string.Empty;
        PendingChange = HasSavedPhoto ? PhotoChange.Removal : PhotoChange.None;
        PhotoBytes = [];
    }

    public async Task SaveChanges()
    {
        string sessionToken = _session.Token;
        switch (PendingChange)
        {
            case PhotoChange.None:
                return;
            case PhotoChange.NewPhoto:
                byte[] photo = _pendingPhoto;
                await SendPhoto(sessionToken, photo);
                _savedPhoto = photo;
                HasSavedPhoto = true;
                break;
            case PhotoChange.Removal:
                await Task.Run(() => _profiles.RemovePhoto(sessionToken));
                _savedPhoto = [];
                HasSavedPhoto = false;
                break;
            default:
                throw new InvalidOperationException($"Unsupported photo change. Change={PendingChange}");
        }

        ForgetChanges();
    }

    private async Task SendPhoto(string sessionToken, byte[] photo)
    {
        try
        {
            await Task.Run(() => _profiles.ChangePhoto(sessionToken, photo));
        }
        catch (ConnectionLostException)
        {
            HasSavedPhoto = true;
            throw;
        }
    }

    public void DiscardChanges()
    {
        ForgetChanges();
        PhotoBytes = _savedPhoto;
    }

    private static string DescribeDefect(PhotoDefect defect)
    {
        switch (defect)
        {
            case PhotoDefect.UnsupportedFile:
                return Strings.ProfileEditPhotoUnsupported;
            case PhotoDefect.TooLarge:
                const long MaximumMegabytes = PreparedPhoto.MaximumSourceByteCount / BytesPerMegabyte;
                return string.Format(
                    CultureInfo.CurrentCulture,
                    Strings.ProfileEditPhotoTooLargeFormat,
                    MaximumMegabytes);
            case PhotoDefect.Unreadable:
                return Strings.ProfileEditPhotoUnreadable;
            case PhotoDefect.None:
            default:
                throw new ArgumentOutOfRangeException(nameof(defect), defect, "Unsupported photo defect.");
        }
    }

    private void ReportUnreadablePhoto(Exception cause, int readNumber)
    {
        _logger.Warn("The saved photo could not be read; the icon is shown.", cause);
        if (readNumber == _readNumber)
        {
            ErrorText = Strings.ProfileEditPhotoNotShown;
        }
    }

    private void ForgetChanges()
    {
        _pendingPhoto = [];
        PendingChange = PhotoChange.None;
        ErrorText = string.Empty;
    }

    private void HandlePhotoDropped(object? sender, PhotoDroppedEventArgs e)
    {
        UsePhotoFile(e.FilePath);
    }
}
