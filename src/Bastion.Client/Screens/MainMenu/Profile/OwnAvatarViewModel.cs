using System;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using Bastion.Client.Screens.MainMenu.Settings;
using Bastion.Domain.Profiles;
using Gum.Mvvm;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class OwnAvatarViewModel : ViewModel
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(OwnAvatarViewModel));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly ProfilePhotoCache _photos;

    public OwnAvatarViewModel(
        LoggedInSession session,
        IProfileClient profiles,
        ProfilePhotoCache photos,
        ProfileEditViewModel profileEdit)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(photos);
        ArgumentNullException.ThrowIfNull(profileEdit);

        _session = session;
        _profiles = profiles;
        _photos = photos;
        profileEdit.ProfileChanged += HandleProfileChanged;
        IconId = ProfilePolicy.FirstIconId;
        PhotoBytes = [];
    }

    public byte IconId
    {
        get => Get<byte>();
        private set => Set(value);
    }

    public byte[] PhotoBytes
    {
        get => Get<byte[]>();
        private set => Set(value);
    }

    public async Task Load()
    {
        if (_session.IsGuest)
        {
            return;
        }

        try
        {
            string sessionToken = _session.Token;
            EditableProfile profile = await Task.Run(() => _profiles.GetEditableProfile(sessionToken));
            var avatar = new PlayerAvatar(profile.IconId, profile.PhotoId);
            IconId = avatar.IconId;
            PhotoBytes = await _photos.ReadPhoto(_session.Nickname, avatar);
        }
        catch (ProfileRejectedException ex)
        {
            ReportUnreadableAvatar(ex);
        }
        catch (InvalidSessionException ex)
        {
            ReportUnreadableAvatar(ex);
        }
        catch (ServerUnreachableException ex)
        {
            ReportUnreadableAvatar(ex);
        }
        catch (ConnectionLostException ex)
        {
            ReportUnreadableAvatar(ex);
        }
        catch (ServerErrorException ex)
        {
            ReportUnreadableAvatar(ex);
        }
    }

    private static void ReportUnreadableAvatar(Exception cause)
    {
        _logger.Warn("The avatar of the logged-in player could not be read; the first icon is shown.", cause);
    }

    private async void HandleProfileChanged(object? sender, EventArgs e)
    {
        try
        {
            await Load();
        }
        catch (ObjectDisposedException ex)
        {
            _logger.Warn("The avatar of the logged-in player could not be reloaded because the connection is closed.", ex);
        }
    }
}
