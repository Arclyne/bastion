using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bastion.Contracts.Notifications;
using CoreWCF;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class FakeNotificationCallback : INotificationCallback, ICommunicationObject
{
    private const string OperationNotSupported =
        "The registry only sends notifications to the callback channel and aborts it.";

    private readonly List<Notification?> _notifications = [];
    private EventHandler? _closed;

    public Exception? Failure { get; set; }

    public Action? WorkDuringDelivery { get; set; }

    public CommunicationState State { get; set; } = CommunicationState.Opened;

    public bool IsLostWhenWatched { get; set; }

    public bool IsAborted { get; private set; }

    public IReadOnlyList<Notification?> Notifications
    {
        get
        {
            return _notifications;
        }
    }

    public event EventHandler? Closed
    {
        add
        {
            _closed += value;
            LoseChannelIfAsked();
        }

        remove
        {
            _closed -= value;
        }
    }

    public event EventHandler? Faulted;

    public event EventHandler? Closing
    {
        add
        {
        }

        remove
        {
        }
    }

    public event EventHandler? Opened
    {
        add
        {
        }

        remove
        {
        }
    }

    public event EventHandler? Opening
    {
        add
        {
        }

        remove
        {
        }
    }

    public void Notify(Notification? notification)
    {
        FakeFailure.ThrowIfSet(Failure);
        _notifications.Add(notification);
        WorkDuringDelivery?.Invoke();
    }

    public void Abort()
    {
        IsAborted = true;
        State = CommunicationState.Closed;
    }

    public void RaiseClosed()
    {
        _closed?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseFaulted()
    {
        Faulted?.Invoke(this, EventArgs.Empty);
    }

    public Task CloseAsync()
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public Task CloseAsync(CancellationToken token)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public Task OpenAsync()
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public Task OpenAsync(CancellationToken token)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    private void LoseChannelIfAsked()
    {
        if (IsLostWhenWatched)
        {
            State = CommunicationState.Closed;
        }
    }
}
