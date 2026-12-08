using System.Collections.Concurrent;

namespace Ww.Blaze.Server;

/// <summary>
/// The save store's own thread (review 2026-12-07, S4). The store is synchronous (SQLite); a session actor that called it directly held a thread-pool thread
/// for every checkpoint, and a slow disk could starve the pool for every player. Here one dedicated thread does every store call in order, and the caller
/// awaits it: the session still saves first and takes the change over after (S2), but it waits without holding a thread. One thread also means the
/// sessions never compete for SQLite's write lock.
/// </summary>
public sealed class StoreThread : IDisposable
{
    private readonly BlockingCollection<Action> _work = new();
    private readonly Thread _thread;

    public StoreThread(ISaveStore store)
    {
        Store = store;
        _thread = new Thread(Loop) { IsBackground = true, Name = "Blaze save store" };
        _thread.Start();
    }

    /// <summary>The store the thread calls. Call it directly only off the request path (start up, tests).</summary>
    public ISaveStore Store { get; }

    /// <summary>Runs <paramref name="call"/> on the store's thread. The result (or the store's exception) comes back on the thread pool, never on the store's thread.</summary>
    public Task<T> Run<T>(Func<ISaveStore, T> call)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            _work.Add(() =>
            {
                try { done.SetResult(call(Store)); }
                catch (Exception e) { done.SetException(e); }
            });
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException) { done.SetException(new ObjectDisposedException(nameof(StoreThread), "The save store has stopped.")); }
        return done.Task;
    }

    public Task Run(Action<ISaveStore> call) => Run(s => { call(s); return true; });

    private void Loop()
    {
        foreach (var work in _work.GetConsumingEnumerable()) work();
    }

    private int _stopped;

    /// <summary>Finishes what was queued, then stops the thread. Safe to call twice (the host's shutdown and the container both do).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
        _work.CompleteAdding();       // a later Run fails with ObjectDisposedException; the collection itself is left to the GC, so a late Add cannot race its disposal
        if (Thread.CurrentThread != _thread) _thread.Join();
    }
}
