using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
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
using Xunit;

namespace Ww.Blaze.Client.Avalonia.Tests;

/// <summary>M5.3: the level-up screen against the real server. The party is brought to the screen by a screenless client playing level 7 of a sandbox campaign; the presenter and view then work from that client.</summary>
public class LiveLevelUpTests
{
    private static async Task<(WebApplication App, GameClient Client)> ReachLevelUp()
    {
        var app = ServerHost.Build(new ServerOptions { Development = true, ReactionTimeout = TimeSpan.FromSeconds(60) }, ["--urls", "http://127.0.0.1:0"], null);
        await app.StartAsync();
        var http = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
        var ct = TestContext.Current.CancellationToken;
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
        Assert.Equal(ClientScreen.LevelUp, c.Screen);
        return (app, c);
    }

    private static void Save(Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var dir = Path.Combine(AppContext.BaseDirectory, "renders");
        Directory.CreateDirectory(dir);
        frame!.Save(Path.Combine(dir, name), PngBitmapEncoderOptions.Default);
    }

    private static async Task Settle(LevelUpPresenter p)
    {
        for (int i = 0; i < 3; i++) { await p.WhenIdleAsync(); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaFact]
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
            Assert.Equal(3, screen.Steppers.Count);
            Assert.True(screen.Confirm.IsEnabled);
            Assert.Contains("level 8", screen.Confirm.Content!.ToString());
            Assert.Contains(client.LevelUp!.Heroes[0].Path, s => s.State == "now");
            Save(window, "live-level-up.png");

            // an upgrade pick is a command and the snapshot comes back with it picked
            var hero = client.LevelUp.Heroes[0];
            presenter.UpgradePicked(0, hero.Powers.First(p => p.CanUpgrade).Id);
            await Settle(presenter);
            Assert.False(client.LevelUp!.Heroes[0].UpgradeOpen);

            // a stepper moves a point and the preview answers; the server then holds Confirm to the free points
            int before = presenter.Preview!.NewMight;
            presenter.AttributeChanged(0, before + 1);
            await Settle(presenter);
            Assert.False(presenter.BuildModel()!.CanConfirm);          // 10 points where there are 9: one too many

            presenter.AttributeChanged(0, before);
            await Settle(presenter);
            Assert.True(presenter.BuildModel()!.CanConfirm);

            presenter.ConfirmClicked();
            await Settle(presenter);
            await client.FlushAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ClientScreen.World, client.Screen);
            window.Close();
        }
        finally { await client.DisposeAsync(); await app.StopAsync(); await app.DisposeAsync(); }
    }
}
