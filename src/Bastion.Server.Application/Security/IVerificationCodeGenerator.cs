namespace Bastion.Server.Application.Security;

public interface IVerificationCodeGenerator
{
    GeneratedToken Generate();

    byte[] Hash(string code);
}
