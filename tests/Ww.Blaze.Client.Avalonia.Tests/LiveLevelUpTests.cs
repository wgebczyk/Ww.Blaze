using TUnit.Core.Executors;
using System.IO;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Ww.Blaze.Client.Avalonia.Controls;
using Ww.Blaze.Client.Avalonia.Live;
using Ww.Blaze.Client.Core;
using Ww.Blaze.Protocol;
using Ww.Blaze.Server;
using System.Threading.Tasks;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M5.3: the level-up screen against the real server. The party is brought to the screen by a screenless client playing level 7 of a sandbox campaign; the presenter and view then work from that client.</summary>
public class LiveLevelUpTests
{
    private static async Task<(WebApplication App, GameClient Client)> ReachLevelUp()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        var ct = TestContext.Current!.Execution.CancellationToken;
        var c = new GameClient(http, new MemoryTokenStore(null));
        await c.ConnectAsync(ct);
        for (int seed = 1; seed <= 12 && c.Screen != ClientScreen.LevelUp; seed++)
        {
            await c.RequestAsync(q => new StartSandboxCampaign(q, "default", 6, 300), ct);
            await c.FlushAsync(ct);
            await c.CommandAsync(q => new EnterLevelCmd(q, 7), ct);
            await c.FlushAsync(ct);
            await new HeadlessLevelPlayer(c, new Random(seed)).PlayLevelAsync(7, "default", 10, seed, ct: ct);
            await c.FlushAsync(ct);
        }
        await Assert.That(c.Screen).IsEqualTo(ClientScreen.LevelUp);
        return (app, c);
    }

    private static async Task Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        await Assert.That(frame).IsNotNull();
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    private static async Task Settle(LevelUpPresenter p)
    {
        for (int i = 0; i < 3; i++) { await p.WhenIdleAsync(); Dispatcher.UIThread.RunJobs(); }
    }

    [Test, TestExecutor<AvaloniaTestExecutor>]
    public async Task The_screen_shows_the_hero_at_the_new_level_with_the_upgrade_pick_and_Confirm_leaves()
    {
        var (app, client) = await ReachLevelUp();
        try
        {
            var presenter = new LevelUpPresenter(client);
            var shell = new AppShell(presenter.BuildTopBar(), new Models.PartyRailModel(8, [], new Models.RailFooterModel("", "")));
            var view = new LiveLevelUpView(presenter, shell) { Current = true };
            shell.ScreenHost.Content = view;
            var window = new Window { Width = 1600, Height = 900, Content = shell };
            window.Show();
            presenter.Reset();
            await Settle(presenter);
            view.Rebuild();
            Dispatcher.UIThread.RunJobs();

            var screen = view.Screen!;
            await Assert.That(screen.Rows.Count).IsEqualTo(3);
            await Assert.That(screen.Confirm.IsEnabled).IsTrue();
            await Assert.That(screen.Confirm.Content!.ToString()).Contains("level 8");
            await Assert.That(client.LevelUp!.Heroes[0].Path.Any(s => s.State == "now")).IsTrue();
            await Save(window, "live-level-up.png");

            // an upgrade pick is a command and the snapshot comes back with it picked
            var hero = client.LevelUp.Heroes[0];
            presenter.UpgradePicked(0, hero.Powers.First(p => p.CanUpgrade).Id);
            await Settle(presenter);
            await Assert.That(client.LevelUp!.Heroes[0].UpgradeOpen).IsFalse();

            // "Spend as suggested" places every free point and Reset takes them back (M6.8)
            var offer = presenter.BuildModel()!;
            await Assert.That(offer.Free).IsGreaterThan(0);
            await Assert.That(offer.Left).IsEqualTo(offer.Free);
            presenter.SuggestClicked();
            await Settle(presenter);
            var spent = presenter.BuildModel()!;
            await Assert.That(spent.Left).IsEqualTo(0);
            await Assert.That(spent.Added!.Sum()).IsEqualTo(offer.Free);
            await Assert.That(spent.CanConfirm).IsTrue();
            view.Rebuild();
            Dispatcher.UIThread.RunJobs();
            await Save(window, "live-level-up-spent.png");
            presenter.ResetClicked();
            await Settle(presenter);
            await Assert.That(presenter.BuildModel()!.Left).IsEqualTo(offer.Free);

            // a stepper moves a point and the preview answers; the server then holds Confirm to the free points
            int before = presenter.Preview!.NewMight;
            presenter.AttributeChanged(0, before + 4);
            await Settle(presenter);
            await Assert.That(presenter.BuildModel()!.CanConfirm).IsFalse();          // three points are waiting, so a fourth is one too many

            presenter.AttributeChanged(0, before);
            await Settle(presenter);
            await Assert.That(presenter.BuildModel()!.CanConfirm).IsTrue();

            presenter.ConfirmClicked();
            await Settle(presenter);
            await client.FlushAsync(TestContext.Current!.Execution.CancellationToken);
            await Assert.That(client.Screen).IsEqualTo(ClientScreen.World);
            window.Close();
        }
        finally { await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }
}