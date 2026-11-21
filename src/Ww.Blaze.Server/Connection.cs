using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;

namespace Ww.Blaze.Server;

/// <summary>One socket. Sending never blocks the session actor: text goes into a queue that one writer task empties.</summary>
public sealed class Connection
{
    private readonly WebSocket _socket;
    private readonly Channel<string> _out = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _writer;
    private readonly CancellationTokenSource _dead = new();
    private int _closed;

    public Connection(WebSocket socket)
    {
        _socket = socket;
        _writer = Task.Run(WriteLoop);
    }

    public CancellationToken Dead => _dead.Token;

    public void Send(string json) => _out.Writer.TryWrite(json);

    private async Task WriteLoop()
    {
        try
        {
            await foreach (var text in _out.Reader.ReadAllAsync(_dead.Token))
                await _socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, _dead.Token);
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or ObjectDisposedException) { }
    }

    /// <summary>Flush what is queued, then close. Safe to call more than once. A peer that never answers the close is cut off after two seconds.</summary>
    public async Task CloseAsync(WebSocketCloseStatus status, string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1) return;
        _out.Writer.TryComplete();
        try
        {
            await _writer.WaitAsync(TimeSpan.FromSeconds(2));
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await _socket.CloseOutputAsync(status, reason, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2));
        }
        catch (Exception e) when (e is TimeoutException or WebSocketException or ObjectDisposedException or OperationCanceledException) { }
        _ = Task.Delay(TimeSpan.FromSeconds(2)).ContinueWith(_ => _dead.Cancel());
    }

    /// <summary>The next whole text message, or null when the peer closed, the message is too large or the connection is dead.</summary>
    public async Task<string?> ReceiveAsync(int maxBytes, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var all = new MemoryStream();
        try
        {
            using var link = CancellationTokenSource.CreateLinkedTokenSource(ct, _dead.Token);
            while (true)
            {
                var r = await _socket.ReceiveAsync(buffer, link.Token);
                if (r.MessageType == WebSocketMessageType.Close) return null;
                if (r.MessageType != WebSocketMessageType.Text) return null;
                all.Write(buffer, 0, r.Count);
                if (all.Length > maxBytes) return null;
                if (r.EndOfMessage) return Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or ObjectDisposedException) { return null; }
    }
}
