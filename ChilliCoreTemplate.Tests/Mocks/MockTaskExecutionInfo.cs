using ChilliSource.Cloud.Core.Distributed;
using System.Threading;

namespace ChilliCoreTemplate.Tests.Mocks;

/// <summary>
/// Fake <see cref="ITaskExecutionInfoAsync"/> for tests: counts SendAliveSignal() calls and never
/// requests cancellation.
/// </summary>
public class MockTaskExecutionInfo : ITaskExecutionInfoAsync
{
    private int _aliveSignalCount;

    public int AliveSignalCount => Volatile.Read(ref _aliveSignalCount);

    public bool IsCancellationRequested => false;

    public CancellationToken CancellationToken => CancellationToken.None;

    public TaskRunInfo Run => null;

    public void SendAliveSignal() => Interlocked.Increment(ref _aliveSignalCount);
}
