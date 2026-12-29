namespace Bastion.Server.Application.Mail;

public interface IVerificationEmailSender
{
    void Send(VerificationEmail verificationEmail);
}
