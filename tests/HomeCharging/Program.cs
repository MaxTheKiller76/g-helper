using GHelper.Battery;
using System.Text.Json;

var policy = new HomeChargePolicy(["Home", "Home 5GHz", "Backup Wi-Fi"]);
int assertions = 0;
void Expect(int? expected, string? name, long time)
{
    int? actual = policy.Observe(name, time);
    if (expected != actual) throw new Exception($"At {time} expected {expected}, received {actual}");
    assertions++;
}

Expect(null, null, 0);                  // Starting before Wi-Fi
Expect(80, "Home", 500);
Expect(null, null, 1_000);
Expect(null, " ", 45_999);
Expect(80, "Home 5ghz", 46_000);       // Roaming
Expect(80, " BACKUP WI-FI ", 50_000);
Expect(100, "Home guest", 60_000);     // No substring matches
Expect(100, "Campus", 65_000);
Expect(80, "Home", 70_000);
Expect(null, null, 80_000);
policy.ResetGracePeriod();              // Time asleep does not count
Expect(null, null, 400_000);
Expect(null, null, 444_999);
Expect(100, null, 445_000);
Expect(80, "Home", 450_000);
Console.WriteLine($"{assertions} policy checks passed.");

if (args.Contains("--check-home"))
{
    var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GHelper", "home-wifi.json");
    using var json = JsonDocument.Parse(File.ReadAllText(file));
    var profiles = json.RootElement.GetProperty("Profiles").Deserialize<string[]>()!;
    if (!json.RootElement.GetProperty("Enabled").GetBoolean() || profiles.Length == 0)
        throw new Exception("No active home networks.");
    policy = new HomeChargePolicy(profiles);
    foreach (var profile in profiles) Expect(80, profile.ToUpperInvariant(), 0);
    Expect(100, Guid.NewGuid().ToString(), 0);
    Expect(80, await Task.Run(WifiProfile.ReadConnectedName), 0);
    Console.WriteLine($"Verified all {profiles.Length} saved names, an unknown network and the live home connection.");
}
