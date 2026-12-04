using System;
using Bastion.Server.Application.Accounts;

namespace Bastion.Server.Application.Friends;

public static class FriendCodeDraw
{
    private const int MaximumDraws = 10;
    public const string TakenWhileSavingMessage = "Another account took the drawn friend code first.";

    public static string DrawFreeCode(IFriendCodeGenerator generator, IAccountRepository accounts)
    {
        ArgumentNullException.ThrowIfNull(generator);
        ArgumentNullException.ThrowIfNull(accounts);

        for (int draw = 0; draw < MaximumDraws; draw++)
        {
            string friendCode = generator.CreateCode();
            if (!accounts.IsFriendCodeTaken(friendCode))
            {
                return friendCode;
            }
        }

        throw new FriendCodeUnavailableException();
    }
}
