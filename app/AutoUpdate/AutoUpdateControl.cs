using GHelper.Helpers;
using System.Diagnostics;
using System.Net.Http;

namespace GHelper.AutoUpdate;

internal sealed class AutoUpdateControl
{
    private static readonly Version Installed = typeof(AutoUpdateControl).Assembly.GetName().Version!;
    private static readonly HttpClient Client = FluentRelease.CreateClient();
    private readonly SettingsForm settings;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };
    private FluentRelease? available;
    private string? notified;
    private bool busy;
    private bool exiting;

    internal AutoUpdateControl(SettingsForm form)
    {
        settings = form;
        ShowVersion();
        // The dashboard may stay hidden for the entire session when started by Task Scheduler.
        timer.Tick += async (_, _) => await CheckAsync();
        Application.ApplicationExit += (_, _) =>
        {
            exiting = true;
            timer.Dispose();
        };
        if (!AppConfig.Is("skip_updates")) timer.Start();
    }

    private void ShowVersion()
    {
        if (available == null)
            settings.SetVersionLabel(FluentRelease.TagFor(Installed));
        else
            settings.SetVersionLabel($"{Properties.Strings.DownloadUpdate} {available.Tag}", true);
    }

    internal void OpenReleases()
    {
        try { Process.Start(new ProcessStartInfo(FluentRelease.ReleasesPage) { UseShellExecute = true }); }
        catch (Exception ex) { Logger.WriteLine("Could not open Fluent releases: " + ex.Message); }
    }

    internal async Task CheckAsync(bool manual = false)
    {
        if (busy || (!manual && AppConfig.Is("skip_updates"))) return;
        busy = true;
        timer.Stop();
        bool success = false;
        try
        {
            var latest = await FluentRelease.LatestAsync(Client);
            if (exiting || settings.IsDisposed) return;
            if (latest == null) throw new InvalidDataException("No compatible Fluent release asset found.");
            success = true;
            available = latest.Version > Installed ? latest : null;
            Logger.WriteLine($"Fluent update check: installed {FluentRelease.TagFor(Installed)}, latest {latest.Tag}");
            ShowVersion();
            if (available == null)
            {
                if (manual) settings.ShowMessage($"G-Helper {FluentRelease.TagFor(Installed)} is up to date.", "G-Helper Fluent");
            }
            else if (manual || AppConfig.GetString("skip_version") != available.Tag)
            {
                if (manual || settings.Visible) await OfferAsync(available);
                else if (notified != available.Tag)
                {
                    notified = available.Tag;
                    Program.trayIcon.ShowBalloonTip(6000, "G-Helper Fluent",
                        $"{available.Tag} is available. Open G-Helper to review the update.", ToolTipIcon.Info);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.WriteLine("Fluent update check failed: " + ex.Message);
            if (manual && !exiting && !settings.IsDisposed)
                settings.ShowMessage("Could not check the fork's releases. Please try again later.", "G-Helper Fluent");
        }
        finally
        {
            busy = false;
            if (!exiting && !settings.IsDisposed && !AppConfig.Is("skip_updates"))
            {
                timer.Interval = (int)(success ? TimeSpan.FromHours(12) : TimeSpan.FromMinutes(15)).TotalMilliseconds;
                timer.Start();
            }
        }
    }

    internal async Task DashboardOpenedAsync()
    {
        if (busy || available == null || AppConfig.Is("skip_updates") ||
            AppConfig.GetString("skip_version") == available.Tag) return;
        busy = true;
        try { await OfferAsync(available); }
        finally { busy = false; }
    }

    internal async Task VersionClickedAsync()
    {
        if (available == null) OpenReleases();
        else await CheckAsync(manual: true);
    }

    private async Task OfferAsync(FluentRelease release)
    {
        var answer = settings.ShowMessage(
            $"Update G-Helper Fluent to {release.Tag} from MaxTheKiller76/g-helper?\n\n" +
            "This unsigned build will replace the current executable and restart G-Helper.",
            "G-Helper Fluent", MessageBoxButtons.YesNo);
        if (answer != DialogResult.Yes)
        {
            AppConfig.Set("skip_version", release.Tag);
            return;
        }

        try
        {
            var bytes = await release.DownloadAsync(Client);
            if (exiting || settings.IsDisposed) return;
            UpdateInstaller.Install(Application.ExecutablePath, bytes, release.Version, path =>
            {
                using var process = Process.Start(new ProcessStartInfo(path)
                {
                    WorkingDirectory = Path.GetDirectoryName(path)!,
                    UseShellExecute = false
                });
                if (process == null) throw new IOException("G-Helper could not restart.");
            });
            exiting = true;
            timer.Stop();
            Application.Exit();
        }
        catch (Exception ex)
        {
            Logger.WriteLine("Fluent update was not installed: " + ex.Message);
            if (!settings.IsDisposed && settings.ShowMessage(
                "The update could not be verified or installed. Open the fork's releases page?",
                "G-Helper Fluent", MessageBoxButtons.YesNo) == DialogResult.Yes) OpenReleases();
        }
    }
}
