namespace Bastion.Server.Adapters.Security;

public interface ISecretProtector
{
    byte[] Protect(byte[] secret);

    byte[] Unprotect(byte[] protectedSecret);
}
