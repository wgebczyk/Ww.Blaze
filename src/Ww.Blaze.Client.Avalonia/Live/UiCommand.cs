using System.Diagnostics;
using System.Net.WebSockets;
using Ww.Blaze.Client.Core;

namespace Ww.Blaze.Client.Avalonia.Live;

/// <summary>
/// Runs a presenter's operations one at a time (review 2026-12-07, C4). A click starts an operation without waiting for it (<c>_ = Run(...)</c>), so
/// <see cref="RunAsync"/> never throws: every failure becomes the presenter's notice, and a failure that is not the server's or the network's is also traced,
/// so a bug shows on the screen instead of becoming an unobserved task exception.
/// </summary>
public sealed class UiCommand
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Action<string?> _notice;
    private readonly Action _changed;
    private readonly bool _announceStart;
    private int _running;

    /// <param name="notice">Shows a failure on the screen.</param>
    /// <param name="changed">Tells the view to redraw: after every operation, and also before it when <paramref name="announceStart"/> (a screen that shows a busy state).</param>
    public UiCommand(Action<string?> notice, Action changed, bool announceStart = false)
    {
        _notice = notice;
        _changed = changed;
        _announceStart = announceStart;
    }

    /// <summary>An operation is running or waiting for its turn.</summary>
    public bool Busy => Volatile.Read(ref _running) > 0;

    public async Task RunAsync(Func<Task> op)
    {
        Interlocked.Increment(ref _running);
        try
        {
            if (_announceStart) Redraw();
            await _lock.WaitAsync();
            try { await op(); }
            catch (Exception e) { _notice(Describe(e)); }
            finally { _lock.Release(); }
        }
        finally { Interlocked.Decrement(ref _running); }
        Redraw();
    }

    /// <summary>Completes when no operation is running (tests, and the polls).</summary>
    public async Task WhenIdleAsync()
    {
        while (Busy) await Task.Delay(2);
    }

    /// <summary>The words for a failure. The server's and the network's are expected; anything else is a bug, traced with its stack.</summary>
    public static string Describe(Exception e)
    {
        switch (e)
        {
            case TimeoutException: return "The server did not answer.";
            case HttpRequestException or WebSocketException: return "The server could not be reached.";
            case IOException or InvalidOperationException or OperationCanceledException or ServerRefusedException: return e.Message;
            default:
                Trace.TraceError("Unexpected failure in a screen operation: {0}", e);
                return $"Something went wrong: {e.Message}";
        }
    }

    private void Redraw()
    {
        try { _changed(); }
        catch (Exception e) { Trace.TraceError("A screen failed to redraw: {0}", e); _notice($"Something went wrong: {e.Message}"); }
    }
}
