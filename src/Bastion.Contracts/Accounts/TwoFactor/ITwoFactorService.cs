using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Contracts.Accounts.TwoFactor;

/// <summary>
/// Turns the second factor of the logged-in player's account on and off. Every change takes two steps: the current
/// password first and then a code of the authenticator app. Turning it on also hands out the key the app scans as a QR
/// code. A player who lost the app can turn the second factor off with a code sent to the email of the account.
/// </summary>
[ServiceContract]
public interface ITwoFactorService
{
    /// <summary>
    /// Tells whether the account of the logged-in player asks for a code of the authenticator app when it logs in.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <returns><see langword="true"/> when the second factor is on.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, which has no second factor.
    /// </exception>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    bool IsTwoFactorEnabled(string? sessionToken);

    /// <summary>
    /// Checks the current password and creates the key of the authenticator app. The second factor stays off until
    /// <see cref="CompleteEnablingTwoFactor"/> accepts the first code of the app.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="password">The current password the player typed.</param>
    /// <returns>
    /// The address the QR code holds, the key to type by hand, and the verification token with the moment it expires.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, the second factor was already on, or the
    /// password is wrong.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account is locked, or this wrong password locked it and closed
    /// all its sessions; the reason says which.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    TwoFactorSetup StartEnablingTwoFactor(string? sessionToken, string? password);

    /// <summary>
    /// Turns on the second factor once the first code of the authenticator app is accepted. Three wrong codes end the
    /// change, and every three wrong codes of an account count as one failed attempt toward its lock. The owner is
    /// told by email before the answer, and the second factor stays on even if that email cannot be sent.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="answer">The verification token of the change and the six digits the app shows.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the answer is missing, or the verification token is unknown, expired,
    /// already used, abandoned, or of another account.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, or the code is wrong or used up the last
    /// attempt; the detail says which and how many attempts are left.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked while the player was typing the code, or this
    /// wrong code locked it and closed all its sessions; the reason says which.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read or write the database, or read the key of the authenticator app.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    void CompleteEnablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer);

    /// <summary>
    /// Cancels turning on the second factor: the verification token can no longer be used and the key that was not
    /// confirmed is dropped.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="verificationToken">The verification token of the change.</param>
    [OperationContract(IsOneWay = true)]
    void AbandonEnablingTwoFactor(string? sessionToken, string? verificationToken);

    /// <summary>
    /// Checks the current password before turning off the second factor. When it is already off, no code is asked for.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="password">The current password the player typed.</param>
    /// <returns>The verification token of the change and the moment it expires.</returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, the second factor was already off, or the
    /// password is wrong.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account is locked, or this wrong password locked it and closed
    /// all its sessions; the reason says which.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    IssuedVerification StartDisablingTwoFactor(string? sessionToken, string? password);

    /// <summary>
    /// Turns off the second factor once the code of the authenticator app is accepted. Three wrong codes end the change,
    /// and every three wrong codes of an account count as one failed attempt toward its lock. The owner is told by
    /// email before the answer, and the change stays even if that email cannot be sent.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="answer">The verification token of the change and the six digits the app shows.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the answer is missing, or the verification token is unknown, expired,
    /// already used, abandoned, or of another account.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, or the code is wrong, was already used, or
    /// used up the last attempt; the detail says which and how many attempts are left.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked while the player was typing the code, or this
    /// wrong code locked it and closed all its sessions; the reason says which.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read or write the database, or read the key of the authenticator app.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    void CompleteDisablingTwoFactor(string? sessionToken, AuthenticatorAnswer? answer);

    /// <summary>
    /// Sends a code to the email of the account, for a player who cannot use the authenticator app and wants to turn
    /// off the second factor. A new code replaces the one sent before only when its email is sent, and one code can be
    /// asked for each minute. The code works until the verification token expires and shares its three attempts with the
    /// codes of the app.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="verificationToken">The verification token that <see cref="StartDisablingTwoFactor"/> handed out.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the verification token is missing, unknown, expired, already used,
    /// abandoned, or of another account, or the second factor is not on yet.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, which has no second factor.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked while the player was waiting for the code.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="EmailCodeNotSentFault"/>: a code was sent less than a minute ago, or the email could not be
    /// delivered; the detail says which and how many seconds are left before another code can be asked for.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    [FaultContract(typeof(EmailCodeNotSentFault))]
    void SendRemovalEmailCode(string? sessionToken, string? verificationToken);

    /// <summary>
    /// Turns off the second factor once the code sent to the email of the account is accepted. A code that was never
    /// asked for counts as a wrong code, and wrong codes count toward the same three attempts and the same lock of the
    /// account as the codes of the app. The owner is told by email before the answer, and the change stays even if
    /// that email cannot be sent.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="answer">The verification token of the change and the code the email holds.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidSessionFault"/>: the session is not open.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="InvalidVerificationFault"/>: the answer is missing, or the verification token is unknown, expired,
    /// already used, abandoned, or of another account.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="TwoFactorRejectedFault"/>: the account is a guest, or the code is wrong or used up the last
    /// attempt; the detail says which and how many attempts are left.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="AccountRestrictedFault"/>: the account was locked while the player was typing the code, or this
    /// wrong code locked it and closed all its sessions; the reason says which.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(InvalidSessionFault))]
    [FaultContract(typeof(InvalidVerificationFault))]
    [FaultContract(typeof(TwoFactorRejectedFault))]
    [FaultContract(typeof(AccountRestrictedFault))]
    void CompleteDisablingWithEmailCode(string? sessionToken, EmailCodeAnswer? answer);

    /// <summary>
    /// Cancels turning off the second factor, so the verification token and any code sent to the email can no longer be
    /// used.
    /// </summary>
    /// <param name="sessionToken">The token of the player's open session.</param>
    /// <param name="verificationToken">The verification token of the change.</param>
    [OperationContract(IsOneWay = true)]
    void AbandonDisablingTwoFactor(string? sessionToken, string? verificationToken);
}
