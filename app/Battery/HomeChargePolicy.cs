namespace GHelper.Battery;

// The absence of Wi-Fi is an away signal only after a short roaming window.
// A failed Windows query is not an observation and must not switch the limit.
internal sealed class HomeChargePolicy(IEnumerable<string> profiles)
{
    private readonly HashSet<string> home = new(profiles.Select(p => p.Trim()), StringComparer.OrdinalIgnoreCase);
    private long? disconnectedAt;

    internal int? Observe(string? network, long milliseconds)
    {
        if (string.IsNullOrWhiteSpace(network))
        {
            disconnectedAt ??= milliseconds;
            return milliseconds - disconnectedAt.Value >= 45_000 ? 100 : null;
        }

        disconnectedAt = null;
        return home.Contains(network.Trim()) ? 80 : 100;
    }

    internal void ResetGracePeriod() => disconnectedAt = null;
}
