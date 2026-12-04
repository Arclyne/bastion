using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bastion.Client.Networking.Accounts;
using Bastion.Client.Networking.Channels;
using Bastion.Client.Networking.Profiles;
using Bastion.Client.Networking.Sessions;
using log4net;

namespace Bastion.Client.Screens.MainMenu.Profile;

public sealed class ProfilePhotoCache
{
    private static readonly ILog _logger = LogManager.GetLogger(typeof(ProfilePhotoCache));

    private readonly LoggedInSession _session;
    private readonly IProfileClient _profiles;
    private readonly Dictionary<string, byte[]> _photosByPhotoId = new(StringComparer.Ordinal);

    public ProfilePhotoCache(LoggedInSession session, IProfileClient profiles)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(profiles);

        _session = session;
        _profiles = profiles;
    }

    public async Task<byte[]> ReadPhoto(string nickname, PlayerAvatar avatar)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        ArgumentNullException.ThrowIfNull(avatar);

        if (!avatar.HasPhoto)
        {
            return [];
        }

        if (_photosByPhotoId.TryGetValue(avatar.PhotoId, out byte[]? keptPhoto))
        {
            return keptPhoto;
        }

        try
        {
            string sessionToken = _session.Token;
            byte[] photo = await Task.Run(() => _profiles.GetPhoto(sessionToken, nickname));
            _photosByPhotoId[avatar.PhotoId] = photo;
            return photo;
        }
        catch (ProfileRejectedException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (InvalidSessionException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (ServerUnreachableException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (ConnectionLostException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
        catch (ServerErrorException ex)
        {
            return ReportUnreadablePhoto(ex);
        }
    }

    private static byte[] ReportUnreadablePhoto(Exception cause)
    {
        _logger.Warn("A profile photo could not be read; the icon is shown instead.", cause);
        return [];
    }
}
