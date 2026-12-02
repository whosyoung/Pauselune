using System;
using System.IO;
using System.Reflection;
using System.Windows;
using Pauselune;
using Forms = System.Windows.Forms;

internal static class TrayTests
{
    [STAThread]
    public static int Main()
    {
        string state = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", "qa", "tray-state-" + Guid.NewGuid().ToString("N"));
        try
        {
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            using (var app = new PauseluneApp(new Store(state), false))
            {
                var tray = (Forms.NotifyIcon)typeof(PauseluneApp).GetField("tray", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app);
                if (!tray.Visible || tray.Icon == null || tray.Text != "" || app.Panel.Window.IsVisible || app.Panel.Window.ShowInTaskbar)
                    throw new Exception("Tray startup contract failed.");
                Console.WriteLine("PASS: real tray icon exists, no startup window, no taskbar entry, no hover text");
                MethodInfo mouseUp = typeof(Forms.NotifyIcon).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic);
                mouseUp.Invoke(tray, new object[] { new Forms.MouseEventArgs(Forms.MouseButtons.Left, 1, 0, 0, 0) });
                if (app.Panel.Window.IsVisible) throw new Exception("Left click should not open a window.");
                Console.WriteLine("PASS: left click does not open a window");
                app.Panel.Window.Opacity = 0;
                mouseUp.Invoke(tray, new object[] { new Forms.MouseEventArgs(Forms.MouseButtons.Right, 1, 0, 0, 0) });
                if (!app.Panel.Window.IsVisible || app.Panel.Window.ShowInTaskbar) throw new Exception("Right click failed to open the panel.");
                mouseUp.Invoke(tray, new object[] { new Forms.MouseEventArgs(Forms.MouseButtons.Right, 1, 0, 0, 0) });
                if (app.Panel.Window.IsVisible) throw new Exception("Right click failed to close the panel.");
                Console.WriteLine("PASS: right click opens and closes the real interactive panel");
                foreach (IconStyle style in Enum.GetValues(typeof(IconStyle)))
                { app.Settings.IconStyle = style; app.RefreshIcon(true); if (tray.Icon == null) throw new Exception("Missing icon."); }
                Console.WriteLine("PASS: all generated icon styles can be assigned to the system tray");
                app.Panel.SmokeTest(Path.Combine(state, "ui.txt"));
                Console.WriteLine("PASS: interactive buttons and persistence in the real application");
                IntegrationTests.Run(Path.Combine(state, "integration"));
                app.ExitAsync().GetAwaiter().GetResult();
                if (!File.Exists(Path.Combine(state, "settings.json"))) throw new Exception("Exit did not save state.");
                Console.WriteLine("PASS: normal exit saves state without opening a dialog");
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
