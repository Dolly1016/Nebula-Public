using System.Windows;
using System.Windows.Controls;

namespace NebulaInstaller;

public partial class SteamRestorePage : Page
{
    private readonly SteamReinstall reinstall;
    private readonly Func<Page> next;

    public SteamRestorePage(SteamReinstall reinstall, Func<Page> next)
    {
        InitializeComponent();
        this.reinstall = reinstall;
        this.next = next;
        Loaded += Start;
    }

    private async void Start(object sender, RoutedEventArgs e)
    {
        Loaded -= Start;
        await Restore();
    }

    private async Task Restore()
    {
        MessageText.Text = "一時退避したAmong Usを元に戻しています。しばらくお待ちください...";
        Bar.Visibility = Visibility.Visible;
        RetryButton.Visibility = Visibility.Collapsed;
        try
        {
            await Task.Run(reinstall.Restore);
        }
        catch (Exception ex)
        {
            MessageText.Text = "一時退避したAmong Usを元に戻せませんでした。\nAmong Usのフォルダを開いているアプリがあれば閉じて、もう一度お試しください。\n\n" +
                $"一時退避先: {reinstall.MovedPath}\n\n{ex.Message}";
            Bar.Visibility = Visibility.Collapsed;
            RetryButton.Visibility = Visibility.Visible;
            return;
        }
        MainWindow.Instance.OpenPage(next.Invoke());
    }

    private async void ClickRetry(object sender, RoutedEventArgs e) => await Restore();
}
