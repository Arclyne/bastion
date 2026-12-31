using System.ServiceModel;

namespace Bastion.Contracts.Accounts.Login;

/// <summary>
/// Logs players in and opens their session: registered players with their credentials, and guests without an account.
/// When an account has the second factor on, the login takes two steps: the password first and then the code of the
/// authenticator app, or a code sent to the email of the account when the player cannot use the app.
/// </summary>
[ServiceContract]
public interface IAccountService
{
    /// <summary>
    /// Logs a player in with a nickname or an email and a password, and records the attempt in the access log. When the
    /// account has the second factor on, no session is opened yet: the fault hands out the verification token that
    /// <see cref="CompleteLogIn"/> needs.
    /// </summary>
    /// <param name="credentials">The nickname or email and the password the player entered.</param>
    /// <param name="device">The fingerprint and the version of the client the player logs in from.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidCredentialsFault"/>: the credentials or the device are missing, no account matches the
    /// identifier, the account was deleted, or the password is wrong.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account is locked, pending, suspended or banned; the detail says
    /// which, for how many minutes it stays locked and when its suspension ends.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRequiredFault"/>: the password is right and the account asks for the code of its
    /// authenticator app; the detail carries the verification token and the moment it expires.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="OutdatedClientFault"/>: the client is older than the oldest version the server accepts; the
    /// detail says which one that is.
    /// </exception>
    /// <exception cref="FaultException">The server could not record the login or read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidCredentialsFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    [FaultContract(typeof(TwoFactorRequiredFault))]
    [FaultContract(typeof(OutdatedClientFault))]
    PlayerSession LogIn(PlayerCredentials? credentials, ClientDevice? device);

    /// <summary>
    /// Finishes a login that is waiting for the code of the authenticator app and opens the session. A code is accepted
    /// once; three wrong codes end the login. Every three wrong codes of an account, in one login or in several, count as
    /// one failed attempt toward its lock. The access log records the nickname of the account the verification token belongs to.
    /// </summary>
    /// <param name="answer">The verification token of the login and the six digits the authenticator app shows.</param>
    /// <param name="device">The fingerprint and the version of the client the player logs in from.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the answer or the device is missing, or the verification token is
    /// unknown, expired, already used or abandoned.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="LoginCodeRejectedFault"/>: the code is wrong, was already used, or used up the last attempt; the
    /// detail says which and how many attempts are left.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked, suspended or banned while the player was typing
    /// the code.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not record the login, read the database, or read the key of the authenticator app.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(LoginCodeRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    PlayerSession CompleteLogIn(AuthenticatorAnswer? answer, ClientDevice? device);

    /// <summary>
    /// Sends a code to the email of the account, for a player who cannot use the authenticator app while a login waits
    /// for its code. A new code replaces the one sent before only when its email is sent, and one code can be asked for
    /// each minute. The code works until the verification token expires and shares its three attempts with the codes of
    /// the app.
    /// </summary>
    /// <param name="verificationToken">The verification token that <see cref="LogIn"/> handed out.</param>
    /// <param name="device">The fingerprint and the version of the client the player logs in from.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the verification token or the device is missing, or the verification
    /// token is unknown, expired, already used or abandoned, or belongs to a step that turns the second factor on.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked while the player was waiting for the code.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="EmailCodeNotSentFault"/>: a code was sent less than a minute ago, or the email could not be
    /// delivered; the detail says which and how many seconds are left before another code can be asked for.
    /// </exception>
    /// <exception cref="FaultException">The server could not record the request or read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    [FaultContract(typeof(EmailCodeNotSentFault))]
    void SendLoginEmailCode(string? verificationToken, ClientDevice? device);

    /// <summary>
    /// Finishes a login that is waiting for the code of the authenticator app with the code sent to the email of the
    /// account instead, and opens the session. A code that was never asked for counts as a wrong code. Wrong codes count
    /// toward the same three attempts and the same lock of the account as the codes of the app, and the second factor
    /// stays on after the login.
    /// </summary>
    /// <param name="answer">The verification token of the login and the code the email holds.</param>
    /// <param name="device">The fingerprint and the version of the client the player logs in from.</param>
    /// <returns>The token of the new session, with the nickname and preferred language of the player.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the answer or the device is missing, or the verification token is
    /// unknown, expired, already used or abandoned.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="LoginCodeRejectedFault"/>: the code is wrong or used up the last attempt; the detail says which
    /// and how many attempts are left.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked, suspended or banned while the player was typing
    /// the code.
    /// </exception>
    /// <exception cref="FaultException">The server could not record the login or read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(LoginCodeRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    PlayerSession CompleteLogInWithEmailCode(EmailCodeAnswer? answer, ClientDevice? device);

    /// <summary>
    /// Cancels a login that is waiting for the code of the authenticator app, so its verification token and any code
    /// sent to the email can no longer be used, and records the abandonment in the access log.
    /// </summary>
    /// <param name="verificationToken">The verification token of the login.</param>
    /// <param name="device">The fingerprint and the version of the client the player logs in from.</param>
    [OperationContract(IsOneWay = true)]
    void AbandonLogIn(string? verificationToken, ClientDevice? device);

    /// <summary>
    /// Lets a person play without registering: creates a guest account named Guest# followed by the next guest number,
    /// opens its session and records the entry in the access log. A guest can only join a private room by its code. An
    /// address can enter as a guest twenty times in sixty minutes.
    /// </summary>
    /// <param name="device">The fingerprint and the version of the client the guest enters from.</param>
    /// <returns>
    /// The token of the new session, with the guest nickname, the default language and
    /// <see cref="PlayerSession.IsGuest"/> turned on.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidCredentialsFault"/>: the device is missing.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="GuestEntryRejectedFault"/>: the address reached the limit of guest entries; the detail says how
    /// many minutes are left until it can enter again.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="OutdatedClientFault"/>: the client is older than the oldest version the server accepts; the
    /// detail says which one that is.
    /// </exception>
    /// <exception cref="FaultException">The server could not create the guest account or read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidCredentialsFault))]
    [FaultContract(typeof(GuestEntryRejectedFault))]
    [FaultContract(typeof(OutdatedClientFault))]
    PlayerSession EnterAsGuest(ClientDevice? device);
}
