using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Bastion.Domain.Common;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Sessions;

public sealed class DeviceDirectory
{
    private readonly Lock _directoryLock = new();
    private readonly Dictionary<int, PlayerDevices> _devicesByAccountId = [];

    public void Add(NotificationSubscription device)
    {
        ArgumentNullException.ThrowIfNull(device);

        lock (_directoryLock)
        {
            PlayerDevices playerDevices = GetOrCreate(device.AccountId);
            playerDevices.Add(device);
        }
    }

    public DeviceRemoval Remove(NotificationSubscription device)
    {
        ArgumentNullException.ThrowIfNull(device);

        lock (_directoryLock)
        {
            if (!_devicesByAccountId.TryGetValue(device.AccountId, out PlayerDevices? playerDevices))
            {
                return DeviceRemoval.NotFound;
            }

            DeviceRemoval removal = playerDevices.Remove(device);
            if (playerDevices.IsEmpty)
            {
                _devicesByAccountId.Remove(device.AccountId);
            }

            return removal;
        }
    }

    public Lookup<NotificationSubscription> MovePlayTo(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        lock (_directoryLock)
        {
            if (!_devicesByAccountId.TryGetValue(session.AccountId, out PlayerDevices? playerDevices))
            {
                return Lookup.Missing<NotificationSubscription>($"AccountId={session.AccountId}");
            }

            return playerDevices.MovePlayTo(session);
        }
    }

    public bool HasChosenOtherThan(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        lock (_directoryLock)
        {
            return _devicesByAccountId.TryGetValue(session.AccountId, out PlayerDevices? playerDevices)
                && playerDevices.HasChosenOtherThan(session);
        }
    }

    public Lookup<NotificationSubscription> Find(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        lock (_directoryLock)
        {
            if (!_devicesByAccountId.TryGetValue(session.AccountId, out PlayerDevices? playerDevices))
            {
                return Lookup.Missing<NotificationSubscription>($"AccountId={session.AccountId}");
            }

            return playerDevices.Find(session.SessionId);
        }
    }

    public Lookup<NotificationSubscription> FindPlaying(int accountId)
    {
        lock (_directoryLock)
        {
            if (!_devicesByAccountId.TryGetValue(accountId, out PlayerDevices? playerDevices))
            {
                return Lookup.Missing<NotificationSubscription>($"AccountId={accountId}");
            }

            return playerDevices.FindPlaying();
        }
    }

    public IReadOnlyList<NotificationSubscription> ListDevicesOf(int accountId)
    {
        lock (_directoryLock)
        {
            if (!_devicesByAccountId.TryGetValue(accountId, out PlayerDevices? playerDevices))
            {
                return [];
            }

            return [.. playerDevices.Devices];
        }
    }

    public IReadOnlyList<NotificationSubscription> ListAll()
    {
        lock (_directoryLock)
        {
            IEnumerable<NotificationSubscription> devices = _devicesByAccountId.Values
                .SelectMany(playerDevices => playerDevices.Devices);
            return [.. devices];
        }
    }

    private PlayerDevices GetOrCreate(int accountId)
    {
        if (_devicesByAccountId.TryGetValue(accountId, out PlayerDevices? existingDevices))
        {
            return existingDevices;
        }

        var playerDevices = new PlayerDevices();
        _devicesByAccountId.Add(accountId, playerDevices);
        return playerDevices;
    }
}
