using System;
using System.ServiceModel;
using Bastion.Contracts.Sessions;

namespace Bastion.Client.Tests.Fakes;

public sealed class FakeSessionChannel : ISessionService, ICommunicationObject
{
    private const string OperationNotSupported =
        "The tests only subscribe, keep alive, close and abort the session channel.";

    public Exception? Failure { get; set; }

    public Exception? KeepAliveFailure { get; set; }

    public Exception? CloseFailure { get; set; }

    public CommunicationState State { get; set; } = CommunicationState.Opened;

    public Action? DuringSubscribe { get; set; }

    public Action? DuringKeepAlive { get; set; }

    public string? ReceivedSessionToken { get; private set; }

    public bool HasReceivedKeepAlive { get; private set; }

    public bool IsClosed { get; private set; }

    public bool IsAborted { get; private set; }

    public event EventHandler? Faulted;

    public event EventHandler? Closed;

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
        DuringSubscribe?.Invoke();
        FakeFailure.ThrowIfSet(Failure);
    }

    public void KeepAlive()
    {
        HasReceivedKeepAlive = true;
        DuringKeepAlive?.Invoke();
        FakeFailure.ThrowIfSet(KeepAliveFailure);
    }

    public void Close()
    {
        FakeFailure.ThrowIfSet(CloseFailure);
        IsClosed = true;
        State = CommunicationState.Closed;
        RaiseClosed();
    }

    public void Abort()
    {
        IsAborted = true;
        State = CommunicationState.Closed;
        RaiseClosed();
    }

    public void RaiseFaulted()
    {
        Faulted?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseClosed()
    {
        Closed?.Invoke(this, EventArgs.Empty);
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
