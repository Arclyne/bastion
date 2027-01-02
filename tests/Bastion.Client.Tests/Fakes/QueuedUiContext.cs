using System;
using System.Collections.Generic;
using System.Threading;

namespace Bastion.Client.Tests.Fakes;

public sealed class QueuedUiContext : SynchronizationContext
{
    private readonly Queue<Action> _queuedActions = [];

    public override void Post(SendOrPostCallback d, object? state)
    {
        ArgumentNullException.ThrowIfNull(d);

        Action action = () => d(state);
        _queuedActions.Enqueue(action);
    }

    public TViewModel CreateViewModel<TViewModel>(Func<TViewModel> viewModelFactory)
    {
        ArgumentNullException.ThrowIfNull(viewModelFactory);

        SynchronizationContext? previousContext = Current;
        SetSynchronizationContext(this);
        try
        {
            return viewModelFactory();
        }
        finally
        {
            SetSynchronizationContext(previousContext);
        }
    }

    public void RunQueued()
    {
        while (_queuedActions.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
