using System.Configuration;
using System.Data;
using System.Windows;

namespace NebulaInstaller
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private Mutex? mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            mutex = new Mutex(true, @"Local\NebulaInstaller", out bool created);
            if (!created)
            {
                MessageBox.Show("インストーラーは既に開いています。");
                Environment.Exit(0);
            }
            base.OnStartup(e);
        }
    }

}
