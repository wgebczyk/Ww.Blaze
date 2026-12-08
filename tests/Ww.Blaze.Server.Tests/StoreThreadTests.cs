using Ww.Blaze.Server;

namespace Ww.Blaze.Server.Tests;

/// <summary>Review S4: the save store runs on its own thread and the sessions await it.</summary>
public sealed class StoreThreadTests
{
    [Test]
    public async Task Every_store_call_runs_on_the_one_store_thread_in_order()
    {
        using var io = new StoreThread(new MemorySaveStore());
        var threads = new List<int>();
        var order = new List<int>();
        var calls = Enumerable.Range(0, 50).Select(i => io.Run(_ => { threads.Add(Environment.CurrentManagedThreadId); order.Add(i); })).ToArray();
        await Task.WhenAll(calls);

        await Assert.That(threads.Distinct().Count()).IsEqualTo(1);
        await Assert.That(threads[0]).IsNotEqualTo(Environment.CurrentManagedThreadId);
        await Assert.That(order).IsEquivalentTo(Enumerable.Range(0, 50));
    }

    [Test]
    public async Task The_result_and_the_stores_failure_come_back_to_the_caller()
    {
        using var io = new StoreThread(new MemorySaveStore());
        string token = await io.Run(s => s.Register());
        await Assert.That(await io.Run(s => s.PlayerOf(token))).IsNotNull();

        await Assert.That(async () => await io.Run<int>(_ => throw new IOException("disk full"))).Throws<IOException>();
        await Assert.That(await io.Run(s => s.PlayerOf(token))).IsNotNull();     // one failure does not stop the thread
    }

    [Test]
    public async Task Stopping_finishes_what_is_queued_and_refuses_what_comes_after()
    {
        var io = new StoreThread(new MemorySaveStore());
        var gate = new ManualResetEventSlim();
        var blocked = io.Run(_ => gate.Wait());
        var queued = io.Run(s => s.Register());
        var stop = Task.Run(io.Dispose);
        gate.Set();
        await stop;

        await blocked;
        await Assert.That(await queued).IsNotNull();
        await Assert.That(async () => await io.Run(s => s.Register())).Throws<ObjectDisposedException>();
    }
}
