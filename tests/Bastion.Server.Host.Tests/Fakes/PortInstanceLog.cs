using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Bastion.Server.Host.Tests.Fakes;

public sealed class PortInstanceLog
{
    private readonly ConcurrentDictionary<object, bool> _createdPorts = new(ReferenceEqualityComparer.Instance);
    private int _disposedCount;

    public void RecordCreated(object port)
    {
        _createdPorts.TryAdd(port, true);
    }

    public void RecordDisposed()
    {
        Interlocked.Increment(ref _disposedCount);
    }

    public int CountCreated()
    {
        return _createdPorts.Count;
    }

    public int CountDisposed()
    {
        return Volatile.Read(ref _disposedCount);
    }
}
