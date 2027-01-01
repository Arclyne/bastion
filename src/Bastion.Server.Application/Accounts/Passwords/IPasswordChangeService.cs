using System;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Accounts.Passwords;

/// <summary>
/// Changes the password of a logged-in player's account. The current password proves who the player is, a wrong one
/// counts toward the lock of the account, and every answer to a registered player is recorded in the access log.
/// </summary>
public interface IPasswordChangeService
{
    /// <summary>
    /// Checks the current password, saves the new one with a new salt, closes the other open sessions of the account
    /// and invalidates its pending verification codes, all in one transaction. The owner is then told by email; the
    /// change stays even if that email cannot be sent.
    /// </summary>
    /// <param name="attempt">
    /// The session token of the player, the connection it came from and the time of the request.
    /// </param>
    /// <param name="change">The current password and the new one the player typed.</param>
    /// <returns>How many other sessions of the account were closed.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="change"/> is null.
    /// </exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="PasswordChangeRejectedException">
    /// The account is a guest, the current password is wrong, or the new password breaks the password policy or equals
    /// the current one; the exception says which.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account is locked, or this wrong password locked it and closed all its sessions.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password or a pending code first, or locked the account. The new password was not
    /// saved.
    /// </exception>
    int ChangePassword(SessionAttempt attempt, PasswordChange change);
}
