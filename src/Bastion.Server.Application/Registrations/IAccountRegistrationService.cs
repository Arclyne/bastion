using System;
using Bastion.Domain.Auditing;
using Bastion.Server.Application.Accounts.Login;
using Bastion.Server.Application.Friends.Search;

namespace Bastion.Server.Application.Registrations;

/// <summary>
/// Signs new players up: creates their pending account, emails them a verification code, and activates the account
/// when the player enters that code.
/// </summary>
public interface IAccountRegistrationService
{
    /// <summary>
    /// Checks every answer of the sign-up form again, creates the pending account with its mode statistics and its
    /// verification code in one transaction, and emails the code. Every rejection and every new account is
    /// recorded in the access log.
    /// </summary>
    /// <param name="attempt">
    /// The email the player entered, the connection it came from and the time of the attempt.
    /// </param>
    /// <param name="form">The answers the player gave in the sign-up questionnaire.</param>
    /// <returns>Whether the email service accepted the verification code; the account exists either way.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="form"/> is null.
    /// </exception>
    /// <exception cref="OutdatedClientException">
    /// The client is older than the oldest version the server accepts.
    /// </exception>
    /// <exception cref="RegistrationRejectedException">
    /// An answer is not valid, the nickname is not allowed or is taken, the email is taken, or the accepted terms are
    /// not the current ones; the exception says which, with the rejected fields and the nickname suggestions.
    /// </exception>
    /// <exception cref="FriendCodeUnavailableException">No free friend code was found for the new account.</exception>
    VerificationCodeDelivery Register(AccessAttempt attempt, RegistrationForm form);

    /// <summary>
    /// Says whether a new account could take a nickname, with the same rules the sign-up applies: the nickname must be
    /// well formed, free of banned terms and not taken. Nothing is saved or logged; the sign-up checks again.
    /// </summary>
    /// <param name="nickname">The nickname the player typed.</param>
    /// <returns>The availability of the nickname, with free nicknames to pick when it is taken.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="nickname"/> is null.</exception>
    NicknameCheck CheckNickname(string nickname);

    /// <summary>
    /// Activates a pending account with the code that was emailed to it. A wrong code counts toward the attempts
    /// the code allows.
    /// </summary>
    /// <param name="attempt">
    /// The nickname or email of the account, the connection it came from and the time of the attempt.
    /// </param>
    /// <param name="enteredCode">The code the player entered.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="attempt"/> or <paramref name="enteredCode"/> is null.
    /// </exception>
    /// <exception cref="VerificationRejectedException">
    /// The code is wrong or no pending account matches the identifier, which answer the same; or the code is right
    /// but expired.
    /// </exception>
    void VerifyEmail(AccessAttempt attempt, string enteredCode);

    /// <summary>
    /// Emails a new code to a pending account, once the resend interval has passed since the last code was sent, and
    /// replaces the previous code when the email service accepts it.
    /// </summary>
    /// <param name="attempt">
    /// The nickname or email of the account, the connection it came from and the time of the attempt.
    /// </param>
    /// <returns>Whether the email service accepted the new code.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="attempt"/> is null.</exception>
    /// <exception cref="VerificationRejectedException">No pending account matches the identifier.</exception>
    /// <exception cref="VerificationResendThrottledException">
    /// The last code was sent too recently; the exception says how many seconds are left.
    /// </exception>
    VerificationCodeDelivery ResendVerificationCode(AccessAttempt attempt);
}
