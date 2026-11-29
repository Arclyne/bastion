using System.Text;
using Bastion.Server.Application.Security;

namespace Bastion.Server.Application.Tests.Fakes;

public sealed class FakePasswordHasher : IPasswordHasher
{
    private static readonly byte[] _newSalt = [7];

    public int SimulatedCheckCount { get; private set; }

    public static byte[] ComputeHash(string password)
    {
        return Encoding.UTF8.GetBytes(password);
    }

    public bool IsPasswordCorrect(string enteredPassword, byte[]? storedHash, byte[]? storedSalt)
    {
        if (storedHash is null)
        {
            return false;
        }

        string storedPassword = Encoding.UTF8.GetString(storedHash);
        return storedPassword == enteredPassword;
    }

    public void SimulatePasswordCheck(string enteredPassword)
    {
        SimulatedCheckCount++;
    }

    public HashedPassword HashNewPassword(string password)
    {
        byte[] hash = ComputeHash(password);
        return new HashedPassword(hash, _newSalt);
    }
}
