using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using System.Windows.Threading;

namespace Pauselune
{
    public sealed class Panel
    {
        private readonly PauseluneApp app;
        public Window Window { get; private set; }
        private bool updating;
        private bool closing;
        private bool localExit;
        private string page = "home";
        private string footerKey;
        private IconStyle chosenStyle;
        private DispatcherTimer volumeDelay;
        private bool volumeEditing;
        private string coverUrl;
        private readonly Dictionary<string, BitmapImage> artwork = new Dictionary<string, BitmapImage>();
        private int quoteIndex = -1;
        private readonly Random quoteRandom = new Random();
        private readonly Queue<int> recentQuotes = new Queue<int>();
        private bool dialogOpen;
        private IconStyle chosenFloatingStyle;
        private string workSoundPath;
        private string breakSoundPath;
        public string CurrentQuoteAuthorId { get { return Quotes.All[quoteIndex].AuthorId; } }

        public Panel(PauseluneApp app)
        {
            this.app = app;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pauselune.Panel.xaml"))
                Window = (Window)XamlReader.Load(stream);
            L.Apply(Window);
            Window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) { if (!closing) { e.Cancel = true; Window.Hide(); } };
            Window.Deactivated += delegate { if (!dialogOpen) Window.Hide(); };
            Window.PreviewKeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Escape) { Window.Hide(); e.Handled = true; } };
            Window.AddHandler(Image.ImageFailedEvent, new EventHandler<ExceptionRoutedEventArgs>(delegate(object sender, ExceptionRoutedEventArgs e) {
                SetStatus(L.Text("ArtworkFailed"), true); e.Handled = true;
            }));
            chosenStyle = app.Settings.IconStyle;
            chosenFloatingStyle = app.Settings.FloatingStyle;
            Click("HomeTab", delegate { Navigate("home"); });
            Click("MusicTab", delegate { Navigate("music"); });
            Click("SettingsTab", delegate { Navigate("settings"); });
            Click("SettingsShortcut", delegate { Navigate("settings"); });
            Click("HideButton", delegate { Window.Hide(); });
            Get<Button>("TimerToggle").Click += async delegate { await app.ToggleTimer(); };
            Click("SkipButton", app.SkipTimer); Click("ResetButton", app.ResetTimer);
            Click("NextQuote", NextQuote); SelectQuote(app.Settings.LastQuoteAuthor);
            Click("QuoteSource", delegate { OpenUrl(Quotes.All[quoteIndex].SourceUrl); });
            Click("OpenTrack", delegate { if (app.Playback != null) OpenUrl("https://open.spotify.com/track/" + app.Playback.TrackUri.Split(':').Last()); });
            Click("DismissStatus", delegate { Get<Border>("StatusBox").Visibility = Visibility.Collapsed; });
            Click("SaveSettings", SaveSettings);
            var language = Get<ComboBox>("LanguageBox");
            language.ItemsSource = new[] { "English", "简体中文", "日本語" };
            language.SelectedIndex = (int)L.Language;
            language.SelectionChanged += delegate {
                if (language.SelectedIndex >= 0) app.ChangeLanguage((AppLanguage)language.SelectedIndex);
            };
            InitializeDesktopAndSounds();
            Click("ShowAdd", delegate { var form = Get<Border>("AddForm"); form.Visibility = form.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; if (form.Visibility == Visibility.Visible) Get<TextBox>("PlaylistLink").Focus(); });
            Click("PasteLink", delegate { if (Clipboard.ContainsText()) Get<TextBox>("PlaylistLink").Text = Clipboard.GetText(); });
            Get<Button>("AddPlaylist").Click += async delegate { await app.MusicAction(async delegate { await app.AddPlaylist(Get<TextBox>("PlaylistLink").Text, Get<TextBox>("PlaylistName").Text); }); };
            Get<Button>("MusicToggle").Click += async delegate { await app.MusicAction(app.ToggleMusic); };
            Get<Button>("NextTrack").Click += async delegate { await app.MusicAction(async delegate { await app.ChangeTrack(true); }); };
            Get<Button>("PreviousTrack").Click += async delegate { await app.MusicAction(async delegate { await app.ChangeTrack(false); }); };
            Get<Button>("RefreshDevices").Click += async delegate {
                await app.MusicAction(async delegate { await RefreshDevices(); await app.RefreshPlayback(); SetStatus(L.Text("DevicesRefreshed"), false); });
            };
            Get<Button>("SyncPlaylists").Click += async delegate {
                await app.MusicAction(async delegate { artwork.Clear(); await app.SyncPlaylists(); });
            };
            Get<Button>("SaveCurrentPlaylist").Click += async delegate { await app.MusicAction(app.SaveCurrentPlaylist); };
            Get<ComboBox>("DeviceBox").SelectionChanged += delegate {
                if (updating) return;
                var device = Get<ComboBox>("DeviceBox").SelectedItem as Device;
                if (device != null) { app.Settings.DeviceId = device.Id; app.Store.Save(app.Settings); UpdatePlayback(); SetStatus(L.Text("DeviceSelected", device.Name), false); }
            };
            Click("DashboardButton", delegate { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://developer.spotify.com/dashboard") { UseShellExecute = true }); });
            Click("CopyRedirect", delegate { Clipboard.SetText(SpotifyClient.RedirectUri); SetStatus(L.Text("RedirectCopied"), false); });
            Get<Button>("ConnectSpotify").Click += async delegate {
                if (app.Spotify.Authorizing) { app.Spotify.CancelAuthorization(); return; }
                await app.MusicAction(async delegate {
                    SetStatus(L.Text("CompleteSpotifyAuth"), false);
                    var authorization = app.Spotify.AuthorizeAsync(Get<TextBox>("ClientIdInput").Text.Trim());
                    SetMusicBusy(true);
                    await authorization;
                    UpdateConnection(); SetStatus(L.Text("SpotifyConnected"), false);
                    Navigate("music"); await RefreshDevices();
                    var last = app.Settings.Playlists.FirstOrDefault(p => p.Id == app.Settings.LastPlaylistId);
                    if (last != null) await app.PlayPlaylist(last);
                    await app.SyncPlaylists();
                });
            };
            Get<Button>("DisconnectSpotify").Click += async delegate {
                await app.MusicAction(async delegate {
                    await app.RefreshPlayback();
                    if (app.Playback != null && app.Playback.DeviceId == app.Settings.DeviceId && app.Playback.Playing)
                        await app.Spotify.PauseAsync(app.Settings.DeviceId);
                    app.Spotify.Disconnect(); UpdateConnection(); SetStatus(L.Text("SpotifyDisconnected"), false);
                });
            };
            Get<Button>("ExitButton").Click += async delegate { if (localExit) app.ExitLocally(); else await app.ExitAsync(); };
            volumeDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            volumeDelay.Tick += async delegate {
                if (Get<Slider>("VolumeSlider").IsMouseCaptureWithin) return;
                volumeDelay.Stop(); int volume = (int)Get<Slider>("VolumeSlider").Value;
                try { await app.MusicAction(async delegate { await app.SetVolume(volume); }); }
                finally { volumeEditing = false; UpdatePlayback(); }
            };
            Get<Slider>("VolumeSlider").ValueChanged += delegate {
                Get<TextBlock>("VolumeLabel").Text = ((int)Get<Slider>("VolumeSlider").Value).ToString() + "%";
                if (!updating) { volumeEditing = true; volumeDelay.Stop(); volumeDelay.Start(); }
            };
            Get<Slider>("SeekSlider").AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,
                new MouseButtonEventHandler(async delegate { await CommitSeek(); }), true);
            Get<Slider>("SeekSlider").ValueChanged += delegate {
                if (!updating) Get<TextBlock>("PositionLabel").Text = FormatTime((int)Get<Slider>("SeekSlider").Value);
            };
            Get<Slider>("SeekSlider").PreviewKeyUp += async delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.Home || e.Key == Key.End) await CommitSeek();
            };
            Get<TextBox>("WorkInput").Text = app.Settings.WorkMinutes.ToString();
            Get<TextBox>("BreakInput").Text = app.Settings.BreakMinutes.ToString();
            Get<TextBox>("IntervalInput").Text = app.Settings.NumberIntervalMinutes.ToString();
            Get<CheckBox>("NotifyCheck").IsChecked = app.Settings.Notify;
            Get<CheckBox>("SoundCheck").IsChecked = app.Settings.Sound;
            Get<TextBox>("ClientIdInput").Text = app.Settings.ClientId;
            updating = true; Get<Slider>("VolumeSlider").Value = app.Settings.Volume; updating = false;
            RenderStyles(false); RenderStyles(true); RenderPlaylists(); UpdateConnection(); UpdatePlayback(); UpdateTime();
        }

        private T Get<T>(string name) where T : FrameworkElement { return (T)Window.FindName(name); }
        private void Click(string name, Action action) { Get<Button>(name).Click += delegate { action(); }; }
        private static SolidColorBrush Brush(string color) { return (SolidColorBrush)new BrushConverter().ConvertFromString(color); }
        private static TextBlock Label(string text, double size, string color)
        { return new TextBlock { Text = text, FontSize = size, Foreground = Brush(color), TextTrimming = TextTrimming.CharacterEllipsis }; }

        public void Navigate(string target)
        {
            page = target;
            Get<StackPanel>("HomePage").Visibility = target == "home" ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("MusicPage").Visibility = target == "music" ? Visibility.Visible : Visibility.Collapsed;
            Get<StackPanel>("SettingsPage").Visibility = target == "settings" ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("SaveSettings").Visibility = Get<StackPanel>("SettingsPage").Visibility;
            Get<Button>("HomeTab").Background = Brush(target == "home" ? "#355D6C60" : "Transparent");
            Get<Button>("MusicTab").Background = Brush(target == "music" ? "#355D6C60" : "Transparent");
            Get<Button>("SettingsTab").Background = Brush(target == "settings" ? "#355D6C60" : "Transparent");
            Get<ScrollViewer>("PageScroll").ScrollToTop();
            if (target == "music") UpdatePlayback();
        }

        public void UpdateTime()
        {
            int remaining = (int)Math.Ceiling(app.Timer.RemainingSeconds);
            Get<TextBlock>("TimeLabel").Text = String.Format("{0:00}:{1:00}", remaining / 60, remaining % 60);
            bool rest = app.Timer.Phase == Phase.Break;
            Brush accent = Brush(rest ? "#FFD49E" : "#BCF3DC");
            Get<TextBlock>("PhaseLabel").Text = !app.Timer.Running ? L.Text("Paused") : rest ? L.Text("OnBreak") : L.Text("Focusing");
            Get<TextBlock>("PhaseLabel").Foreground = accent;
            Get<Ellipse>("PhaseDot").Fill = accent;
            Get<Border>("PhaseBadge").Background = Brush(rest ? "#24C29659" : "#244CA98D");
            Get<TextBlock>("NextPhaseLabel").Text = rest ? L.Text("NextFocus", app.Settings.WorkMinutes) : L.Text("NextBreak", app.Settings.BreakMinutes);
            Get<Button>("TimerToggle").Content = app.Timer.Running ? L.Text("PauseButton") : L.Text("ResumeButton");
            Get<Button>("TimerToggle").Background = accent;
            Get<TextBlock>("CompletedLabel").Text = L.Text("FocusRounds", app.Timer.Completed);
            var path = Get<System.Windows.Shapes.Path>("TimerArc"); path.Stroke = accent;
            double angle = Math.Max(.0001, Math.Min(.99999, app.Timer.Fraction)) * Math.PI * 2;
            Point start = new Point(128, 7), end = new Point(128 + 121 * Math.Sin(angle), 128 - 121 * Math.Cos(angle));
            var geometry = new StreamGeometry();
            using (var c = geometry.Open()) { c.BeginFigure(start, false, false); c.ArcTo(end, new Size(121, 121), 0, angle > Math.PI, SweepDirection.Clockwise, true, false); }
            path.Data = geometry;
            if (page == "music") UpdatePlaybackPosition();
        }

        public void NextQuote()
        {
            SelectQuote(CurrentQuoteAuthorId);
            app.RememberQuote(CurrentQuoteAuthorId);
        }

        private void SelectQuote(string previousAuthor)
        {
            var otherAuthors = Enumerable.Range(0, Quotes.All.Length)
                .Where(i => Quotes.All[i].AuthorId != previousAuthor).ToArray();
            var candidates = otherAuthors.Where(i => !recentQuotes.Contains(i)).ToArray();
            if (candidates.Length == 0) candidates = otherAuthors;
            var authors = candidates.GroupBy(i => Quotes.All[i].AuthorId).ToArray();
            var quotes = authors[quoteRandom.Next(authors.Length)].ToArray();
            quoteIndex = quotes[quoteRandom.Next(quotes.Length)];
            recentQuotes.Enqueue(quoteIndex);
            if (recentQuotes.Count > 8) recentQuotes.Dequeue();
            ShowQuote();
        }
        private void ShowQuote()
        {
            var quote = Quotes.All[quoteIndex];
            Get<TextBlock>("QuoteText").Text = L.Language == AppLanguage.Japanese ? "「" + quote.Text + "」" : "“" + quote.Text + "”";
            Get<TextBlock>("QuoteAuthor").Text = "— " + Quotes.All[quoteIndex].Author + " ↗";
        }

        private void SaveSettings()
        {
            int work, rest, interval;
            if (!Int32.TryParse(Get<TextBox>("WorkInput").Text, out work) || work < 1 || work > 240 ||
                !Int32.TryParse(Get<TextBox>("BreakInput").Text, out rest) || rest < 1 || rest > 120 ||
                !Int32.TryParse(Get<TextBox>("IntervalInput").Text, out interval) || interval < 1 || interval > 60)
            { SetStatus(L.Text("BadDuration"), true); return; }
            try { SaveDesktopAndSounds(); }
            catch (IOException e) { SetStatus(e.Message, true); return; }
            catch (UnauthorizedAccessException e) { SetStatus(e.Message, true); return; }
            app.SaveSettings(work, rest, interval, chosenStyle, Get<CheckBox>("NotifyCheck").IsChecked == true, Get<CheckBox>("SoundCheck").IsChecked == true);
            app.UpdateDesktop(false, true);
        }

        private void InitializeDesktopAndSounds()
        {
            var settings = app.Settings;
            Get<CheckBox>("DesktopCheck").IsChecked = settings.FocusDesktop;
            Get<CheckBox>("MinimizeCheck").IsChecked = settings.MinimizeOnStart;
            Get<CheckBox>("FloatingTime").IsChecked = settings.FloatingShowTime;
            Get<TextBox>("BlockedApps").Text = String.Join("; ", settings.BlockedApps);
            var corner = Get<ComboBox>("FloatingCorner");
            SetComboLabels(corner, (int)settings.FloatingCorner, "BottomRight", "BottomLeft", "TopRight", "TopLeft");
            var size = Get<ComboBox>("FloatingSize");
            size.ItemsSource = new[] { 28, 36, 48, 60 };
            size.SelectedItem = (int)settings.FloatingSize;
            if (size.SelectedIndex < 0) size.SelectedIndex = 1;
            Click("PickApp", delegate {
                string path = PickFile(L.Text("PickBlockedApp"), L.Text("ApplicationFiles") + "|*.exe");
                if (path == null) return;
                var box = Get<TextBox>("BlockedApps");
                box.Text = String.Join("; ", ParseBlockedApps().Concat(new[] { System.IO.Path.GetFileName(path) })
                    .Distinct(StringComparer.OrdinalIgnoreCase));
            });

            foreach (var phase in new[] { Phase.Work, Phase.Break })
            {
                string prefix = phase == Phase.Work ? "Work" : "Break";
                var sound = Get<ComboBox>(prefix + "Sound");
                SetSoundLabels(sound, (int)(phase == Phase.Work ? settings.WorkSound : settings.BreakSound));
                if (phase == Phase.Work) workSoundPath = settings.WorkSoundFile; else breakSoundPath = settings.BreakSoundFile;
                Click(prefix + "SoundFile", delegate {
                    string path = PickFile(L.Text("PickSound"), L.Text("AudioFiles") + "|*.wav;*.mp3");
                    if (path == null) return;
                    if (phase == Phase.Work) workSoundPath = path; else breakSoundPath = path;
                    sound.SelectedIndex = (int)AlertSound.Custom;
                    UpdateSoundName(phase);
                });
                Click(prefix + "Preview", delegate {
                    app.PreviewSound((AlertSound)sound.SelectedIndex, phase == Phase.Work ? workSoundPath : breakSoundPath);
                });
                sound.SelectionChanged += delegate { UpdateSoundName(phase); };
                UpdateSoundName(phase);
            }
            Click("StopSound", app.StopSound);
        }

        private string PickFile(string title, string filter)
        {
            var dialog = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
            dialogOpen = true;
            try { return dialog.ShowDialog(Window) == true ? dialog.FileName : null; }
            finally { dialogOpen = false; }
        }

        private void UpdateSoundName(Phase phase)
        {
            string prefix = phase == Phase.Work ? "Work" : "Break";
            var label = Get<TextBlock>(prefix + "SoundName");
            bool custom = Get<ComboBox>(prefix + "Sound").SelectedIndex == (int)AlertSound.Custom;
            string file = phase == Phase.Work ? workSoundPath : breakSoundPath;
            label.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            label.Text = String.IsNullOrEmpty(file) ? L.Text("SelectSoundFile") : System.IO.Path.GetFileName(file);
        }

        private IEnumerable<string> ParseBlockedApps()
        {
            foreach (string item in Get<TextBox>("BlockedApps").Text.Split(new[] { ';', '；', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string value = item.Trim();
                if (value.Length == 0) continue;
                value = System.IO.Path.GetFileName(value.Trim('"'));
                if (!value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) value += ".exe";
                yield return value;
            }
        }

        private void SaveDesktopAndSounds()
        {
            var settings = app.Settings;
            var blocked = ParseBlockedApps().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var work = (AlertSound)Get<ComboBox>("WorkSound").SelectedIndex;
            var rest = (AlertSound)Get<ComboBox>("BreakSound").SelectedIndex;
            string workFile = work == AlertSound.Custom ? PhaseSounds.Import(workSoundPath, app.Store.DirectoryPath, Phase.Work) : settings.WorkSoundFile;
            string restFile = rest == AlertSound.Custom ? PhaseSounds.Import(breakSoundPath, app.Store.DirectoryPath, Phase.Break) : settings.BreakSoundFile;
            settings.FocusDesktop = Get<CheckBox>("DesktopCheck").IsChecked == true;
            settings.MinimizeOnStart = Get<CheckBox>("MinimizeCheck").IsChecked == true;
            settings.FloatingShowTime = Get<CheckBox>("FloatingTime").IsChecked == true;
            settings.FloatingStyle = chosenFloatingStyle;
            settings.FloatingCorner = (FloatingCorner)Get<ComboBox>("FloatingCorner").SelectedIndex;
            settings.FloatingSize = (int)Get<ComboBox>("FloatingSize").SelectedItem;
            settings.BlockedApps = blocked;
            settings.WorkSound = work;
            settings.BreakSound = rest;
            settings.WorkSoundFile = workSoundPath = workFile;
            settings.BreakSoundFile = breakSoundPath = restFile;
        }

        private void RenderStyles(bool floating)
        {
            var grid = Get<System.Windows.Controls.Primitives.UniformGrid>(floating ? "FloatingStyleGrid" : "StyleGrid");
            grid.Children.Clear();
            string[] names = { L.Text("OrbitStyle"), L.Text("CapsuleStyle"), L.Text("MinutesStyle"), L.Text("SegmentsStyle"), L.Text("StepsStyle"), L.Text("LineStyle"), L.Text("GaugeStyle"), L.Text("DotsStyle"), L.Text("BatteryStyle") };
            IconStyle chosen = floating ? chosenFloatingStyle : chosenStyle;
            for (int i = 0; i < (floating ? names.Length : 5); i++)
            {
                IconStyle style = (IconStyle)i;
                var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                using (var bitmap = TrayIcons.Render(style, .72, 18, false, false, false, 64))
                    stack.Children.Add(new Image { Source = BitmapSource(bitmap), Width = 27, Height = 27, Margin = new Thickness(0, 3, 0, 9) });
                stack.Children.Add(Label(names[i], 10, "#D9EAE1"));
                var button = new Button { Content = stack, Margin = new Thickness(2, 0, 2, floating ? 5 : 0), Padding = new Thickness(4, 6, 4, 7),
                    BorderBrush = Brush(style == chosen ? "#BCF3DC" : "#25B5D7C9"), Background = Brush(style == chosen ? "#335C9C80" : "#202B4440") };
                button.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, L.Text(floating ? "FloatingIconName" : "TrayIconName", names[i]));
                button.Click += delegate {
                    if (floating) chosenFloatingStyle = style; else chosenStyle = style;
                    RenderStyles(floating);
                };
                grid.Children.Add(button);
            }
        }

        public void RenderPlaylists()
        {
            var grid = Get<WrapPanel>("PlaylistGrid"); grid.Children.Clear();
            string[] shades = { "#385C55", "#454A69", "#625649", "#3B5863", "#655366" };
            int index = 0;
            foreach (Playlist playlist in app.Settings.Playlists)
            {
                Playlist current = playlist;
                var content = new StackPanel();
                var cover = new Grid { Height = 150, ClipToBounds = true, Background = new LinearGradientBrush(Brush(shades[index++ % shades.Length]).Color, Color.FromRgb(25, 39, 40), 65) };
                cover.SizeChanged += delegate { ClipCover(cover); };
                cover.Children.Add(new Ellipse { Stroke = Brush("#32CEFFE0"), StrokeThickness = 1, Width = 125, Height = 125, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -20, -35), VerticalAlignment = VerticalAlignment.Bottom });
                cover.Children.Add(new Ellipse { Stroke = Brush("#23CEFFE0"), StrokeThickness = 1, Width = 90, Height = 90, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, -3, -17), VerticalAlignment = VerticalAlignment.Bottom });
                cover.Children.Add(new TextBlock { Text = "♫", FontSize = 31, Foreground = Brush("#9CDBF3DE"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
                if (!String.IsNullOrEmpty(current.CoverUrl))
                {
                    var image = new Image { Stretch = Stretch.UniformToFill };
                    SetImage(image, current.CoverUrl); cover.Children.Add(image);
                }
                var play = new Button { Content = "▷", Background = Brush("#E6C2F4DD"), Foreground = Brush("#123D2C"), BorderThickness = new Thickness(0), Padding = new Thickness(7, 3, 6, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
                play.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, L.Text("PlayPlaylist", current.Name));
                play.Click += async delegate { await app.MusicAction(async delegate { await app.PlayPlaylist(current); }); };
                content.Children.Add(cover);
                var title = new Grid { Margin = new Thickness(9, 8, 7, 9) };
                title.ColumnDefinitions.Add(new ColumnDefinition()); title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); title.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(17) });
                var info = new StackPanel(); info.Children.Add(Label(current.Name, 12, "#EDF7F0"));
                info.Children.Add(new TextBlock { Text = current.PositionMs > 0 ? L.Text("ResumeAt", FormatTime(current.PositionMs)) : L.Text("ClickPlay"), FontSize = 10, Foreground = Brush("#91B0A4"), Margin = new Thickness(0, 4, 0, 0) });
                var link = new Button { Content = "Spotify ↗", FontSize = 9, Foreground = Brush("#A9F0C7"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 5, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                link.Click += delegate { OpenUrl(current.Url); }; info.Children.Add(link);
                title.Children.Add(info);
                Grid.SetColumn(play, 1); title.Children.Add(play);
                var remove = new Button { Content = "×", Padding = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Top, Foreground = Brush("#91B0A4"), Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
                remove.SetValue(System.Windows.Automation.AutomationProperties.NameProperty, L.Text("RemovePlaylist", current.Name));
                remove.Click += delegate { app.RemovePlaylist(current); };
                Grid.SetColumn(remove, 2); title.Children.Add(remove); content.Children.Add(title);
                grid.Children.Add(new Border { Width = 170, Margin = new Thickness(0, 0, 9, 10), CornerRadius = new CornerRadius(11), BorderBrush = Brush(current.Id == app.Settings.LastPlaylistId ? "#86BCEACE" : "#28B8D9CC"), BorderThickness = new Thickness(1), Background = Brush("#55263C37"), Child = content, ClipToBounds = true });
            }
            if (app.Settings.Playlists.Count == 0)
                grid.Children.Add(new TextBlock { Text = L.Text("EmptyPlaylists"), Foreground = Brush("#9DB8AD"), Margin = new Thickness(0, 16, 0, 26), TextWrapping = TextWrapping.Wrap });
        }

        private static void ClipCover(Grid cover)
        {
            double width = cover.ActualWidth, height = cover.ActualHeight;
            double radius = Math.Min(10, Math.Min(width, height) / 2);
            if (radius <= 0) return;
            var clip = new StreamGeometry();
            using (var path = clip.Open())
            {
                path.BeginFigure(new Point(0, height), true, true);
                path.LineTo(new Point(0, radius), true, false);
                path.ArcTo(new Point(radius, 0), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                path.LineTo(new Point(width - radius, 0), true, false);
                path.ArcTo(new Point(width, radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                path.LineTo(new Point(width, height), true, false);
            }
            clip.Freeze();
            cover.Clip = clip;
        }

        public void FinishAdd()
        { Get<TextBox>("PlaylistLink").Clear(); Get<TextBox>("PlaylistName").Clear(); Get<Border>("AddForm").Visibility = Visibility.Collapsed; }

        public async System.Threading.Tasks.Task RefreshDevices()
        {
            var devices = await app.Spotify.GetDevicesAsync();
            updating = true;
            try
            {
                Get<ComboBox>("DeviceBox").ItemsSource = devices;
                Get<ComboBox>("DeviceBox").SelectedItem = devices.FirstOrDefault(d => d.Id == app.Settings.DeviceId);
                if (Get<ComboBox>("DeviceBox").SelectedItem == null && String.IsNullOrEmpty(app.Settings.DeviceId) && devices.Count(d => d.IsComputer) == 1)
                {
                    var device = devices.First(d => d.IsComputer);
                    Get<ComboBox>("DeviceBox").SelectedItem = device;
                    app.Settings.DeviceId = device.Id; app.Store.Save(app.Settings);
                }
            }
            finally { updating = false; }
            if (devices.Count == 0) SetStatus(L.Text("NoDevices"), true);
        }

        public void UpdateConnection()
        {
            Get<TextBlock>("ConnectionLabel").Text = app.Spotify.Connected ? L.Text("Connected") : L.Text("NotConnected");
            Get<TextBlock>("ConnectionLabel").Foreground = Brush(app.Spotify.Connected ? "#A9F0C7" : "#99B4B1");
            Get<Button>("DisconnectSpotify").IsEnabled = app.Spotify.Connected && !app.Busy;
        }

        public void SetMusicBusy(bool busy)
        {
            string[] buttons = { "MusicToggle", "NextTrack", "PreviousTrack", "RefreshDevices", "SyncPlaylists", "SaveCurrentPlaylist", "AddPlaylist", "ConnectSpotify", "DisconnectSpotify" };
            foreach (string name in buttons) Get<Button>(name).IsEnabled = !busy;
            Get<Button>("ConnectSpotify").IsEnabled = !busy || app.Spotify.Authorizing;
            Get<Button>("ConnectSpotify").Content = app.Spotify.Authorizing ? L.Text("CancelLogin") : L.Text("Connect");
            Get<ComboBox>("DeviceBox").IsEnabled = !busy;
            Get<Slider>("VolumeSlider").IsEnabled = !busy;
            Get<WrapPanel>("PlaylistGrid").IsEnabled = !busy;
            UpdateConnection();
            if (!busy) UpdatePlaybackPosition();
        }

        public void UpdatePlayback()
        {
            Playback playback = app.Playback;
            if (playback == null)
            {
                Get<TextBlock>("TrackTitle").Text = L.Text("FocusMusic");
                Get<TextBlock>("ArtistLabel").Text = app.Spotify.Connected ? L.Text("ChoosePlaylist") : L.Text("ConnectAndChoose");
                Get<Image>("TrackCover").Source = null; coverUrl = null;
            }
            else
            {
                Get<TextBlock>("TrackTitle").Text = playback.DisplayTitle;
                Get<TextBlock>("ArtistLabel").Text = playback.DisplayArtist;
                if (coverUrl != playback.CoverUrl) { SetImage(Get<Image>("TrackCover"), playback.CoverUrl); coverUrl = playback.CoverUrl; }
                if (!volumeEditing && !Get<Slider>("VolumeSlider").IsMouseCaptureWithin && playback.DeviceId == app.Settings.DeviceId)
                {
                    updating = true; Get<Slider>("VolumeSlider").Value = playback.Volume; updating = false;
                }
            }
            Get<Button>("MusicToggle").Content = playback != null && playback.Playing && playback.DeviceId == app.Settings.DeviceId ? "\uE769" : "\uE768";
            UpdatePlaybackPosition();
        }

        private void UpdatePlaybackPosition()
        {
            var slider = Get<Slider>("SeekSlider"); Playback playback = app.Playback;
            slider.IsEnabled = !app.Busy && !app.SwitchingTrack && playback != null && playback.DeviceId == app.Settings.DeviceId;
            if (slider.IsMouseCaptureWithin || app.Busy) return;
            updating = true;
            slider.Maximum = playback == null ? 1 : Math.Max(1, playback.DurationMs);
            slider.Value = playback == null ? 0 : playback.CurrentPositionMs;
            updating = false;
            Get<TextBlock>("PositionLabel").Text = FormatTime((int)slider.Value);
            Get<TextBlock>("DurationLabel").Text = FormatTime(playback == null ? 0 : playback.DurationMs);
        }

        private async System.Threading.Tasks.Task CommitSeek()
        { if (!updating && Get<Slider>("SeekSlider").IsEnabled) { int position = (int)Get<Slider>("SeekSlider").Value; await app.MusicAction(async delegate { await app.Seek(position); }); } }
        private static string FormatTime(int ms) { return String.Format("{0}:{1:00}", ms / 60000, ms / 1000 % 60); }
        private static void OpenUrl(string url) { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }

        private void SetImage(Image image, string url)
        {
            if (String.IsNullOrEmpty(url)) { image.Source = null; return; }
            BitmapImage bitmap;
            if (!artwork.TryGetValue(url, out bitmap))
            {
                bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.UriSource = new Uri(url); bitmap.DecodePixelWidth = 360; bitmap.EndInit();
                artwork[url] = bitmap;
            }
            image.Source = bitmap;
        }
        internal static BitmapSource BitmapSource(System.Drawing.Bitmap bitmap)
        {
            using (var stream = new MemoryStream())
            {
                bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png); stream.Position = 0;
                var source = new BitmapImage(); source.BeginInit(); source.CacheOption = BitmapCacheOption.OnLoad; source.StreamSource = stream; source.EndInit(); source.Freeze(); return source;
            }
        }

        public void SetStatus(string message, bool error)
        {
            Get<TextBlock>("StatusText").Text = message;
            Get<TextBlock>("StatusText").Foreground = Brush(error ? "#FFD4BB" : "#D4EBDF");
            Get<Border>("StatusBox").Background = Brush(error ? "#604E3934" : "#542D4C46");
            Get<Border>("StatusBox").Visibility = Visibility.Visible;
        }
        public void SetFooter(string key)
        {
            footerKey = key;
            Get<TextBlock>("FooterStatus").Text = key == null ? "" : L.Text(key);
        }

        internal void RefreshLocale()
        {
            L.Apply(Window);
            var corner = Get<ComboBox>("FloatingCorner");
            SetComboLabels(corner, corner.SelectedIndex, "BottomRight", "BottomLeft", "TopRight", "TopLeft");
            foreach (var phase in new[] { Phase.Work, Phase.Break })
            {
                var sound = Get<ComboBox>(phase == Phase.Work ? "WorkSound" : "BreakSound");
                SetSoundLabels(sound, sound.SelectedIndex);
                UpdateSoundName(phase);
            }
            Get<Border>("StatusBox").Visibility = Visibility.Collapsed;
            if (localExit) AllowLocalExit();
            SetFooter(footerKey);
            RenderStyles(false); RenderStyles(true); RenderPlaylists();
            SetMusicBusy(app.Busy); UpdatePlayback(); UpdateTime(); ShowQuote();
        }

        private static void SetSoundLabels(ComboBox combo, int selected)
        {
            SetComboLabels(combo, selected, "SystemSound", "BellSound", "WoodSound", "ChimeSound", "PulseSound", "CustomSound");
        }

        private static void SetComboLabels(ComboBox combo, int selected, params string[] keys)
        {
            combo.ItemsSource = keys.Select(key => L.Text(key)).ToArray();
            combo.SelectedIndex = selected >= 0 && selected < keys.Length ? selected : 0;
        }
        public void AllowLocalExit() { localExit = true; Get<Button>("ExitButton").Content = L.Text("SaveAndQuit"); }
        public void Close() { closing = true; if (volumeDelay != null) volumeDelay.Stop(); Window.Close(); }

        // Local visual and interaction checks use an isolated data directory, without Spotify requests.
        public void ExportPreviews(string directory)
        {
            Directory.CreateDirectory(directory);
            UpdateTime();
            foreach (string view in new[] { "home", "music", "settings" })
            {
                Navigate(view); RenderToFile(System.IO.Path.Combine(directory, view + ".png"));
            }
            int originalQuote = quoteIndex;
            quoteIndex = Array.IndexOf(Quotes.All, Quotes.All.OrderByDescending(q => q.Text.Length).First());
            ShowQuote(); Navigate("home"); RenderToFile(System.IO.Path.Combine(directory, "home-long-quote.png"));
            quoteIndex = originalQuote; ShowQuote();
            Navigate("settings"); Get<ScrollViewer>("PageScroll").ScrollToBottom();
            RenderToFile(System.IO.Path.Combine(directory, "settings-connection.png"));
            using (var sheet = new System.Drawing.Bitmap(600, 220))
            using (var graphics = System.Drawing.Graphics.FromImage(sheet))
            {
                graphics.Clear(System.Drawing.Color.FromArgb(25, 35, 38));
                using (var font = new System.Drawing.Font("Segoe UI", 11))
                for (int i = 0; i < 5; i++)
                {
                    using (var bitmap = TrayIcons.Render((IconStyle)i, .67, 18, false, false, false, 64)) graphics.DrawImage(bitmap, 32 + i * 115, 20, 48, 48);
                    using (var bitmap = TrayIcons.Render((IconStyle)i, .4, 3, true, false, false, 32)) graphics.DrawImage(bitmap, 40 + i * 115, 90, 24, 24);
                    using (var bitmap = TrayIcons.Render((IconStyle)i, .67, 18, false, false, false, 16)) graphics.DrawImageUnscaled(bitmap, 44 + i * 115, 140);
                    graphics.DrawString(((IconStyle)i).ToString(), font, System.Drawing.Brushes.LightGray, 17 + i * 115, 180);
                }
                sheet.Save(System.IO.Path.Combine(directory, "icons.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        private void RenderToFile(string path)
        {
            FrameworkElement root = (FrameworkElement)Window.Content;
            root.Measure(new Size(438, 724)); root.Arrange(new Rect(0, 0, 438, 724)); root.UpdateLayout();
            var target = new RenderTargetBitmap(438, 724, 96, 96, PixelFormats.Pbgra32); target.Render(root);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(target));
            using (var stream = File.Create(path)) png.Save(stream);
        }

        public void SmokeTest(string path)
        {
            var results = new List<string>();
            if (Window.IsVisible || Window.ShowInTaskbar) throw new Exception("Startup must not display a window or taskbar button.");
            results.Add("PASS: no startup window; no taskbar button");
            Get<Button>("TimerToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (app.Timer.Running) throw new Exception("Pause button failed.");
            Get<Button>("TimerToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Get<Button>("SkipButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (app.Timer.Phase != Phase.Break || !app.Timer.Running) throw new Exception("Skip button failed.");
            Get<Button>("ResetButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            results.Add("PASS: pause, resume, skip, reset button events");
            Navigate("settings"); Get<TextBox>("WorkInput").Text = "30"; Get<TextBox>("BreakInput").Text = "6";
            Get<TextBox>("IntervalInput").Text = "5";
            Get<Button>("SaveSettings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (app.Store.Load().NumberIntervalMinutes != 5 || app.Timer.WorkMinutes != 30) throw new Exception("Settings persistence failed.");
            results.Add("PASS: settings save; five-minute numeric refresh persistence");
            Get<TextBox>("WorkInput").Text = "0"; Get<Button>("SaveSettings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (app.Settings.WorkMinutes != 30) throw new Exception("Invalid duration accepted.");
            results.Add("PASS: invalid user input is visible and does not modify settings");
            Navigate("music"); Get<Button>("ShowAdd").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (Get<Border>("AddForm").Visibility != Visibility.Visible) throw new Exception("Add form failed.");
            foreach (string view in new[] { "home", "music", "settings" }) { Navigate(view); Window.UpdateLayout(); }
            results.Add("PASS: all three tabs, playlist form and icon style controls construct");
            Navigate("music");
            var cards = Get<WrapPanel>("PlaylistGrid");
            var contentRoot = (FrameworkElement)Window.Content;
            contentRoot.Measure(new Size(438, 724));
            contentRoot.Arrange(new Rect(0, 0, 438, 724));
            contentRoot.UpdateLayout();
            var first = (Border)cards.Children[0];
            var cover = (Grid)((StackPanel)first.Child).Children[0];
            if (cover.Clip == null || cover.Clip.FillContains(new Point(0, 0)) ||
                !cover.Clip.FillContains(new Point(cover.ActualWidth / 2, 1)))
                throw new Exception("Playlist cover must round the two top corners without clipping the center.");
            results.Add("PASS: the playlist cover has a rounded top clip");

            Navigate("settings");
            var language = Get<ComboBox>("LanguageBox");
            var originalLanguage = L.Language;
            var originalLocale = language.SelectedIndex;
            string authorId = CurrentQuoteAuthorId;
            string originalQuoteText = Get<TextBlock>("QuoteText").Text;
            var brands = new[] { "Pauselune", "月下小憩", "月のひと休み" };
            var labels = new[] { "Save settings", "保存设置", "設定を保存" };
            var titles = new[] { "Settings", "设置", "設定" };
            var localeTags = new[] { "en", "zh-CN", "ja" };
            var quoteTexts = new HashSet<string>();
            for (int i = 0; i < brands.Length; i++)
            {
                language.SelectedIndex = i;
                var root = (FrameworkElement)Window.Content;
                root.Measure(new Size(438, 724)); root.Arrange(new Rect(0, 0, 438, 724)); root.UpdateLayout();
                if (Window.Title != brands[i] || (string)Get<Button>("SettingsTab").Content != titles[i] ||
                    (string)Get<Button>("SaveSettings").Content != labels[i] ||
                    !String.Equals(Window.Language.IetfLanguageTag, localeTags[i], StringComparison.OrdinalIgnoreCase) ||
                    app.Store.Load().Language != (AppLanguage)i || CurrentQuoteAuthorId != authorId)
                    throw new Exception("Language change did not update and persist the interface.");
                if (!quoteTexts.Add(Get<TextBlock>("QuoteText").Text))
                    throw new Exception("Each language must show its own quote translation.");
            }
            language.SelectedIndex = originalLocale;
            if (L.Language != originalLanguage || Get<TextBlock>("QuoteText").Text != originalQuoteText)
                throw new Exception("Switching back did not restore the matching quote.");
            results.Add("PASS: all three interfaces, localized quotes and saved language");

            File.WriteAllLines(path, results);
        }
    }
}
