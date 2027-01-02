using System;
using System.Collections.Generic;
using Bastion.Domain.Common;
using Bastion.Server.Application.Sessions;

namespace Bastion.Server.Host.Sessions;

public sealed class PlayerDevices
{
    private readonly Dictionary<int, NotificationSubscription> _devicesBySessionId = [];
    private int? _playingSessionId;
    private bool _isPlayChosen;

    public bool IsEmpty => _devicesBySessionId.Count == 0;

    public IReadOnlyCollection<NotificationSubscription> Devices => _devicesBySessionId.Values;

    public void Add(NotificationSubscription device)
    {
        ArgumentNullException.ThrowIfNull(device);

        int sessionId = device.Session.SessionId;
        _devicesBySessionId[sessionId] = device;
        _playingSessionId ??= sessionId;
    }

    public DeviceRemoval Remove(NotificationSubscription device)
    {
        ArgumentNullException.ThrowIfNull(device);

        int sessionId = device.Session.SessionId;
        Lookup<NotificationSubscription> foundDevice = Find(sessionId);
        if (!foundDevice.IsFound || !ReferenceEquals(foundDevice.GetValue(), device))
        {
            return DeviceRemoval.NotFound;
        }

        _devicesBySessionId.Remove(sessionId);
        if (_playingSessionId == sessionId)
        {
            _playingSessionId = null;
            _isPlayChosen = false;
        }

        var removal = new DeviceRemoval
        {
            IsRemoved = true,
            HasPlayingDevice = _playingSessionId is not null,
            HasOtherDevices = !IsEmpty,
        };
        return removal;
    }

    public Lookup<NotificationSubscription> Find(int sessionId)
    {
        NotificationSubscription? device = _devicesBySessionId.GetValueOrDefault(sessionId);
        return Lookup.FromNullable(device, $"SessionId={sessionId}");
    }

    public Lookup<NotificationSubscription> FindPlaying()
    {
        if (_playingSessionId is int playingSessionId)
        {
            return Find(playingSessionId);
        }

        return Lookup.Missing<NotificationSubscription>("No device is playing.");
    }

    public bool HasChosenOtherThan(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        return _isPlayChosen && _playingSessionId != session.SessionId;
    }

    public Lookup<NotificationSubscription> MovePlayTo(PlayerSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        _isPlayChosen = true;
        if (_playingSessionId == session.SessionId)
        {
            return Lookup.Missing<NotificationSubscription>($"SessionId={session.SessionId}");
        }

        Lookup<NotificationSubscription> foundPreviousDevice = FindPlaying();
        _playingSessionId = session.SessionId;
        return foundPreviousDevice;
    }
}
