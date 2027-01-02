namespace Bastion.Server.Application.Sessions;

public sealed record PlayerSession
{
    public PlayerSession(int sessionId, int accountId)
    {
        SessionId = sessionId;
        AccountId = accountId;
    }

    public int SessionId { get; }

    public int AccountId { get; }

    public bool IsGuest { get; init; }
}
