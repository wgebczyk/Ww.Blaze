using TUnit.Core.Executors;
using Avalonia.Controls;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

public class MainWindowTests
{
    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task Window_opens_with_the_shell_and_the_combat_screen()
    {
        var window = new MainWindow();
        window.Show();

        await Assert.That(window.Shell.ScreenHost.Content).IsTypeOf<Ww.Blaze.Client.Avalonia.Controls.BzCombatScreen>();
        await Assert.That(window.MinWidth).IsEqualTo(1280);
        await Assert.That(window.Title).IsEqualTo("Blaze");
    }
}