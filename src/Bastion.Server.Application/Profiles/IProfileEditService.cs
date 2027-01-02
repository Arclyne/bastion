using System;
using Bastion.Server.Application.Accounts;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Profiles;

/// <summary>
/// Reads and saves what other players see of a registered player: the icon and the links to social networks. The
/// nickname, the email and the password are not part of the profile.
/// </summary>
public interface IProfileEditService
{
    /// <summary>
    /// Reads the icon and the links of the logged-in player, the links in the order they are shown.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns>The current icon and links of the player.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The account is a guest, which has no profile to edit.</exception>
    EditableProfile GetEditableProfile(string sessionToken, DateTime now);

    /// <summary>
    /// Checks the icon and the links again, as the client did, and saves them in one transaction: the links replace
    /// the ones the player had, in the order received. When two devices save at the same time, the last one stays.
    /// </summary>
    /// <param name="attempt">
    /// The session token of the player, the connection it came from and the time of the request.
    /// </param>
    /// <param name="profile">The icon and the links the player chose.</param>
    /// <returns>The profile as it was saved.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="profile"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The account is a guest, which has no profile to edit.</exception>
    /// <exception cref="ProfileRejectedException">
    /// The icon is not one of the predefined ones, there are more links than allowed, or a link is not the address of
    /// a profile in one of the accepted social networks; the exception says which links.
    /// </exception>
    EditableProfile SaveProfile(SessionAttempt attempt, EditableProfile profile);
}
