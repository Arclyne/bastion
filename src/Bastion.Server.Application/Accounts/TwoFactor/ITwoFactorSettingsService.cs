using System;
using System.Security.Cryptography;
using Bastion.Server.Application.Common;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Application.Accounts.TwoFactor;

/// <summary>
/// Turns the second factor of a logged-in player's account on and off. Every change asks first for the current
/// password and then for a code of the authenticator app, or, to turn it off, for a code sent to the email of the
/// account. Every result is recorded in the access log.
/// </summary>
public interface ITwoFactorSettingsService
{
    /// <summary>
    /// Tells whether the account of the logged-in player asks for a code of the authenticator app when it logs in.
    /// </summary>
    /// <param name="sessionToken">The session token of the player.</param>
    /// <param name="now">The time of the request.</param>
    /// <returns><see langword="true"/> when the second factor is on.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="sessionToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    bool IsTwoFactorEnabled(string sessionToken, DateTime now);

    /// <summary>
    /// Checks the current password and creates the key the authenticator app scans, before turning on the second
    /// factor of the logged-in player's account. The key is kept, still off, until a code of the app is accepted. A wrong
    /// password counts toward the lock of the account.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="password">The current password the player typed.</param>
    /// <returns>
    /// The address the QR code holds, the key to type by hand, and the verification token that
    /// <see cref="CompleteEnablingTwoFactor"/> needs with the moment it expires.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="password"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="TwoFactorRejectedException">
    /// The second factor was already on, or the password is wrong; the exception says which.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account is locked, or this wrong password locked it and closed all its sessions.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password or a pending code first. The second factor stays off.
    /// </exception>
    AuthenticatorSetup StartEnablingTwoFactor(SessionAttempt attempt, string password);

    /// <summary>
    /// Turns on the second factor of the logged-in player's account once the first code of the authenticator app is
    /// accepted, which proves that the app holds the key. Three wrong codes end the change, and every three wrong
    /// codes of an account count as one failed attempt toward its lock. The owner is then told by email; the second
    /// factor stays on even if that email cannot be sent.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="answer">
    /// The verification token that <see cref="StartEnablingTwoFactor"/> handed out and the code of the authenticator app.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="answer"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, abandoned, or belongs to another account.
    /// </exception>
    /// <exception cref="TwoFactorCodeRejectedException">
    /// The code is wrong or used up the last attempt; the exception says which and how many attempts are left.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account was locked while the player was typing the code, or this wrong code locked it and closed all its
    /// sessions.
    /// </exception>
    /// <exception cref="CryptographicException">The key of the authenticator app cannot be decrypted, for example because the server key changed.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the account or the verification first. This request did not turn the
    /// second factor on.
    /// </exception>
    void CompleteEnablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer);

    /// <summary>
    /// Cancels turning on the second factor: the verification token can no longer be used and the key that was not
    /// confirmed is dropped. An unknown or finished verification, or one of another account, is ignored.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="verificationToken">The verification token that <see cref="StartEnablingTwoFactor"/> handed out.</param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="verificationToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the account or the verification first. The verification stays as that request
    /// left it.
    /// </exception>
    void AbandonEnablingTwoFactor(SessionAttempt attempt, string verificationToken);

    /// <summary>
    /// Checks the current password before turning off the second factor of the logged-in player's account. A wrong
    /// password counts toward the lock of the account.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="password">The current password the player typed.</param>
    /// <returns>The verification token that <see cref="CompleteDisablingTwoFactor"/> needs and the moment it expires.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="password"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="TwoFactorRejectedException">
    /// The second factor was already off, so no code is asked for, or the password is wrong; the exception says which.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account is locked, or this wrong password locked it and closed all its sessions.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password or a pending code first. The second factor stays on.
    /// </exception>
    PendingVerification StartDisablingTwoFactor(SessionAttempt attempt, string password);

    /// <summary>
    /// Turns off the second factor of the logged-in player's account once the code of the authenticator app is accepted.
    /// Three wrong codes end the change, and every three wrong codes of an account count as one failed attempt
    /// toward its lock. The owner is then told by email; the change stays even if that email cannot be sent.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="answer">
    /// The verification token that <see cref="StartDisablingTwoFactor"/> handed out and the code of the authenticator app.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="answer"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, abandoned, or belongs to another account.
    /// </exception>
    /// <exception cref="TwoFactorCodeRejectedException">
    /// The code is wrong, was already used, or used up the last attempt; the exception says which and how many
    /// attempts are left.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account was locked while the player was typing the code, or this wrong code locked it and closed all its
    /// sessions.
    /// </exception>
    /// <exception cref="CryptographicException">The key of the authenticator app cannot be decrypted, for example because the server key changed.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the account or the verification first. This request did not turn the
    /// second factor off.
    /// </exception>
    void CompleteDisablingTwoFactor(SessionAttempt attempt, VerificationAnswer answer);

    /// <summary>
    /// Sends a code of six digits to the email of the logged-in player's account, for a player who lost the
    /// authenticator app and wants to turn off the second factor. A new code replaces the one sent before only when its
    /// email is sent, and one code can be asked for each minute. The code works until the verification token expires and
    /// shares its three attempts with the codes of the app.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="verificationToken">The verification token that <see cref="StartDisablingTwoFactor"/> handed out.</param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="verificationToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, abandoned, or belongs to another account, or the
    /// second factor is not on yet.
    /// </exception>
    /// <exception cref="AccountRestrictedException">The account was locked while the player was waiting for the code.</exception>
    /// <exception cref="EmailCodeNotSentException">
    /// A code was sent less than a minute ago, or the email could not be delivered; the exception says which and how
    /// many seconds are left before another code can be asked for.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Other requests changed the pending codes twice while the sent code was being saved. That code does not work.
    /// </exception>
    void SendRemovalEmailCode(SessionAttempt attempt, string verificationToken);

    /// <summary>
    /// Turns off the second factor of the logged-in player's account once the code sent to its email is accepted. A
    /// code that was never asked for counts as a wrong code, and wrong codes count toward the same three attempts and
    /// the same lock of the account as the codes of the app. The owner is then told by email; the change stays even
    /// if that email cannot be sent.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="answer">
    /// The verification token that <see cref="StartDisablingTwoFactor"/> handed out and the code of the email.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="answer"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, abandoned, or belongs to another account.
    /// </exception>
    /// <exception cref="TwoFactorCodeRejectedException">
    /// The code is wrong or used up the last attempt; the exception says which and how many attempts are left.
    /// </exception>
    /// <exception cref="AccountRestrictedException">
    /// The account was locked while the player was typing the code, or this wrong code locked it and closed all its
    /// sessions.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the account or the verification first. This request did not turn the
    /// second factor off.
    /// </exception>
    void CompleteDisablingWithEmailCode(SessionAttempt attempt, VerificationAnswer answer);

    /// <summary>
    /// Cancels turning off the second factor, so the verification token and any code sent to the email can no longer
    /// be used. An unknown or finished verification, or one of another account, is ignored.
    /// </summary>
    /// <param name="attempt">The session token of the player, the connection it came from and the time of the request.</param>
    /// <param name="verificationToken">The verification token that <see cref="StartDisablingTwoFactor"/> handed out.</param>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="verificationToken"/> is null.</exception>
    /// <exception cref="InvalidSessionException">The session token does not match an open session.</exception>
    /// <exception cref="GuestAccountException">The session belongs to a guest account.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the verification or a pending code first. The verification stays as that request
    /// left it.
    /// </exception>
    void AbandonDisablingTwoFactor(SessionAttempt attempt, string verificationToken);
}
