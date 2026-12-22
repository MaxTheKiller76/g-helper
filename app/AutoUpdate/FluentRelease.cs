using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GHelper.AutoUpdate;

internal sealed record FluentRelease(string Tag, Version Version, string Name, int Size, string Digest)
{
    private const string Repository = "MaxTheKiller76/g-helper";
    internal const string ReleasesPage = "https://github.com/" + Repository + "/releases";
    internal const string LatestApi = "https://api.github.com/repos/" + Repository + "/releases/latest";
    private const int MaxSize = 64 * 1024 * 1024;

    // The fourth assembly version component is the fork revision, independent of the upstream patch.
    internal static string TagFor(Version version) =>
        $"v{version.ToString(version.Build > 0 ? 3 : 2)}-fluent.{version.Revision}";

    internal static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = MaxSize };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("G-Helper-Fluent");
        return client;
    }

    internal static async Task<FluentRelease?> LatestAsync(HttpClient client) =>
        Parse(await client.GetStringAsync(LatestApi).ConfigureAwait(false));

    internal static FluentRelease? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
            !root.TryGetProperty("prerelease", out var pre) || pre.ValueKind != JsonValueKind.False ||
            !root.TryGetProperty("tag_name", out var t) || t.ValueKind != JsonValueKind.String ||
            !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return null;

        var tag = t.GetString()!;
        var match = Regex.Match(tag, @"\Av([0-9]{1,5}\.[0-9]{1,5}(?:\.[0-9]{1,5})?)-fluent\.([1-9][0-9]{0,4})\z");
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var upstream) ||
            !ushort.TryParse(match.Groups[2].Value, out var revision) ||
            upstream.Major > 65534 || upstream.Minor > 65534 || upstream.Build > 65534 || revision > 65534)
            return null;

        var version = new Version(upstream.Major, upstream.Minor, Math.Max(0, upstream.Build), revision);
        if (!root.TryGetProperty("html_url", out var page) || page.GetString() != $"{ReleasesPage}/tag/{tag}")
            return null;

        // Only accept complete, digest-bearing assets from this exact tag. Never pick an arbitrary attachment.
        foreach (var name in new[] { "GHelper.exe", "GHelper.zip" })
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.ValueKind != JsonValueKind.Object ||
                !asset.TryGetProperty("name", out var n) || n.GetString() != name ||
                !asset.TryGetProperty("state", out var state) || state.GetString() != "uploaded" ||
                !asset.TryGetProperty("browser_download_url", out var url) ||
                url.GetString() != $"{ReleasesPage}/download/{tag}/{name}" ||
                !asset.TryGetProperty("size", out var size) || !size.TryGetInt32(out int bytes) ||
                bytes is <= 0 or > MaxSize || !asset.TryGetProperty("digest", out var digest) ||
                digest.GetString() is not string hash || !Regex.IsMatch(hash, @"\Asha256:[0-9a-fA-F]{64}\z"))
                continue;

            return new FluentRelease(tag, version, name, bytes, hash[7..]);
        }
        return null;
    }

    internal bool Matches(byte[] bytes) => bytes.Length == Size &&
        Convert.ToHexString(SHA256.HashData(bytes)).Equals(Digest, StringComparison.OrdinalIgnoreCase);

    internal async Task<byte[]> DownloadAsync(HttpClient client)
    {
        byte[] bytes = await client.GetByteArrayAsync($"{ReleasesPage}/download/{Tag}/{Name}").ConfigureAwait(false);
        if (!Matches(bytes)) throw new InvalidDataException("Release checksum or size did not match GitHub.");
        if (Name == "GHelper.exe") return bytes;

        using var archive = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
        if (archive.Entries.Count != 1 || archive.Entries[0].FullName != "GHelper.exe" ||
            archive.Entries[0].Length is <= 0 or > MaxSize)
            throw new InvalidDataException("Expected a single GHelper.exe in the download.");
        using var stream = archive.Entries[0].Open();
        byte[] exe = new byte[archive.Entries[0].Length];
        stream.ReadExactly(exe);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected file size.");
        return exe;
    }
}
