using System.Diagnostics;

namespace GHelper.AutoUpdate;

internal static class UpdateInstaller
{
    // Rename the running image on the same volume. Never extract into the app directory
    // or construct a shell command from a release URL or a user-selected path.
    internal static void Install(string current, byte[] bytes, Version expected, Action<string> launch)
    {
        var staged = current + "." + Guid.NewGuid().ToString("N") + ".new.exe";
        var backup = current + ".previous";
        try
        {
            using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            var info = FileVersionInfo.GetVersionInfo(staged);
            var actual = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
            if (actual != expected || info.ProductName != "GHelper")
                throw new InvalidDataException("Downloaded executable does not match the advertised G-Helper version.");

            File.Move(current, backup, overwrite: true);
            try
            {
                File.Move(staged, current);
                launch(current);
            }
            catch
            {
                File.Move(backup, current, overwrite: true);
                throw;
            }
        }
        finally { if (File.Exists(staged)) File.Delete(staged); }
    }
}
