using Bastion.Server.Application.Registrations;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakeVerificationEmailSender : IVerificationEmailSender
{
    public VerificationEmail? LastEmail { get; private set; }

    public VerificationEmailException? SendFailure { get; set; }

    public void Send(VerificationEmail verificationEmail)
    {
        if (SendFailure is not null)
        {
            throw SendFailure;
        }

        LastEmail = verificationEmail;
    }
}
