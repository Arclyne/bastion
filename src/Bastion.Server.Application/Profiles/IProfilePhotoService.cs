using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Profiles;

/// <summary>
/// Keeps the photo a registered player shows in place of the icon. The photo is a square PNG that the client already
/// cut and scaled; the server keeps it in a folder and the account keeps only the file name. The icon stays saved, so
/// removing the photo shows the icon again.
/// </summary>
public interface IProfilePhotoService
{
    /// <summary>
    /// Checks the photo again, as the client did, and writes a new PNG with only its pixels, so nothing else that came
    /// in the file is kept. The new file gets a name the server makes up and is shown in place of the icon. The photo
    /// the player had before is deleted. When two devices change it at the same time, the last one stays.
    /// </summary>
    /// <param name="attempt">
    /// The session token of the player, the connection it came from and the time of the request.
    /// </param>
    /// <param name="photo">The bytes of the PNG photo.</param>
    /// <returns>The id of the new photo; every photo gets an id of its own.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="photo"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The account is a guest, which has no profile to edit.</exception>
    /// <exception cref="ProfileRejectedException">
    /// The photo is not a whole PNG of the expected size in pixels or is larger than allowed.
    /// </exception>
    /// <exception cref="ProfilePhotoFolderException">The photo could not be written to the folder.</exception>
    string ChangePhoto(SessionAttempt attempt, byte[] photo);

    /// <summary>
    /// Stops showing the photo of the player, who sees the saved icon again, and deletes the photo file. A player
    /// without a photo keeps it that way.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The time of the request.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The account is a guest, which has no profile to edit.</exception>
    void RemovePhoto(string sessionToken, DateTime now);

    /// <summary>
    /// Reads the photo of the player with the given nickname, so the client can show it. Guests can look too.
    /// </summary>
    /// <param name="sessionToken">The token of the viewer's open session.</param>
    /// <param name="nickname">The nickname of the player whose photo is shown.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The bytes of the PNG photo.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="sessionToken"/> or <paramref name="nickname"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="ProfileRejectedException">
    /// No active player has that nickname, the player shows the icon and has no photo, or the file in the folder is not
    /// a whole photo.
    /// </exception>
    /// <exception cref="ProfilePhotoFolderException">The photo file could not be read.</exception>
    byte[] GetPhoto(string sessionToken, string nickname, DateTime now);
}
