using System;
using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeSessionChannel : ISessionService, ICommunicationObject
{
    private const string OperationNotSupported =
        "The notification client only subscribes, keeps alive, closes and aborts the session channel.";

    public Exception? Failure { get; set; }

    public Exception? KeepAliveFailure { get; set; }

    public Exception? CloseFailure { get; set; }

    public CommunicationState State { get; set; } = CommunicationState.Opened;

    public string? ReceivedSessionToken { get; private set; }

    public bool HasReceivedKeepAlive { get; private set; }

    public bool IsClosed { get; private set; }

    public bool IsAborted { get; private set; }

    public event EventHandler? Faulted;

    public event EventHandler? Closed
    {
        add
        {
        }

        remove
        {
        }
    }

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

    public void Subscribe(string? sessionToken)
    {
        ReceivedSessionToken = sessionToken;
        FakeFailure.ThrowIfSet(Failure);
    }

    public void KeepAlive()
    {
        HasReceivedKeepAlive = true;
        FakeFailure.ThrowIfSet(KeepAliveFailure);
    }

    public void Close()
    {
        FakeFailure.ThrowIfSet(CloseFailure);
        IsClosed = true;
        State = CommunicationState.Closed;
    }

    public void Abort()
    {
        IsAborted = true;
        State = CommunicationState.Closed;
    }

    public void RaiseFaulted()
    {
        Faulted?.Invoke(this, EventArgs.Empty);
    }

    public void Close(TimeSpan timeout)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public void Open()
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public void Open(TimeSpan timeout)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public IAsyncResult BeginClose(AsyncCallback? callback, object? state)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public IAsyncResult BeginClose(TimeSpan timeout, AsyncCallback? callback, object? state)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public IAsyncResult BeginOpen(AsyncCallback? callback, object? state)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public IAsyncResult BeginOpen(TimeSpan timeout, AsyncCallback? callback, object? state)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public void EndClose(IAsyncResult result)
    {
        throw new NotSupportedException(OperationNotSupported);
    }

    public void EndOpen(IAsyncResult result)
    {
        throw new NotSupportedException(OperationNotSupported);
    }
}
