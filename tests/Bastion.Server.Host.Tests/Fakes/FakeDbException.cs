using System.Data.Common;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeDbException : DbException
{
    public const string UnreachableDatabaseMessage = "The test database could not be reached.";

    public FakeDbException()
        : base(UnreachableDatabaseMessage)
    {
    }
}
