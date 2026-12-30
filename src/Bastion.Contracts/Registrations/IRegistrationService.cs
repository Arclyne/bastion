using System.ServiceModel;
using Bastion.Contracts.Accounts.Login;

namespace Bastion.Contracts.Registrations;

/// <summary>
/// Signs new players up, says whether a nickname is free, checks the code sent to their email and sends a new code
/// when they ask for it.
/// </summary>
[ServiceContract]
public interface IRegistrationService
{
    /// <summary>
    /// Creates a pending account from the sign-up questionnaire, emails it a verification code and records the attempt
    /// in the access log.
    /// </summary>
    /// <param name="form">The answers the player gave in the sign-up questionnaire.</param>
    /// <param name="device">The fingerprint and the version of the client the player signs up from.</param>
    /// <returns>
    /// <see cref="VerificationCodeDelivery.Sent"/> when the mail service accepted the email, or
    /// <see cref="VerificationCodeDelivery.NotSent"/> when the account was created but the email could not be sent.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="RegistrationRejectedFault"/>: the form or the device is missing, an answer breaks a rule, the
    /// nickname is not allowed or is taken, the email is taken, or the terms are outdated; the detail says which,
    /// lists the rejected answers, suggests free nicknames when the nickname is taken and gives the current terms
    /// version.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="OutdatedClientFault"/>: the client is older than the oldest version the server accepts.
    /// </exception>
    /// <exception cref="FaultException">
    /// The server could not read or write the database, or found no free friend code.
    /// </exception>
    [OperationContract]
    [FaultContract(typeof(RegistrationRejectedFault))]
    [FaultContract(typeof(OutdatedClientFault))]
    VerificationCodeDelivery Register(RegistrationForm? form, ClientDevice? device);

    /// <summary>
    /// Says whether a new account could take a nickname, with the rules the sign-up applies, so the questionnaire can
    /// warn before the last step. Nothing is saved; <see cref="Register"/> checks again.
    /// </summary>
    /// <param name="nickname">The nickname the player typed.</param>
    /// <returns>
    /// Whether the nickname is free, malformed, not allowed or taken, with free nicknames to pick when it is taken.
    /// </returns>
    /// <exception cref="FaultException">The server could not read the database.</exception>
    [OperationContract]
    NicknameCheckResult CheckNickname(string? nickname);

    /// <summary>
    /// Activates a pending account when the code matches the one sent to its email.
    /// </summary>
    /// <param name="identifier">The nickname or the email of the pending account.</param>
    /// <param name="code">The six-digit code the player entered.</param>
    /// <param name="device">The fingerprint and the version of the client the player verifies from.</param>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="EmailVerificationRejectedFault"/>: the device is missing, the code is wrong or no longer
    /// pending, no pending account matches the identifier, or another request changed the code first; or the code is
    /// right but expired. The detail says which.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(EmailVerificationRejectedFault))]
    void VerifyEmail(string? identifier, string? code, ClientDevice? device);

    /// <summary>
    /// Emails a new code to a pending account and, once it is sent, replaces the previous one.
    /// </summary>
    /// <param name="identifier">The nickname or the email of the pending account.</param>
    /// <param name="device">The fingerprint and the version of the client the player asks from.</param>
    /// <returns>
    /// <see cref="VerificationCodeDelivery.Sent"/> when the mail service accepted the email, or
    /// <see cref="VerificationCodeDelivery.NotSent"/> when the email could not be sent and the previous code still
    /// works.
    /// </returns>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="EmailVerificationRejectedFault"/>: the device is missing, or no pending account matches the
    /// identifier.
    /// </exception>
    /// <exception cref="FaultException{TDetail}">
    /// With <see cref="EmailVerificationResendThrottledFault"/>: the resend interval has not passed since the last code
    /// was sent, or another request replaced the code at the same time; the detail says how many seconds to wait.
    /// </exception>
    /// <exception cref="FaultException">The server could not read or write the database.</exception>
    [OperationContract]
    [FaultContract(typeof(EmailVerificationRejectedFault))]
    [FaultContract(typeof(EmailVerificationResendThrottledFault))]
    VerificationCodeDelivery ResendVerificationCode(string? identifier, ClientDevice? device);
}
