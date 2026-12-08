namespace Ww.Blaze.Protocol.Tests;

public class UnknownMessageTests
{
    [Test]
    public async Task A_server_message_of_a_new_type_is_told_apart_from_a_broken_one()
    {
        await Assert.That(ProtocolJson.UnknownServerMessage("""{"type":"fromTheFuture","seq":4,"replyTo":2}""")).IsEqualTo(("fromTheFuture", 4L, 2L));
        await Assert.That(ProtocolJson.UnknownServerMessage("""{"type":"welcome","seq":1}""")).IsNull();
        await Assert.That(ProtocolJson.UnknownServerMessage("""{"seq":1}""")).IsNull();
    }
}
