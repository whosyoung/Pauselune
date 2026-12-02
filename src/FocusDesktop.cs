using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Rect = System.Drawing.Rectangle;

namespace Pauselune
{
    internal sealed class FocusDesktop : IDisposable
    {
        private readonly Settings settings;
        private readonly Action showPanel;
        private readonly List<Window> wallpapers = new List<Window>();
        private readonly Dictionary<IntPtr, Strip> taskbars = new Dictionary<IntPtr, Strip>();
        private readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
        private Window indicator;
        private Image indicatorIcon;
        private TextBlock indicatorTime;
        private Button indicatorButton;
        private IntPtr foreground;
        private string screenLayout;
        private int indicatorSecond = -1;
        private Phase indicatorPhase;

        public FocusDesktop(Settings settings, Action showPanel)
        {
            this.settings = settings;
            this.showPanel = showPanel;
        }

        public void Update(Pomodoro timer, bool entering, bool refresh)
        {
            if (!timer.Running) { Hide(); return; }
            if (entering && settings.MinimizeOnStart) MinimizeApplications();
            IntPtr active = GetForegroundWindow();
            if (timer.Phase == Phase.Work && active != IntPtr.Zero && settings.BlockedApps.Count != 0)
                MinimizeIfBlocked(active);
            if (!settings.FocusDesktop) { Hide(); return; }

            var screens = Forms.Screen.AllScreens;
            string layout = String.Join(";", screens.Select(s => s.DeviceName + s.Bounds.ToString() + s.Primary));
            if (indicator == null || layout != screenLayout)
            {
                Hide();
                screenLayout = layout;
                LoadWallpapers(screens);
                foreach (var screen in screens)
                {
                    var window = Surface(brushes[screen.DeviceName], false);
                    Place(window, screen.Bounds, IntPtr.Zero, true);
                    wallpapers.Add(window);
                }
                CreateIndicator();
                refresh = true;
            }

            if (active != foreground && ShellDesktop(active))
                foreach (var window in wallpapers) RaiseWallpaper(window);
            foreground = active;
            CoverTaskbars(screens);
            UpdateIndicator(timer, refresh);
        }

        private void LoadWallpapers(Forms.Screen[] screens)
        {
            IDesktopWallpaper service = null;
            try
            {
                service = (IDesktopWallpaper)Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
                var paths = new Dictionary<Rect, string>();
                for (uint i = 0; i < service.GetMonitorDevicePathCount(); i++)
                {
                    string monitor = service.GetMonitorDevicePathAt(i);
                    paths[service.GetMonitorRECT(monitor).Rectangle] = service.GetWallpaper(monitor);
                }
                uint rgb = service.GetBackgroundColor();
                var background = new SolidColorBrush(Color.FromRgb((byte)rgb, (byte)(rgb >> 8), (byte)(rgb >> 16)));
                int position = service.GetPosition();
                foreach (var screen in screens)
                {
                    string path;
                    if (!paths.TryGetValue(screen.Bounds, out path)) path = service.GetWallpaper(null);
                    brushes[screen.DeviceName] = WallpaperBrush(path, position) ?? background;
                }
            }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidCastException) { }
            finally { if (service != null) Marshal.ReleaseComObject(service); }

            if (brushes.Count == screens.Length) return;
            Brush fallback = LoadWallpaperFallback() ?? new SolidColorBrush(Color.FromRgb(20, 35, 39));
            foreach (var screen in screens)
                if (!brushes.ContainsKey(screen.DeviceName)) brushes[screen.DeviceName] = fallback;
        }

        private static Brush LoadWallpaperFallback()
        {
            string themes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Windows", "Themes");
            Brush current = WallpaperBrush(Path.Combine(themes, "TranscodedWallpaper"), 4);
            if (current != null) return current;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                    return key == null ? null : WallpaperBrush(key.GetValue("Wallpaper") as string, 4);
            }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }

        private static Brush WallpaperBrush(string path, int position)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    var image = new BitmapImage();
                    image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream; image.EndInit(); image.Freeze();
                    var brush = new ImageBrush(image);
                    switch (position)
                    {
                        case 0: brush.Stretch = Stretch.None; break;
                        case 1:
                            brush.ViewportUnits = BrushMappingMode.Absolute;
                            brush.Viewport = new System.Windows.Rect(0, 0, image.Width, image.Height);
                            brush.TileMode = TileMode.Tile;
                            break;
                        case 2: brush.Stretch = Stretch.Fill; break;
                        case 3: brush.Stretch = Stretch.Uniform; break;
                        default: brush.Stretch = Stretch.UniformToFill; break;
                    }
                    return brush;
                }
            }
            catch (IOException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (FileFormatException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static Window Surface(Brush background, bool topmost)
        {
            return new Window {
                Title = L.Brand, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false, Topmost = topmost,
                Background = background, Width = 1, Height = 1
            };
        }

        private void CreateIndicator()
        {
            indicator = new Window {
                Title = L.Brand, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false, Topmost = true, AllowsTransparency = true,
                Background = Brushes.Transparent, SizeToContent = SizeToContent.WidthAndHeight
            };
            var contents = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            indicatorIcon = new Image { VerticalAlignment = VerticalAlignment.Center };
            indicatorTime = new TextBlock {
                FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center
            };
            contents.Children.Add(indicatorIcon); contents.Children.Add(indicatorTime);
            indicatorButton = new Button { Content = contents, Cursor = System.Windows.Input.Cursors.Hand };
            var frame = new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
            frame.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(235, 19, 35, 36)));
            frame.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(90, 185, 217, 205)));
            frame.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            frame.SetValue(Border.PaddingProperty, new Thickness(7, 6, 7, 6));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            frame.AppendChild(content);
            indicatorButton.Template = new ControlTemplate(typeof(Button)) { VisualTree = frame };
            indicatorButton.Click += delegate { showPanel(); };
            indicator.Content = indicatorButton;
        }

        private void UpdateIndicator(Pomodoro timer, bool refresh)
        {
            int seconds = (int)Math.Ceiling(timer.RemainingSeconds);
            if (refresh && indicator != null) indicator.Title = L.Brand;
            if (!refresh && seconds == indicatorSecond && timer.Phase == indicatorPhase) return;
            indicatorSecond = seconds;
            indicatorPhase = timer.Phase;
            float size = Math.Max(24, Math.Min(60, settings.FloatingSize));
            bool rest = timer.Phase == Phase.Break;
            bool showTime = settings.FloatingShowTime;
            bool showIcon = !showTime || settings.FloatingStyle != IconStyle.Minutes;
            string time = String.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
            string description = (rest ? L.Text("BreakShort") : L.Text("FocusShort")) + " · " + time;
            indicatorButton.ToolTip = description;
            System.Windows.Automation.AutomationProperties.SetName(indicatorButton, description + " · " + L.Text("OpenApp"));
            indicatorIcon.Width = indicatorIcon.Height = size;
            indicatorIcon.Visibility = showIcon ? Visibility.Visible : Visibility.Collapsed;
            indicatorTime.Visibility = showTime ? Visibility.Visible : Visibility.Collapsed;
            indicatorTime.FontSize = size * .54;
            indicatorTime.Margin = new Thickness(showIcon ? 6 : 0, 0, 0, 0);
            indicatorTime.Text = time;
            indicatorTime.Foreground = new SolidColorBrush(rest ? Color.FromRgb(255, 206, 145) : Color.FromRgb(178, 245, 218));
            if (showIcon)
            {
                using (var bitmap = TrayIcons.Render(settings.FloatingStyle, timer.Fraction,
                    (int)Math.Ceiling(timer.RemainingSeconds / 60), rest, false, false, 128))
                    indicatorIcon.Source = Panel.BitmapSource(bitmap);
            }
            IntPtr hwnd = Handle(indicator);
            Rect screen = Forms.Screen.PrimaryScreen.Bounds;
            if (!indicator.IsVisible)
            {
                Place(indicator, new Rect(screen.Left, screen.Top, 1, 1), Topmost, false);
                indicator.Show();
            }
            indicator.UpdateLayout();
            NativeRect windowRect;
            if (!GetWindowRect(hwnd, out windowRect)) return;
            Rect b = windowRect.Rectangle;
            var corner = settings.FloatingCorner;
            bool left = corner == FloatingCorner.TopLeft || corner == FloatingCorner.BottomLeft;
            bool top = corner == FloatingCorner.TopLeft || corner == FloatingCorner.TopRight;
            int inset = Math.Max(10, (int)(GetDpiForWindow(hwnd) * 14 / 96));
            SetWindowPos(hwnd, Topmost, left ? screen.Left + inset : screen.Right - b.Width - inset,
                top ? screen.Top + inset : screen.Bottom - b.Height - inset, 0, 0, NoSize | NoActivate);
        }

        private sealed class Strip
        {
            public Window Window;
            public Rect Bounds;
            public Rect Screen;
        }

        private void CoverTaskbars(Forms.Screen[] screens)
        {
            // Cover only the actual shell taskbar rectangles. Windows keeps its own settings and work area.
            var taskbarHandles = new HashSet<IntPtr>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
                string kind = ClassName(hwnd);
                if (kind != "Shell_TrayWnd" && kind != "Shell_SecondaryTrayWnd") return true;
                if (!IsWindowVisible(hwnd)) return true;
                NativeRect native;
                if (!GetWindowRect(hwnd, out native)) return true;
                var screen = Forms.Screen.FromHandle(hwnd);
                Rect clip = Rect.Intersect(screen.Bounds, native.Rectangle);
                if (clip.Width <= 2 || clip.Height <= 2 || !brushes.ContainsKey(screen.DeviceName)) return true;
                taskbarHandles.Add(hwnd);

                Strip strip;
                if (!taskbars.TryGetValue(hwnd, out strip))
                {
                    strip = new Strip { Window = Surface(brushes[screen.DeviceName], true) };
                    taskbars.Add(hwnd, strip);
                }
                if (strip.Bounds != clip || strip.Screen != screen.Bounds)
                {
                    strip.Bounds = clip;
                    strip.Screen = screen.Bounds;
                    IntPtr cover = Handle(strip.Window);
                    clip.Offset(-screen.Bounds.X, -screen.Bounds.Y);
                    IntPtr region = CreateRectRgn(clip.Left, clip.Top, clip.Right, clip.Bottom);
                    if (SetWindowRgn(cover, region, true) == 0) { DeleteObject(region); return true; }
                    Place(strip.Window, screen.Bounds, Topmost, true);
                    if (indicator != null && indicator.IsVisible)
                        SetWindowPos(Handle(indicator), Topmost, 0, 0, 0, 0, NoMove | NoSize | NoActivate);
                }
                return true;
            }, IntPtr.Zero);
            foreach (var hwnd in taskbars.Keys.Where(h => !taskbarHandles.Contains(h)).ToArray())
            { taskbars[hwnd].Window.Close(); taskbars.Remove(hwnd); }
        }

        private static void Place(Window window, Rect b, IntPtr rank, bool show)
        {
            IntPtr hwnd = Handle(window);
            SetWindowPos(hwnd, rank, b.Left, b.Top, b.Width, b.Height, NoActivate);
            if (show && !window.IsVisible)
            {
                window.Show();
                SetWindowPos(hwnd, rank, b.Left, b.Top, b.Width, b.Height, NoActivate);
            }
        }

        private static IntPtr Handle(Window window) { return new WindowInteropHelper(window).EnsureHandle(); }

        private static void RaiseWallpaper(Window window)
        {
            IntPtr hwnd = Handle(window);
            if (IsIconic(hwnd)) ShowWindowAsync(hwnd, 4); // SW_SHOWNOACTIVATE
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, NoMove | NoSize | NoActivate);
        }

        private static bool ShellDesktop(IntPtr hwnd)
        {
            string kind = ClassName(hwnd);
            return hwnd == GetShellWindow() || kind == "Progman" || kind == "WorkerW" || hwnd == IntPtr.Zero;
        }

        private static string ClassName(IntPtr hwnd)
        {
            var name = new StringBuilder(128);
            GetClassName(hwnd, name, name.Capacity);
            return name.ToString();
        }

        private static void MinimizeApplications()
        {
            uint self = (uint)Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr hwnd, IntPtr data) {
                if (!IsWindowVisible(hwnd) || IsIconic(hwnd) || ShellDesktop(hwnd)) return true;
                long style = GetWindowLongPtr(hwnd, -20).ToInt64();
                if ((style & 0x80) != 0 && (style & 0x40000) == 0) return true; // Tool windows
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                string kind = ClassName(hwnd);
                if (pid == self || kind == "Shell_TrayWnd" || kind == "Shell_SecondaryTrayWnd") return true;
                int cloaked;
                if (DwmGetWindowAttribute(hwnd, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
                ShowWindowAsync(hwnd, 7); // SW_SHOWMINNOACTIVE
                return true;
            }, IntPtr.Zero);
        }

        private void MinimizeIfBlocked(IntPtr hwnd)
        {
            if (ShellDesktop(hwnd) || IsIconic(hwnd)) return;
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0 || pid == Process.GetCurrentProcess().Id) return;
            try
            {
                using (var process = Process.GetProcessById((int)pid))
                    if (settings.BlockedApps.Contains(process.ProcessName + ".exe", StringComparer.OrdinalIgnoreCase))
                        ShowWindowAsync(hwnd, 6); // SW_MINIMIZE selects the next window.
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private void Hide()
        {
            if (indicator != null) { indicator.Close(); indicator = null; }
            foreach (var strip in taskbars.Values) strip.Window.Close();
            taskbars.Clear();
            foreach (var wallpaper in wallpapers) wallpaper.Close();
            wallpapers.Clear(); brushes.Clear();
            foreground = IntPtr.Zero;
        }

        public void Dispose() { Hide(); }

        private static readonly IntPtr Topmost = new IntPtr(-1);
        private const uint NoSize = 1, NoMove = 2, NoActivate = 16;
        private delegate bool EnumProc(IntPtr hwnd, IntPtr data);
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public Rect Rectangle { get { return Rect.FromLTRB(Left, Top, Right, Bottom); } }
        }

        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string path);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
            uint GetMonitorDevicePathCount();
            NativeRect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor);
            void SetBackgroundColor(uint color);
            uint GetBackgroundColor();
            void SetPosition(int position);
            int GetPosition();
        }

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int capacity);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect bounds);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr rank, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint attribute, out int value, int size);
    }
}
