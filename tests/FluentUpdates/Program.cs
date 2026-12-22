using GHelper.AutoUpdate;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

int assertions = 0;
void Check(bool value, string description)
{
    if (!value) throw new Exception(description);
    assertions++;
}

const string tag = "v0.294-fluent.10";
const string releases = "https://github.com/MaxTheKiller76/g-helper/releases";
byte[] sample = [1, 7, 42];
string sha = Convert.ToHexString(SHA256.HashData(sample));
string Json(string version = tag, string? url = null, bool draft = false, bool prerelease = false,
    string name = "GHelper.exe", string? hash = null, string state = "uploaded") =>
    JsonSerializer.Serialize(new
    {
        tag_name = version, draft, prerelease, html_url = $"{releases}/tag/{version}",
        assets = new object[]
        {
            new { name = "CHANGELOG.md" },
            new { name, state, browser_download_url = url ?? $"{releases}/download/{version}/{name}",
                digest = "sha256:" + (hash ?? sha), size = sample.Length }
        }
    });
Version installed = new(0, 294, 0, 4);
Check(FluentRelease.LatestApi == "https://api.github.com/repos/MaxTheKiller76/g-helper/releases/latest", "wrong API");
Check(FluentRelease.ReleasesPage == releases, "wrong manual link");
Check(FluentRelease.TagFor(installed) == "v0.294-fluent.4", "tag formatting");
Check(FluentRelease.TagFor(new(0, 294, 2, 1)) == "v0.294.2-fluent.1", "patch tag");
var valid = FluentRelease.Parse(Json())!;
Check(valid.Version > installed && valid.Version == new Version(0,294,0,10), "numeric revision");
Check(FluentRelease.Parse(Json("v0.294-fluent.4"))!.Version == installed, "same");
Check(FluentRelease.Parse(Json("v0.294-fluent.3"))!.Version < installed, "older");
Check(FluentRelease.Parse(Json("v0.295-fluent.1"))!.Version > installed, "base change");
Check(FluentRelease.Parse(Json("v0.294.2-fluent.1"))!.Version > installed, "patch change");
foreach (var bad in new[] { "v0.295", "v0.294.9", "v0.294-fluent.5-beta", "garbage",
    "v0.294-fluent.0", "v0.294-fluent.99999999999999999", "v0.294-fluent.5/other" })
    Check(FluentRelease.Parse(Json(bad)) == null, "unrecognized tag");
Check(FluentRelease.Parse(Json(draft:true)) == null, "draft");
Check(FluentRelease.Parse(Json(prerelease:true)) == null, "prerelease");
Check(FluentRelease.Parse(Json(url:"https://example.org/GHelper.exe")) == null, "wrong owner");
Check(FluentRelease.Parse(Json(url:$"{releases}/download/v0.294-fluent.5/GHelper.exe")) == null, "wrong tag");
Check(FluentRelease.Parse(Json(name:"Other.exe")) == null, "unexpected file");
Check(FluentRelease.Parse(Json(hash:"invalid")) == null, "invalid digest");
Check(FluentRelease.Parse(Json(state:"new")) == null, "incomplete asset");
Check(FluentRelease.Parse(Json(name:"GHelper.zip"))?.Name == "GHelper.zip", "zip fallback");
Check(FluentRelease.Parse("{}") == null, "empty response");
Check(valid.Matches(sample), "valid hash");
Check(!valid.Matches([1, 7, 41]) && !valid.Matches([1, 7]), "mismatch or truncation");
foreach (string entryName in new[] { "GHelper.exe", "folder/GHelper.exe", "Other.exe" })
{
    using var data = new MemoryStream();
    using (var archive = new ZipArchive(data, ZipArchiveMode.Create, leaveOpen:true))
    using (var output = archive.CreateEntry(entryName).Open()) output.Write(sample);
    byte[] zip = data.ToArray();
    var package = valid with { Name = "GHelper.zip", Size = zip.Length, Digest = Convert.ToHexString(SHA256.HashData(zip)) };
    using var mock = new HttpClient(new AssetHandler(zip));
    try
    {
        var result = await package.DownloadAsync(mock);
        Check(entryName == "GHelper.exe" && result.SequenceEqual(sample), "invalid archive accepted");
    }
    catch (InvalidDataException) { Check(entryName != "GHelper.exe", "valid archive rejected"); }
}
Console.WriteLine($"{assertions} offline checks passed.");
int installTest = Array.IndexOf(args, "--test-build");
if (installTest >= 0)
{
    var file = Path.GetFullPath(args[installTest + 1]);
    var candidate = File.ReadAllBytes(file);
    var version = Version.Parse(FileVersionInfo.GetVersionInfo(file).FileVersion!);
    var folder = Directory.CreateTempSubdirectory("Fluent test [copy] ");
    try
    {
        string current = Path.Combine(folder.FullName, "GHelper.exe");
        File.WriteAllBytes(current, sample);
        bool launched = false;
        try { UpdateInstaller.Install(current, candidate, new Version(0,0,0,0), _ => launched = true); }
        catch (InvalidDataException) { }
        Check(!launched && File.ReadAllBytes(current).SequenceEqual(sample), "wrong version replaced app");
        try { UpdateInstaller.Install(current, candidate, version, _ => throw new IOException("test")); }
        catch (IOException e) when (e.Message == "test") { }
        Check(File.ReadAllBytes(current).SequenceEqual(sample), "failed launch must restore the original");
        UpdateInstaller.Install(current, candidate, version, path => launched = path == current);
        Check(launched && File.ReadAllBytes(current).SequenceEqual(candidate), "install");
        Check(File.ReadAllBytes(current + ".previous").SequenceEqual(sample), "backup");
        Check(folder.GetFiles().Length == 2, "staging files left behind");
        Console.WriteLine($"Install, version rejection, backup and rollback passed for {FluentRelease.TagFor(version)}.");
    }
    finally { folder.Delete(recursive: true); }
}
if (args.Contains("--live"))
{
    using var client = FluentRelease.CreateClient();
    var release = await FluentRelease.LatestAsync(client) ?? throw new Exception("No usable release");
    byte[] downloaded = await release.DownloadAsync(client);
    Check(downloaded.Length > 0 && downloaded[0] == 'M' && downloaded[1] == 'Z', "expected a Windows executable");
    Console.WriteLine($"Verified {release.Tag} from the live fork, {release.Name}, {downloaded.Length} bytes.");
}

sealed class AssetHandler(byte[] bytes) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (request.RequestUri?.AbsoluteUri != "https://github.com/MaxTheKiller76/g-helper/releases/download/v0.294-fluent.10/GHelper.zip")
            throw new Exception("Unexpected download destination");
        return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(bytes) });
    }
}
