using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class InstallingPage : Page
{
    private readonly SteamReinstall? reinstall;

    static public void Start(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, Func<Page> prev)
    {
        if (!SteamReinstall.IsRequired(vanillaDirectoryPath))
        {
            MainWindow.Instance.OpenPage(Create(vanillaDirectoryPath, installToDirectoryPath, platform, setSteamLaunch, null, prev));
            return;
        }

        if (SteamReinstall.IsGameRunning())
        {
            MessageBox.Show("Among Usを終了してから、もう一度お試しください。");
            return;
        }
        try
        {
            MainWindow.Instance.OpenPage(new SteamReinstallPage(SteamReinstall.Begin(vanillaDirectoryPath, installToDirectoryPath, setSteamLaunch)));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Among Usを一時退避できませんでした。\nAmong Usのフォルダを開いているアプリがあれば閉じて、もう一度お試しください。\n\n" + ex.Message);
        }
    }

    static public Page Create(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, SteamReinstall? reinstall, Func<Page> prev)
    {
        if (setSteamLaunch && SteamHelper.IsSteamRunning())
            return new SteamShutdownPage(() => new InstallingPage(vanillaDirectoryPath, installToDirectoryPath, platform, true, true, reinstall), prev);
        return new InstallingPage(vanillaDirectoryPath, installToDirectoryPath, platform, setSteamLaunch, false, reinstall);
    }

    private InstallingPage(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, bool steamWasShutDown, SteamReinstall? reinstall)
    {
        InitializeComponent();
        this.reinstall = reinstall;

        _ = Install(vanillaDirectoryPath, installToDirectoryPath, platform, setSteamLaunch, steamWasShutDown);
    }

    private async Task Install(string vanillaDirectoryPath, string installToDirectoryPath, GamePlatform platform, bool setSteamLaunch, bool steamWasShutDown)
    {
        var progress = new Progress<AUInstalling.InstallProgress>(p =>
        {
            PhaseText.Text = p.Phase;
            FileText.Text = p.FileName;
            double rate = p.TotalBytes > 0 ? (double)p.DoneBytes / p.TotalBytes : 0;
            Bar.Value = rate;
            PercentText.Text = $"{rate * 100:0}%  ({p.DoneBytes / 1024 / 1024} / {p.TotalBytes / 1024 / 1024} MB)";
        });

        try
        {
            await AUInstalling.CoInstall(vanillaDirectoryPath, installToDirectoryPath, platform, progress);
        }
        catch
        {
            OpenAfterRestore(() => new FailedPage());
            return;
        }

        string? note = null;
        ulong? steamGameId = setSteamLaunch ? AddSteamShortcut(installToDirectoryPath, out note) : null;

        var finish = new FinishPage(installToDirectoryPath, steamGameId, note);
        OpenAfterRestore(() => steamWasShutDown ? new SteamRestartPage(() => finish) : finish);
    }

    private void OpenAfterRestore(Func<Page> next) =>
        MainWindow.Instance.OpenPage(reinstall != null ? new SteamRestorePage(reinstall, next) : next.Invoke());

    static private ulong? AddSteamShortcut(string installToDirectoryPath, out string? note)
    {
        note = null;
        var config = SteamHelper.GetMostRecentUserConfigDirectory();
        if (config == null)
        {
            note = "Steamの設定が見つからなかったため、Steamのライブラリには追加していません。";
            return null;
        }
        var gameId = SteamShortcuts.AddNoSShortcut(config, installToDirectoryPath);
        if (gameId == null) note = "Steamのライブラリに追加できませんでした。";
        return gameId;
    }
}
