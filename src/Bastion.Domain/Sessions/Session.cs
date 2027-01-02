using System;

namespace Bastion.Domain.Sessions;

public class Session
{
    public const int MaximumLifetimeHours = 24;

    public Session(int accountId, byte[] tokenHash, DateTime issuedAt, ClientConnection connection)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);
        ArgumentNullException.ThrowIfNull(connection);

        AccountId = accountId;
        TokenHash = tokenHash;
        StartedAt = issuedAt;
        LastUsedAt = issuedAt;
        ExpiresAt = issuedAt.AddHours(MaximumLifetimeHours);
        IpAddress = connection.IpAddress;
        DeviceFingerprint = connection.DeviceFingerprint;
        ClientVersion = connection.ClientVersion;
    }

    private Session()
    {
        TokenHash = [];
        IpAddress = string.Empty;
        DeviceFingerprint = string.Empty;
        ClientVersion = string.Empty;
    }

    public int SessionId { get; private set; }

    public int AccountId { get; private set; }

    public byte[] TokenHash { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime LastUsedAt { get; private set; }

    public DateTime? EndedAt { get; private set; }

    public SessionCloseReason? CloseReason { get; private set; }

    public string IpAddress { get; private set; }

    public string DeviceFingerprint { get; private set; }

    public string ClientVersion { get; private set; }

    public bool IsActiveAt(DateTime now)
    {
        return EndedAt is null && now < ExpiresAt;
    }

    public void Close(SessionCloseReason reason, DateTime now)
    {
        if (EndedAt is not null)
        {
            throw new InvalidOperationException("The session is already closed.");
        }

        EndedAt = now;
        CloseReason = reason;
    }

    public void Expire(DateTime now)
    {
        if (now < ExpiresAt)
        {
            throw new InvalidOperationException("The session has not expired yet.");
        }

        Close(SessionCloseReason.Expired, ExpiresAt);
    }
}
