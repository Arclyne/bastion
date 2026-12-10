using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Accounts.Settings;

/// <summary>
/// Changes the password of the logged-in player's account and closes the session of the device the player is using.
/// </summary>
[ServiceContract]
public interface IAccountSettingsService
{
    /// <summary>
    /// Checks the current password and saves the new one. The other open sessions of the account are closed and its
    /// pending verification codes stop working; the session that asked for the change stays open. A wrong current
    /// password counts as one failed attempt toward the lock of the account.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="form">The current password and the new one the player typed.</param>
    /// <returns>How many other sessions of the account were closed.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="PasswordChangeRejectedFault"/>: the form is missing, the account is a guest, the current
    /// password is wrong, or the new password breaks the password policy or equals the current one; the detail says
    /// which.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account is locked, or this wrong password locked it and closed
    /// all its sessions.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(PasswordChangeRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    int ChangePassword(string? sessionToken, PasswordChangeForm? form);

    /// <summary>
    /// Closes the session of the device the player is using and records it in the access log. The other sessions of
    /// the account stay open, and the player keeps any match in progress.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    void LogOut(string? sessionToken);
}
