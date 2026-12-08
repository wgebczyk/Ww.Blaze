using System.Reflection;
using Ww.Blaze.Protocol;
using Ww.Blaze.Rules;

namespace Ww.Blaze.Server.Tests;

/// <summary>The route table (A1 step 7) and the refusal codes (A2): every message has a route, and every code the rules and the content give has its constant.</summary>
public sealed class SessionRouteTableTests
{
    private static readonly Type[] Messages = typeof(ClientMessage).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(ClientMessage).IsAssignableFrom(t)).ToArray();

    [Test]
    public async Task Every_client_message_has_a_route()
    {
        var missing = Messages.Where(t => !SessionRoutes.Table.ContainsKey(t)).Select(t => t.Name).ToArray();
        await Assert.That(missing).IsEmpty();
        await Assert.That(SessionRoutes.Table.Count).IsEqualTo(Messages.Length);
    }

    [Test]
    public async Task Commands_are_routed_as_commands_and_everything_else_as_requests()
    {
        var wrong = SessionRoutes.Table.Where(r => (r.Key.Name.EndsWith("Cmd") ? MessageKind.Command : MessageKind.Request) != r.Value.Kind).Select(r => r.Key.Name).ToArray();
        await Assert.That(wrong).IsEmpty();
    }

    [Test]
    public async Task Every_refusal_of_the_rules_has_its_constant()
    {
        var codes = typeof(Refusals).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
        Type[] enums = [typeof(CampaignRefusal), typeof(DungeonRefusal), typeof(SocketRefusal), typeof(ForgeRefusal), typeof(Refusal)];
        var missing = enums.SelectMany(e => Enum.GetNames(e).Where(n => n != "None" && !codes.Contains(n)).Select(n => $"{e.Name}.{n}")).ToArray();
        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task Every_code_the_rules_and_the_content_refuse_with_has_its_constant()
    {
        var codes = Constants(typeof(Refusals)).ToHashSet();
        Type[] lists = [typeof(LoadoutCodes), typeof(Ww.Blaze.Content.HeroCreationCodes)];
        var missing = lists.SelectMany(t => Constants(t).Where(c => !codes.Contains(c)).Select(c => $"{t.Name}.{c}")).ToArray();
        await Assert.That(missing).IsEmpty();
    }

    private static IEnumerable<string> Constants(Type t) => t.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!);

    [Test]
    public async Task Every_refusal_constant_is_its_own_name()
    {
        var wrong = typeof(Refusals).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && (string)f.GetRawConstantValue()! != f.Name).Select(f => f.Name).ToArray();
        await Assert.That(wrong).IsEmpty();
    }
}
