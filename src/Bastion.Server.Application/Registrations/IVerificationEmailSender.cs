namespace Bastion.Server.Application.Registrations;

public interface IVerificationEmailSender
{
    void Send(VerificationEmail verificationEmail);
}
