using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SelectInstallModePage : Page
{
    private readonly string vanillaDirectoryPath;
    private readonly string installToDirectoryPath;

    private SelectInstallModePage(string vanillaDirectoryPath, string installToDirectoryPath)
    {
        InitializeComponent();
        this.vanillaDirectoryPath = vanillaDirectoryPath;
        this.installToDirectoryPath = installToDirectoryPath;
    }

    //クイックインストールが可能ならインストール方法の選択画面を、そうでなければ従来の選択画面を返します。
    static public Page Create()
    {
        var steam = SteamHelper.FindAmongUsDirectory();
        if (steam != null && (AUInstalling.IsVanillaAmongUsDirectory(steam) || AUInstalling.FindEpicAmongUsDirectory() is not { } epic || !AUInstalling.IsVanillaAmongUsDirectory(epic)))
        {
            var installTo = AUInstalling.GetModDirectoryPathFromVanilla(steam);
            if (installTo != null) return new SelectInstallModePage(steam, installTo);
        }
        return new SelectVanillaPage();
    }

    private void ClickQuick(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new QuickInstallConfirmPage(vanillaDirectoryPath, installToDirectoryPath, this));
    }

    private void ClickCustom(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new SelectVanillaPage());
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new StartPage());
    }
}
