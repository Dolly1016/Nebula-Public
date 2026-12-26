using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SelectVanillaPage : Page
{
    public SelectVanillaPage()
    {
        InitializeComponent();

        var found = AUInstalling.FindAmongUs().ToArray();
        var candidates = found.Where(c => c.platform == GamePlatform.Steam || AUInstalling.IsVanillaAmongUsDirectory(c.path)).ToArray();
        if (candidates.Length < found.Length)
        {
            ModdedNoteText.Text = "※ Epic Gamesのゲームディレクトリで、他のModが導入されたAmong Usが見つかりました。";
            ModdedNoteText.Visibility = Visibility.Visible;
        }
        if (candidates.Length > 0)
        {
            GuideText.Text = "Nebula on the Shipの導入に使用するAmong Usを選択してください。";
            foreach (var (path, platform) in candidates)
            {
                var button = new Button
                {
                    Content = $"[{platform}]  {path}" + (AUInstalling.IsVanillaAmongUsDirectory(path) ? "" : "（一時退避）"),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Height = 30,
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 0, 6),
                };
                button.Click += (_, _) => MainWindow.Instance.OpenPage(new SelectInstallToPage(path, platform));
                CandidatesPanel.Children.Add(button);
            }
            DetectedPanel.Visibility = Visibility.Visible;
            SelectButton.Visibility = Visibility.Collapsed;
        }
    }

    private void ClickNext(object sender, RoutedEventArgs e)
    {
        string? path = AUInstalling.GetAmongUsDirectoryPath();

        if (path == null)
        {
            if (DetectedPanel.Visibility != Visibility.Visible) Application.Current.Shutdown();
            return;
        }

        if (!AUInstalling.IsVanillaAmongUsDirectory(path!))
            MainWindow.Instance.OpenPage(new SelectVanillaPageAgain());
        else
            MainWindow.Instance.OpenPage(new SelectPlatformPage(path!));
    }

    private void ClickPrev(object sender, RoutedEventArgs e)
    {
        MainWindow.Instance.OpenPage(new StartPage());
    }
}
