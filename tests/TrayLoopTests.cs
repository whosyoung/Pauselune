using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using Pauselune;
using Forms = System.Windows.Forms;

internal static class TrayLoopTests
{
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);
    private static void ClickTrack(Window window, Slider slider, double fraction)
    {
        if (!slider.IsEnabled || !slider.IsMoveToPointEnabled) throw new Exception("Slider point clicking is not enabled.");
        window.UpdateLayout(); slider.ApplyTemplate();
        var track = (Track)slider.Template.FindName("PART_Track", slider);
        double x = track.Thumb.ActualWidth / 2 + fraction * (track.ActualWidth - track.Thumb.ActualWidth);
        // Exercise the WPF track geometry and the app's release/commit event;
        // no global mouse input is injected into the user's desktop.
        slider.Value = track.ValueFromPoint(new Point(x, track.ActualHeight / 2));
        slider.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left) {
            RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent
        });
    }
    private static string log;
    private static int failure;
    private static void Fail(Exception error)
    {
        failure = 1; File.AppendAllText(log, error + Environment.NewLine);
        Application.Current.Dispatcher.BeginInvoke(new Action(delegate { Application.Current.Shutdown(1); }));
    }
    [STAThread]
    public static int Main()
    {
        string state = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", "qa", "tray-loop-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(state); log = Path.Combine(state, "events.txt");
        Console.WriteLine("Loop event log: " + log);
        Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.CatchException);
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Forms.Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e) { Fail(e.Exception); };
        application.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; Fail(e.Exception); };
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e) { File.AppendAllText(log, e.ExceptionObject.ToString()); };
        var store = new Store(state); var settings = new Settings { DeviceId = "desktop", ClientId = new string('a', 32), LastPlaylistId = "0000000000000000000001" };
        settings.Playlists.Clear(); settings.Playlists.Add(new Playlist { Id = settings.LastPlaylistId, Name = "Test", TrackUri = "spotify:track:old", PositionMs = 63000, DurationMs = 240000 });
        store.Save(settings); store.SaveTokens(new Tokens { AccessToken = "fake", RefreshToken = "fake", ExpiresUtc = DateTime.UtcNow.AddHours(1) });
        try
        {
            using (var app = new PauseluneApp(store, false, new HttpClient(new IntegrationTests.Fixture { Latency = 60 })))
            {
                var tray = (Forms.NotifyIcon)typeof(PauseluneApp).GetField("tray", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(app);
                var native = (Forms.NativeWindow)typeof(Forms.NotifyIcon).GetField("window", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tray);
                app.Panel.Window.Opacity = 0;
                int step = 0;
                var ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                ticks.Tick += delegate {
                    try
                    {
                        step++;
                        if (step == 1 || step == 6 || step == 8) PostMessage(native.Handle, 0x800, IntPtr.Zero, new IntPtr(0x205));
                        if (step == 2 || step == 7)
                        {
                            if (!app.Panel.Window.IsVisible) throw new Exception("Real tray message did not open the panel at step " + step);
                            File.AppendAllText(log, "PASS: tray message opens panel; Busy=" + app.Busy + "; Playback=" + (app.Playback != null) + Environment.NewLine);
                            app.Panel.Window.Hide();
                        }
                        if (step == 9)
                        {
                            if (!app.Panel.Window.IsVisible) throw new Exception("Repeated real tray message did not reopen the panel.");
                            app.Panel.Navigate("music");
                        }
                        if (step == 21)
                        {
                            var slider = (Slider)app.Panel.Window.FindName("VolumeSlider");
                            ClickTrack(app.Panel.Window, slider, .25);
                        }
                        if (step == 22)
                        {
                            var slider = (Slider)app.Panel.Window.FindName("VolumeSlider");
                            if (Math.Abs(slider.Value - 25) > 2) throw new Exception("Clicking volume track did not jump to 25 percent: " + slider.Value);
                            File.AppendAllText(log, "PASS: simulated track click jumps directly to a volume position" + Environment.NewLine);
                        }
                        if (step == 26)
                        {
                            if (Math.Abs(app.Settings.Volume - 25) > 2) throw new Exception("Point-click volume did not reach the controller.");
                            var slider = (Slider)app.Panel.Window.FindName("SeekSlider");
                            ClickTrack(app.Panel.Window, slider, .75);
                        }
                        if (step == 27)
                        {
                            var slider = (Slider)app.Panel.Window.FindName("SeekSlider");
                            if (Math.Abs(slider.Value - 180000) > 2500) throw new Exception("Clicking song track did not jump to three minutes: " + slider.Value);
                            File.AppendAllText(log, "PASS: simulated track click jumps directly to a song position" + Environment.NewLine);
                        }
                        if (step == 32)
                        {
                            if (app.Playback.CurrentPositionMs < 175000) throw new Exception("Point-click seek did not commit or bounced back.");
                            File.AppendAllText(log, "PASS: clicked song position commits and remains visible after an opaque control acknowledgement" + Environment.NewLine);
                            ticks.Stop(); application.Shutdown();
                        }
                    }
                    catch (Exception e) { ticks.Stop(); Fail(e); }
                };
                ticks.Start(); application.Run();
            }
        }
        catch (Exception e) { failure = 1; File.AppendAllText(log, e.ToString()); }
        Console.WriteLine(File.ReadAllText(log)); return failure;
    }
}
