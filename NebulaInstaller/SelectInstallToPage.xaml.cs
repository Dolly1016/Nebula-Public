using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SelectInstallToPage : Page
{
    string vanillaDirectoryPath;
    GamePlatform platform;
    string? recommendedPath;
    public SelectInstallToPage(string vanillaDirectoryPath, GamePlatform platform)
    {
        InitializeComponent();
        this.vanillaDirectoryPath = vanillaDirectoryPath;
        this.platform = platform;

        recommendedPath = AUInstalling.GetModDirectoryPathFromVanilla(vanillaDirectoryPath);
        if (recommendedPath != null)
        {
            RecommendedButton.Content = recommendedPath;
        }
        else
        {
            RecommendedLabel.Visibility = Visibility.Collapsed;
            RecommendedButton.Visibility = Visibility.Collapsed;
        }

        if (SteamReinstall.IsRequired(vanillaDirectoryPath))
        {
            EvacuateText.Text = $"一時退避: {vanillaDirectoryPath}\n※SteamでAmong Usを再ダウンロードし、インストール後に元に戻します。";
            EvacuateText.Visibility = Visibility.Visible;
        }

        if (platform == GamePlatform.Steam && SteamHelper.GetMostRecentLocalConfigPath() != null) SteamLaunchPanel.Visibility = Visibility.Visible;
    }

    private bool SetSteamLaunch => SteamLaunchPanel.Visibility == Visibility.Visible && SteamLaunchCheckBox.IsChecked == true;

    private void StartInstall(string? installTo)
    {
        if (installTo == null)
        {
            MainWindow.Instance.OpenPage(new FailedPage());
            return;
        }

        InstallingPage.Start(vanillaDirectoryPath, installTo, platform, SetSteamLaunch, () => new SelectInstallToPage(vanillaDirectoryPath, platform));
    }

    private void ClickInstall(object sender, RoutedEventArgs e) => StartInstall(recommendedPath);

    private void ClickCustom(object sender, RoutedEventArgs e)
    {
        var installTo = AUInstalling.GetCopyToDirectoryPath();
        if (installTo != null) StartInstall(installTo);
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new SelectPlatformPage(vanillaDirectoryPath));
    }
}
