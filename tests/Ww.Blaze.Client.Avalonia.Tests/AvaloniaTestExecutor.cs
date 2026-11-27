using Avalonia.Headless;
using TUnit.Core;
using TUnit.Core.Interfaces;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>
/// Runs a test on the headless Avalonia UI thread (one session for the whole run). Put <c>[TestExecutor&lt;AvaloniaTestExecutor&gt;]</c> on every test that touches controls, windows or the dispatcher;
/// tests without it (pure models and presenters) run in parallel on the thread pool like any other.
/// </summary>
public sealed class AvaloniaTestExecutor : ITestExecutor
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));

    public ValueTask ExecuteTest(TestContext context, Func<ValueTask> action) =>
        new(Session.Dispatch(async () => await action(), context.Execution.CancellationToken));
}
