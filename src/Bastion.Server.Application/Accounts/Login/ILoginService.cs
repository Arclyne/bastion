using System;
using System.Security.Cryptography;
using Bastion.Domain.Auditing;
using Bastion.Domain.Sessions;
using Bastion.Server.Application.Accounts.TwoFactor;
using Bastion.Server.Application.Common;

namespace Bastion.Server.Application.Accounts.Login;

/// <summary>
/// Logs registered players in: checks their credentials, the state of their account and, when it is turned on, the
/// code of their authenticator app or one sent to their email, opens their session and records every attempt in the
/// access log.
/// </summary>
public interface ILoginService
{
    /// <summary>
    /// Logs a player in with a nickname or an email and a password. The version of the client is checked first, so an
    /// outdated client learns nothing about the account. A wrong password counts toward the lock of the account. When the account has no second factor, a correct password clears the count and opens the session at
    /// once; when it has one, the session waits for the code of the authenticator app and the count is cleared only
    /// when that code is accepted.
    /// </summary>
    /// <param name="attempt">The identifier the player entered, the connection it came from and the time of the attempt.</param>
    /// <param name="password">The password the player entered.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> or <paramref name="password"/> is null.</exception>
    /// <exception cref="InvalidCredentialsException">
    /// No account matches the identifier, the account has no password or was deleted, or the password is wrong.
    /// </exception>
    /// <exception cref="AccountRestrictedException">The account is locked, pending, suspended or banned; the exception says which, for how many minutes it stays locked and when its suspension ends.</exception>
    /// <exception cref="TwoFactorRequiredException">
    /// The password is right and the account has a second factor; the exception carries the verification token that
    /// <see cref="CompleteLogIn"/> needs and the moment it expires.
    /// </exception>
    /// <exception cref="OutdatedClientException">
    /// The client is older than the oldest version the server accepts; the exception says which one that is. The access
    /// log records the rejection without an account.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password, the second factor, the lock or the status of the account, or a pending
    /// code, first. No session was opened.
    /// </exception>
    LoggedInPlayer LogIn(AccessAttempt attempt, string password);

    /// <summary>
    /// Finishes a login that is waiting for the code of the authenticator app. A code is accepted once, inside a window
    /// of thirty seconds before or after the current one. Three wrong codes end the login. Every three
    /// wrong codes of an account, in one login or in several, count as one failed attempt toward its lock; an accepted
    /// code clears that count. The access log records the nickname of the account the verification
    /// token belongs to.
    /// </summary>
    /// <param name="answer">The verification token that <see cref="LogIn"/> handed out and the code of the authenticator app.</param>
    /// <param name="connection">The address, device and client version the player logs in from.</param>
    /// <param name="now">The time of the attempt, in UTC.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="answer"/> or <paramref name="connection"/> is null.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, or the player abandoned the login.
    /// </exception>
    /// <exception cref="TwoFactorCodeRejectedException">
    /// The code is wrong, was already used, or used up the last attempt; the exception says which and how many
    /// attempts are left.
    /// </exception>
    /// <exception cref="AccountRestrictedException">The account was locked, suspended or banned while the player was typing the code.</exception>
    /// <exception cref="InvalidCredentialsException">The account was deleted; no operation deletes accounts yet.</exception>
    /// <exception cref="CryptographicException">The key of the authenticator app cannot be decrypted, for example because the server key changed.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password, the second factor, the lock or the status of the account, or the code,
    /// first. No session was opened.
    /// </exception>
    LoggedInPlayer CompleteLogIn(VerificationAnswer answer, ClientConnection connection, DateTime now);

    /// <summary>
    /// Sends a code of six digits to the email of the account, for a player who cannot use the authenticator app while
    /// a login waits for its code. A new code replaces the one sent before only when its email is sent, and one code
    /// can be asked for each minute. The code works until the verification token expires and shares its three attempts
    /// with the codes of the app.
    /// </summary>
    /// <param name="verificationToken">The verification token that <see cref="LogIn"/> handed out.</param>
    /// <param name="connection">The address, device and client version the player logs in from.</param>
    /// <param name="now">The time of the request, in UTC.</param>
    /// <exception cref="ArgumentNullException"><paramref name="verificationToken"/> or <paramref name="connection"/> is null.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, or the player abandoned the login, or it belongs to a
    /// step that turns the second factor on.
    /// </exception>
    /// <exception cref="AccountRestrictedException">The account was locked while the player was waiting for the code.</exception>
    /// <exception cref="EmailCodeNotSentException">
    /// A code was sent less than a minute ago, or the email could not be delivered; the exception says which and how
    /// many seconds are left before another code can be asked for.
    /// </exception>
    /// <exception cref="ConcurrentChangeException">
    /// Other requests changed the pending codes twice while the sent code was being saved. That code does not work.
    /// </exception>
    void SendEmailCode(string verificationToken, ClientConnection connection, DateTime now);

    /// <summary>
    /// Finishes a login that is waiting for the code of the authenticator app with the code sent to the email of the
    /// account instead. A code that was never asked for counts as a wrong code. Wrong codes count toward the same three
    /// attempts and the same lock of the account as the codes of the app; an accepted code clears that count, and the
    /// second factor stays on after the login.
    /// </summary>
    /// <param name="answer">The verification token that <see cref="LogIn"/> handed out and the code of the email.</param>
    /// <param name="connection">The address, device and client version the player logs in from.</param>
    /// <param name="now">The time of the attempt, in UTC.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="answer"/> or <paramref name="connection"/> is null.</exception>
    /// <exception cref="InvalidVerificationException">
    /// The verification token is unknown, expired, already used, or the player abandoned the login.
    /// </exception>
    /// <exception cref="TwoFactorCodeRejectedException">
    /// The code is wrong or used up the last attempt; the exception says which and how many attempts are left.
    /// </exception>
    /// <exception cref="AccountRestrictedException">The account was locked, suspended or banned while the player was typing the code.</exception>
    /// <exception cref="InvalidCredentialsException">The account was deleted; no operation deletes accounts yet.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the password, the second factor, the lock or the status of the account, or the code,
    /// first. No session was opened.
    /// </exception>
    LoggedInPlayer CompleteLogInWithEmailCode(VerificationAnswer answer, ClientConnection connection, DateTime now);

    /// <summary>
    /// Cancels a login that is waiting for the code of the authenticator app, so its verification token and any code
    /// sent to the email can no longer be used, and records the abandonment in the access log. An unknown or finished
    /// verification is ignored.
    /// </summary>
    /// <param name="verificationToken">The verification token that <see cref="LogIn"/> handed out.</param>
    /// <param name="connection">The address, device and client version the player logs in from.</param>
    /// <param name="now">The time of the attempt, in UTC.</param>
    /// <exception cref="ArgumentNullException"><paramref name="verificationToken"/> or <paramref name="connection"/> is null.</exception>
    /// <exception cref="ConcurrentChangeException">
    /// Another request changed the verification or a pending code first. The verification stays as that request
    /// left it.
    /// </exception>
    void AbandonLogIn(string verificationToken, ClientConnection connection, DateTime now);
}
