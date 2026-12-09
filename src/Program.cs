using System;
using System.Threading;
using System.Windows;

namespace VpnStar
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "VPNSTAR-Smart-Windows-App-single-instance", out created))
            {
                if (!created)
                {
                    MessageBox.Show(Str.Get("already_running"), "VPN STAR");
                    return;
                }

                AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
                {
                    try { Log.D("Unexpected error: " + e.ExceptionObject); } catch (Exception) { }
                    try { KillSwitch.Remove(); } catch (Exception) { }
                    try { HostsPin.Unpin(); } catch (Exception) { }
                };

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.DispatcherUnhandledException += delegate (object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    Log.D("Unexpected error: " + e.Exception.Message);
                    e.Handled = true;
                };
                MainWindow win = new MainWindow();
                win.Show();
                app.Run();
            }
        }
    }
}
