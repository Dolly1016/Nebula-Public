using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NebulaInstaller;

public partial class SteamReinstallPage : Page
{
    private readonly SteamReinstall reinstall;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool checking = false;
    private bool closed = false;

    public SteamReinstallPage(SteamReinstall reinstall)
    {
        InitializeComponent();
        this.reinstall = reinstall;
        MovedPathText.Text = "一時退避先: " + reinstall.MovedPath;
        timer.Tick += async (_, _) => await Check();
        Loaded += Start;
    }

    private async void Start(object sender, RoutedEventArgs e)
    {
        Loaded -= Start;
        await Check();
        if (closed) return;
        CallSteam();
        timer.Start();
    }

    private async Task Check()
    {
        if (checking) return;
        checking = true;
        bool completed = await Task.Run(reinstall.IsCompleted);
        checking = false;
        if (closed || !completed) return;
        Close(InstallingPage.Create(reinstall.GameDirectory, reinstall.InstallTo, GamePlatform.Steam, reinstall.SetSteamLaunch, reinstall,
            () => new SteamRestorePage(reinstall, SelectInstallModePage.Create)));
    }

    private void Close(Page next)
    {
        closed = true;
        timer.Stop();
        MainWindow.Instance.OpenPage(next);
    }

    static private void CallSteam()
    {
        try
        {
            SteamReinstall.CallSteam();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Steamを呼び出せませんでした。\n" + ex.Message);
        }
    }

    private void ClickCallSteam(object sender, RoutedEventArgs e) => CallSteam();

    private void ClickCancel(object sender, RoutedEventArgs e)
    {
        if (reinstall.HasStarted)
        {
            MessageBox.Show("Steamによるダウンロードが既に進んでいるため、中止できません。\n完了までお待ちください。");
            return;
        }
        Close(new SteamRestorePage(reinstall, SelectInstallModePage.Create));
    }
}
