namespace Bastion.Client.Networking.Registrations;

public interface IRegistrationClient
{
    VerificationCodeDelivery Register(AccountRegistration registration);

    NicknameCheck CheckNickname(string nickname);

    void VerifyEmail(string identifier, string code);

    VerificationCodeDelivery ResendVerificationCode(string identifier);
}
