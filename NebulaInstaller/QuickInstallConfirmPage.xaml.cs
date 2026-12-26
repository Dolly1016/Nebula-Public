using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class QuickInstallConfirmPage : Page
{
    private readonly string vanillaDirectoryPath;
    private readonly string installToDirectoryPath;
    private readonly bool setSteamLaunch;
    private readonly Page prev;

    public QuickInstallConfirmPage(string vanillaDirectoryPath, string installToDirectoryPath, Page prev)
    {
        InitializeComponent();
        this.vanillaDirectoryPath = vanillaDirectoryPath;
        this.installToDirectoryPath = installToDirectoryPath;
        this.prev = prev;

        VanillaPathText.Text = vanillaDirectoryPath;
        InstallToPathText.Text = installToDirectoryPath;
        if (SteamReinstall.IsRequired(vanillaDirectoryPath))
        {
            VanillaLabel.Text = "一時退避";
            VanillaPathText.Text += "\n※SteamでAmong Usを再ダウンロードし、インストール後に元に戻します。";
        }

        setSteamLaunch = SteamHelper.GetMostRecentLocalConfigPath() != null;
        if (!setSteamLaunch)
        {
            SteamLabel.Visibility = Visibility.Collapsed;
            SteamText.Visibility = Visibility.Collapsed;
        }
    }

    private void ClickInstall(object sender, RoutedEventArgs e)
    {
        InstallingPage.Start(vanillaDirectoryPath, installToDirectoryPath, GamePlatform.Steam, setSteamLaunch, () => this);
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(prev);
    }
}
