using System.Collections.Generic;
using System.Threading.Tasks;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class ManualTaskScheduler : TaskScheduler
{
    private readonly Queue<Task> _queuedTasks = new();

    public int CountQueued()
    {
        return _queuedTasks.Count;
    }

    public void RunQueued()
    {
        while (_queuedTasks.TryDequeue(out Task? task))
        {
            TryExecuteTask(task);
        }
    }

    protected override IEnumerable<Task> GetScheduledTasks()
    {
        return [.. _queuedTasks];
    }

    protected override void QueueTask(Task task)
    {
        _queuedTasks.Enqueue(task);
    }

    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
    {
        return false;
    }
}
