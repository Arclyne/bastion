using System;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Sessions;

/// <summary>
/// Closes the session of the device a player is using, and records it in the access log.
/// </summary>
public interface ILogoutService
{
    /// <summary>
    /// Closes the session of the token as a voluntary logout, and the notification channel of its device. The other
    /// sessions of the account stay open, and so does any match the player is in.
    /// </summary>
    /// <param name="attempt">
    /// The session token of the player, the connection it came from and the time of the request.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    void LogOut(SessionAttempt attempt);
}
