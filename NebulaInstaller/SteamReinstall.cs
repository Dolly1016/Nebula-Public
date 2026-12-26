using Microsoft.Win32;
using System.Diagnostics;
using System.IO;

namespace NebulaInstaller;

//Mod入りのSteam版を一時退避し、Steamが入れ直したものをコピー元にする
public record SteamReinstall(string GameDirectory, string MovedPath, string InstallTo, bool SetSteamLaunch, bool Restoring = false)
{
    private const string StateKey = @"Software\NebulaInstaller";
    private const long RequiredSpace = 4L << 30;

    static private string Normalize(string path) => Path.GetFullPath(path).TrimEnd('\\');

    static public bool IsRequired(string directory) =>
        !AUInstalling.IsVanillaAmongUsDirectory(directory) &&
        SteamHelper.FindAmongUsDirectory() is { } steam && string.Equals(Normalize(steam), Normalize(directory), StringComparison.OrdinalIgnoreCase);

    static public bool IsGameRunning()
    {
        var processes = Process.GetProcessesByName("Among Us");
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    static public SteamReinstall Begin(string directory, string installTo, bool setSteamLaunch)
    {
        directory = Normalize(directory);
        installTo = Normalize(installTo);
        if ((installTo + "\\").StartsWith(directory + "\\", StringComparison.OrdinalIgnoreCase))
            throw new IOException("一時退避するAmong Usの中にはインストールできません。");
        if (new DriveInfo(Path.GetPathRoot(directory)!).AvailableFreeSpace < RequiredSpace)
            throw new IOException("空き容量が足りません。4 GB以上の空きが必要です。");

        string moved = directory + " (backup)";
        for (int i = 2; Path.Exists(moved); i++) moved = $"{directory} (backup {i})";

        ClearState();
        using (var key = Registry.CurrentUser.CreateSubKey(StateKey))
        {
            key.SetValue(nameof(GameDirectory), directory);
            key.SetValue(nameof(MovedPath), moved);
            key.SetValue(nameof(InstallTo), installTo);
            key.SetValue(nameof(SetSteamLaunch), setSteamLaunch ? 1 : 0);
        }
        try
        {
            Directory.Move(directory, moved);
        }
        catch
        {
            ClearState();
            throw;
        }
        return new(directory, moved, installTo, setSteamLaunch);
    }

    static public SteamReinstall? FindPending()
    {
        using var key = Registry.CurrentUser.OpenSubKey(StateKey);
        if (key?.GetValue(nameof(GameDirectory)) is not string directory || key.GetValue(nameof(MovedPath)) is not string moved || key.GetValue(nameof(InstallTo)) is not string installTo) return null;
        if (!Directory.Exists(moved)) return null;
        return new(directory, moved, installTo, key.GetValue(nameof(SetSteamLaunch)) is 1, key.GetValue(nameof(Restoring)) is 1);
    }

    static private void ClearState() => Registry.CurrentUser.DeleteSubKeyTree(StateKey, false);

    //無いファイルが入れ直される
    static public void CallSteam() =>
        Process.Start(new ProcessStartInfo("steam://validate/" + SteamHelper.AmongUsAppId) { UseShellExecute = true })?.Dispose();

    public bool HasStarted => Directory.Exists(GameDirectory) && Directory.EnumerateFileSystemEntries(GameDirectory).Any();

    public bool IsCompleted()
    {
        try
        {
            if (!File.Exists(Path.Combine(GameDirectory, "Among Us.exe")) || !AUInstalling.IsVanillaAmongUsDirectory(GameDirectory)) return false;

            var manifestPath = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(GameDirectory))!, "appmanifest_" + SteamHelper.AmongUsAppId + ".acf");
            using var stream = new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var manifest = new VdfDocument(reader.ReadToEnd());
            if (manifest.FindValue("AppState/StateFlags")?.Text != "4") return false;
            if (!long.TryParse(manifest.FindValue("AppState/SizeOnDisk")?.Text, out var size) || size <= 0) return false;
            return new DirectoryInfo(GameDirectory).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) >= size;
        }
        catch
        {
            return false;
        }
    }

    public void Restore()
    {
        if (!Directory.Exists(MovedPath)) throw new IOException("一時退避したフォルダが見つかりません。");
        if (!AUInstalling.IsVanillaAmongUsDirectory(GameDirectory)) throw new IOException("Steamが入れ直したAmong UsにModが入っているため、削除しませんでした。");

        using (var key = Registry.CurrentUser.OpenSubKey(StateKey, true)) key?.SetValue(nameof(Restoring), 1);
        Retry(() =>
        {
            if (Directory.Exists(GameDirectory)) Directory.Delete(GameDirectory, true);
        });
        Retry(() => Directory.Move(MovedPath, GameDirectory));
        ClearState();
    }

    static private void Retry(Action action)
    {
        for (int i = 0; ; i++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception e) when (i < 20 && e is (IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(500);
            }
        }
    }
}
