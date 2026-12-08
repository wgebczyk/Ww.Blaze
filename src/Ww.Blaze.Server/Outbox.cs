using Ww.Blaze.Protocol;

namespace Ww.Blaze.Server;

/// <summary>
/// The session's way out (A1 step 1): the connection of the moment and the numbering of what is sent on it. A new connection starts the numbering again;
/// with no connection, messages are dropped (the client gets the whole state when it comes back). Used by the session actor's loop only, so it needs no locks.
/// </summary>
internal sealed class Outbox
{
    private long _seq;

    public Connection? Conn { get; private set; }

    /// <summary>A new connection takes over; the old one, if any, is returned for the caller to close.</summary>
    public Connection? Attach(Connection conn)
    {
        var old = Conn;
        Conn = conn;
        _seq = 0;
        return old;
    }

    public void Detach() => Conn = null;

    public long Next() => ++_seq;

    public void Send(ServerMessage m) => Conn?.Send(ProtocolJson.Write(m));

    /// <summary>The message is not taken at all (wrong mode, bad input, nothing to act on).</summary>
    public void Refuse(long replyTo, string reason, string? detail = null) => Send(new Refused(Next(), replyTo, reason, detail));

    /// <summary>A command was taken but refused.</summary>
    public void Fail(long replyTo, string? refusal, string? detail = null) => Send(new CommandResult(Next(), replyTo, false, refusal, detail));

    /// <summary>A command was taken and done.</summary>
    public void Ok(long replyTo) => Send(new CommandResult(Next(), replyTo, true));
}
