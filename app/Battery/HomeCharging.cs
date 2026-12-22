using GHelper.Helpers;
using System.Text.Json;

namespace GHelper.Battery;

// Keep network names out of the roaming G-Helper config, its machine-wide
// startup copy, and the log. Only the last applied limit belongs there.
internal static class HomeCharging
{
    private sealed record Options(bool Enabled, string[] Profiles);
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GHelper", "home-wifi.json");
    private static readonly System.Windows.Forms.Timer Timer = new();
    private static Options options = new(false, []);
    private static HomeChargePolicy? policy;
    private static bool reading, failed;
    private static int? applied;
    private static int generation;
    internal static bool Enabled => policy != null;

    internal static void Start()
    {
        Timer.Tick += Poll;
        try
        {
            if (File.Exists(FilePath))
            {
                var saved = JsonSerializer.Deserialize<Options>(File.ReadAllText(FilePath));
                if (saved?.Profiles != null && saved.Profiles.All(p => !string.IsNullOrWhiteSpace(p)))
                    Configure(saved);
            }
        }
        catch (Exception ex) { Logger.WriteLine($"Home charging settings unavailable ({ex.GetType().Name})"); }
    }

    internal static void Edit()
    {
        using var dialog = new HomeWifiDialog(options.Profiles, options.Enabled);
        if (dialog.ShowDialog() != DialogResult.OK) return;
        var next = new Options(dialog.Automatic, dialog.Profiles);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(next, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(FilePath + ".tmp", FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not save your home networks. " + ex.Message, "Home Wi-Fi charging",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Configure(next);
    }

    private static void Configure(Options next)
    {
        Suspend();
        options = next;
        policy = next.Enabled && next.Profiles.Length > 0 ? new HomeChargePolicy(next.Profiles) : null;
        failed = false;
        if (Enabled) RefreshSoon();
        int previous = AppConfig.Get("charge_limit", 100);
        Program.settingsForm.VisualiseBattery(previous is >= 40 and <= 100 ? previous : 100);
    }

    internal static void Suspend()
    {
        generation++;
        Timer.Stop();
        applied = null;
    }

    // Called on the WinForms thread. Let Wi-Fi settle after boot and resume.
    internal static void RefreshSoon()
    {
        if (policy == null) return;
        Suspend();
        policy.ResetGracePeriod();
        Timer.Interval = 1500;
        Timer.Start();
    }

    private static async void Poll(object? sender, EventArgs e)
    {
        if (reading || policy == null) return;
        Timer.Interval = 15_000;
        reading = true;
        int started = generation;
        try
        {
            // The normal sensor loop can be paused while the dashboard is hidden.
            if (BatteryControl.chargeFull)
            {
                if (SystemInformation.PowerStatus.BatteryLifePercent == 1f)
                    BatteryControl.UnSetBatteryLimitFull();
                return;
            }
            var network = await Task.Run(WifiProfile.ReadConnectedName);
            if (started != generation || policy == null || Program.settingsForm.IsDisposed) return;

            var limit = policy.Observe(network, Environment.TickCount64);
            if (limit == null || BatteryControl.chargeFull) return;
            if (!failed && applied == limit && AppConfig.Get("charge_limit") == limit) return;
            if (!BatteryControl.SetBatteryChargeLimit(limit.Value))
            {
                applied = null; // Retry a rejected firmware request at the next poll.
                return;
            }
            applied = limit;
            failed = false;
            Program.settingsForm.VisualiseBatteryTitle(limit.Value);
            Logger.WriteLine($"Home Wi-Fi charging applied {limit}%");
        }
        catch (Exception ex)
        {
            if (!failed && started == generation)
            {
                failed = true;
                Logger.WriteLine($"Home charging unavailable ({ex.GetType().Name}), retaining previous limit");
            }
        }
        finally { reading = false; }
    }

    internal static string Title(int limit) => BatteryControl.chargeFull ? "Full once · 100%" :
        applied == null ? $"Wi-Fi limit · {limit}%" : $"{(limit == 80 ? "Home" : "Away")} · {limit}%";

    internal static void Stop()
    {
        generation++;
        Timer.Dispose();
    }
}
