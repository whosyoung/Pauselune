using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Pauselune
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string data = Path.Combine(local, "Pauselune");
            string previous = Path.Combine(local, "Focus");
            if (!Directory.Exists(data) && File.Exists(Path.Combine(previous, "settings.json"))) data = previous;
            int index = Array.IndexOf(args, "--data-dir");
            if (index >= 0 && args.Length > index + 1) data = args[index + 1];
            bool preview = args.Length > 1 && args[0] == "--preview";
            bool smoke = args.Length > 1 && args[0] == "--smoke-test";
            try
            {
                if (preview || smoke)
                {
                    var qaApp = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var qa = new PauseluneApp(new Store(data), true);
                    if (preview) { qa.Panel.ExportPreviews(args[1]); qa.Dispose(); return 0; }
                    qa.Panel.SmokeTest(args[1]); qa.Dispose(); return 0;
                }
                bool first;
                using (var mutex = new Mutex(true, "Local\\Focus.Tray.Standalone", out first))
                {
                    if (!first) return 0;
                    var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var app = new PauseluneApp(new Store(data), false, desktopEffects: true))
                    {
                        application.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e) {
                            app.Status(L.Text("ActionFailed", e.Exception.Message), true); e.Handled = true;
                        };
                        application.Run();
                    }
                    mutex.ReleaseMutex();
                }
                return 0;
            }
            catch (Exception e)
            {
                if (preview || smoke) { File.WriteAllText(args[1] + ".error.txt", e.ToString()); return 1; }
                MessageBox.Show(L.Text("StartupFailed", e.Message, data), L.Brand, MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }

    public sealed class PauseluneApp : IDisposable
    {
        public Store Store { get; private set; }
        public Settings Settings { get; private set; }
        public Pomodoro Timer { get; private set; }
        public SpotifyClient Spotify { get; private set; }
        public Panel Panel { get; private set; }
        public Playback Playback { get { return playbackState.Current; } }
        public bool SwitchingTrack { get { return playbackState.Switching; } }
        public bool Busy { get; private set; }
        public bool Exiting { get; private set; }
        private Forms.NotifyIcon tray;
        private System.Drawing.Icon icon;
        private DispatcherTimer ticker;
        private bool light;
        private bool pollEnabled;
        private DateTime nextPoll;
        private int iconSecond = -1;
        private int numericBucket = -1;
        private bool systemSuspended;
        private readonly bool qa;
        private readonly FocusDesktop desktop;
        private readonly PhaseSounds sounds;
        private Playback breakPause;
        private readonly PlaybackState playbackState = new PlaybackState();
        private readonly SemaphoreSlim musicGate = new SemaphoreSlim(1, 1);

        public PauseluneApp(Store store, bool qa, System.Net.Http.HttpClient http = null, bool desktopEffects = false)
        {
            this.qa = qa; Store = store; Settings = store.Load();
            L.Language = Settings.Language;
            Timer = new Pomodoro(Settings.WorkMinutes, Settings.BreakMinutes);
            if (Settings.BlockedApps == null) Settings.BlockedApps = new System.Collections.Generic.List<string>();
            Spotify = new SpotifyClient(Store, Settings, http);
            sounds = new PhaseSounds(delegate(string error) { Status(error, true); });
            Panel = new Panel(this);
            Timer.StageChanged += OnStageChanged;
            Timer.Start();
            light = TrayIcons.LightTaskbar();
            if (qa) return;
            RememberQuote(Panel.CurrentQuoteAuthorId);
            if (desktopEffects) desktop = new FocusDesktop(Settings, ShowPanel);
            tray = new Forms.NotifyIcon(); // Empty Text deliberately disables the hover tooltip.
            tray.MouseUp += delegate(object sender, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Right && !Exiting)
                { if (Panel.Window.IsVisible) Panel.Window.Hide(); else ShowPanel(); }
            };
            RefreshIcon(true); tray.Visible = true;
            SystemEvents.PowerModeChanged += OnPowerMode;
            SystemEvents.UserPreferenceChanged += OnPreferences;
            SystemEvents.SessionEnding += OnSessionEnding;
            ticker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            ticker.Tick += async delegate { await TickAsync(); };
            ticker.Start();
            pollEnabled = Spotify.Connected;
            nextPoll = DateTime.UtcNow.AddSeconds(10);
            // Run after the WPF message loop installs its synchronization context.
            // Starting async playback in the constructor resumes on a worker thread.
            if (desktop != null)
                Panel.Window.Dispatcher.BeginInvoke(new Action(delegate { UpdateDesktop(true, true); }));
            if (Spotify.Connected) Panel.Window.Dispatcher.BeginInvoke(new Action(BeginStartupMusic));
            else Panel.SetFooter("MusicNotConnected");
        }

        private async void BeginStartupMusic()
        {
            await MusicAction(async delegate {
                if (!Timer.Running || Timer.Phase != Phase.Work) return;
                var last = Settings.Playlists.FirstOrDefault(p => p.Id == Settings.LastPlaylistId);
                if (last == null) { Panel.SetFooter("MusicChoosePlaylist"); return; }
                await PlayPlaylist(last);
            });
        }

        private async Task TickAsync()
        {
            if (Exiting || systemSuspended) return;
            Timer.Tick(); RefreshIcon(false); UpdateDesktop(false, false);
            if (Panel.Window.IsVisible) Panel.UpdateTime();
            if (!Busy && pollEnabled && Spotify.Connected && DateTime.UtcNow >= nextPoll)
            {
                nextPoll = DateTime.UtcNow.AddSeconds(10);
                await MusicAction(RefreshPlayback);
            }
        }

        public void ShowPanel()
        {
            var cursor = Forms.Cursor.Position;
            var screen = Forms.Screen.FromPoint(cursor).WorkingArea;
            IntPtr hwnd = new WindowInteropHelper(Panel.Window).EnsureHandle();
            var source = HwndSource.FromHwnd(hwnd);
            Matrix fromPixels = source.CompositionTarget.TransformFromDevice;
            Point start = fromPixels.Transform(new Point(screen.Left, screen.Top));
            Point end = fromPixels.Transform(new Point(screen.Right, screen.Bottom));
            Point mouse = fromPixels.Transform(new Point(cursor.X, cursor.Y));
            Panel.Window.Height = Math.Min(724, end.Y - start.Y - 16);
            Panel.Window.Left = Math.Max(start.X + 8, Math.Min(end.X - Panel.Window.Width - 8, mouse.X - Panel.Window.Width + 20));
            Panel.Window.Top = Math.Max(start.Y + 8, Math.Min(end.Y - Panel.Window.Height - 8,
                mouse.Y > (start.Y + end.Y) / 2 ? end.Y - Panel.Window.Height - 8 : mouse.Y + 12));
            Panel.UpdateTime(); Panel.UpdatePlayback();
            Panel.Window.Show(); Panel.Window.Activate();
        }

        public async Task ToggleTimer()
        {
            Timer.Toggle();
            bool running = Timer.Running;
            if (running && desktop != null && Settings.MinimizeOnStart) Panel.Window.Hide();
            UpdateDesktop(running, true);
            Panel.UpdateTime(); RefreshIcon(true);
            if (Spotify.Connected)
                await MusicAction(async delegate {
                    if (running != Timer.Running) return;
                    if (!running) await SetMusicPlaying(false);
                    else if (Timer.Phase == Phase.Work)
                    {
                        if (breakPause == null) await SetMusicPlaying(true);
                        else await ApplyPhaseMusic(Phase.Work);
                    }
                });
        }
        public void SkipTimer() { Timer.Skip(); Panel.UpdateTime(); RefreshIcon(true); }
        public void ResetTimer() { Timer.Reset(); Panel.UpdateTime(); RefreshIcon(true); }

        public void UpdateDesktop(bool entering, bool refresh)
        {
            if (desktop != null) desktop.Update(Timer, entering, refresh);
        }

        internal void ChangeLanguage(AppLanguage language)
        {
            if (language == L.Language) return;
            L.Language = language;
            Settings.Language = L.Language;
            Store.Save(Settings);
            Panel.RefreshLocale();
            UpdateDesktop(false, true);
        }

        internal void RememberQuote(string author)
        {
            if (!qa) { Settings.LastQuoteAuthor = author; Store.Save(Settings); }
        }

        internal void PreviewSound(AlertSound sound, string file) { sounds.Play(sound, file); }
        internal void StopSound() { sounds.Stop(); }

        private async void OnStageChanged()
        {
            RefreshIcon(true);
            if (Timer.Phase == Phase.Work) Panel.NextQuote();
            if (Exiting || !Timer.Running) return;
            var phase = Timer.Phase;
            if (!qa) NotifyPhase(phase);
            if (Spotify.Connected)
                await MusicAction(async delegate {
                    if (Timer.Running && Timer.Phase == phase) await ApplyPhaseMusic(phase);
                });
        }

        private void NotifyPhase(Phase phase)
        {
            string title = Timer.Phase == Phase.Work ? L.Text("StartFocus") : L.Text("BreakNoticeTitle");
            string message = Timer.Phase == Phase.Work ? L.Text("WorkNotice", Settings.WorkMinutes) : L.Text("BreakNotice", Settings.BreakMinutes);
            if (Settings.Notify) tray.ShowBalloonTip(4000, title, message, Forms.ToolTipIcon.None);
            if (Settings.Sound)
                sounds.Play(phase == Phase.Work ? Settings.WorkSound : Settings.BreakSound,
                            phase == Phase.Work ? Settings.WorkSoundFile : Settings.BreakSoundFile);
        }

        private async Task ApplyPhaseMusic(Phase phase)
        {
            if (phase == Phase.Break)
            {
                if (breakPause != null) return;
                await RefreshPlayback();
                var current = Playback;
                if (current == null || !current.Playing || current.DeviceId != Settings.DeviceId) return;
                await SetMusicPlaying(false);
                breakPause = current;
                return;
            }

            var paused = breakPause;
            if (paused == null) return;
            var remote = await Spotify.GetPlaybackAsync();
            if (remote == null || remote.Playing || remote.DeviceId != Settings.DeviceId ||
                remote.DeviceId != paused.DeviceId || remote.TrackUri != paused.TrackUri ||
                remote.ContextUri != paused.ContextUri)
            {
                breakPause = null;
                return;
            }
            playbackState.Accept(remote, DateTime.UtcNow);
            await SetMusicPlaying(true);
            breakPause = null;
        }

        public void RefreshIcon(bool force)
        {
            if (tray == null) return;
            int second = (int)Timer.RemainingSeconds;
            int bucket = Timer.IconMinutes(Settings.NumberIntervalMinutes);
            if (!force && (Settings.IconStyle == IconStyle.Minutes ? numericBucket == bucket : iconSecond == second)) return;
            iconSecond = second; numericBucket = bucket;
            var fresh = TrayIcons.Create(Settings.IconStyle, Timer.Fraction, bucket, Timer.Phase == Phase.Break, !Timer.Running, light);
            tray.Icon = fresh;
            if (icon != null) icon.Dispose(); icon = fresh;
        }

        public void SaveSettings(int work, int rest, int interval, IconStyle style, bool notify, bool sound)
        {
            Settings.WorkMinutes = work; Settings.BreakMinutes = rest;
            Settings.NumberIntervalMinutes = interval; Settings.IconStyle = style;
            Settings.Notify = notify; Settings.Sound = sound;
            Timer.WorkMinutes = work; Timer.BreakMinutes = rest;
            Store.Save(Settings); RefreshIcon(true); Panel.UpdateTime();
            Status(L.Text("SettingsSaved"), false);
        }

        public async Task MusicAction(Func<Task> action)
        {
            if (Exiting) return;
            await musicGate.WaitAsync();
            if (Exiting) { musicGate.Release(); return; }
            Busy = true; Panel.SetMusicBusy(true);
            try
            {
                await action();
                pollEnabled = Spotify.Connected;
                nextPoll = DateTime.UtcNow.AddSeconds(playbackState.Pending ? 1 : 10);
            }
            catch (Exception e)
            {
                pollEnabled = false;
                Status(MusicError(e), true);
                Panel.SetFooter("SyncPaused");
            }
            finally { Busy = false; Panel.SetMusicBusy(false); Panel.UpdateConnection(); musicGate.Release(); }
        }

        public static string MusicError(Exception e)
        {
            if (e is System.Net.Http.HttpRequestException || e is System.Net.WebException)
                return L.Text("SpotifyNetwork");
            if (e is TaskCanceledException) return L.Text("SpotifyTimeout");
            return e.Message;
        }

        public async Task RefreshPlayback()
        {
            Playback remote = await Spotify.GetPlaybackAsync();
            if (playbackState.Accept(remote, DateTime.UtcNow))
                Status(L.Text("SpotifyStale"), true);
            if (SpotifyClient.Remember(Settings, Playback)) Store.Save(Settings);
            Panel.UpdatePlayback();
        }

        public async Task PlayPlaylist(Playlist playlist)
        {
            breakPause = null;
            if (!Spotify.Connected) { Panel.Navigate("settings"); throw new InvalidOperationException(L.Text("ConnectBeforePlaylist")); }
            // On startup keep the saved exit bookmark; do not replace it with Spotify's current external state.
            if (Playback != null) await RefreshPlayback();
            Device device = await Spotify.ResolveDeviceAsync();
            await Spotify.PlayAsync(playlist, device);
            playbackState.StartPlaylist(playlist, device, Settings.Volume, DateTime.UtcNow);
            Panel.UpdatePlayback();
            Settings.LastPlaylistId = playlist.Id; Store.Save(Settings);
            if (device.SupportsVolume) await Spotify.SetVolumeAsync(Settings.Volume, device.Id);
            Panel.RenderPlaylists();
            Panel.SetFooter("PlayingSpotify");
        }

        public async Task ToggleMusic()
        {
            breakPause = null;
            if (!Spotify.Connected) { Panel.Navigate("settings"); throw new InvalidOperationException(L.Text("ConnectInSettings")); }
            if (Playback == null) await RefreshPlayback();
            await SetMusicPlaying(!(Playback != null && Playback.DeviceId == Settings.DeviceId && Playback.Playing));
        }

        public async Task SetMusicPlaying(bool playing)
        {
            if (Playback == null) await RefreshPlayback();
            if (Playback != null && Playback.DeviceId == Settings.DeviceId)
            {
                if (playing) await Spotify.ResumeAsync(Settings.DeviceId); else await Spotify.PauseAsync(Settings.DeviceId);
                playbackState.SetPlaying(playing, DateTime.UtcNow);
                SpotifyClient.Remember(Settings, Playback); Store.Save(Settings); Panel.UpdatePlayback();
            }
            else if (playing)
            {
                var last = Settings.Playlists.FirstOrDefault(p => p.Id == Settings.LastPlaylistId);
                if (last == null) throw new InvalidOperationException(L.Text("ChoosePlaylist"));
                await PlayPlaylist(last);
            }
        }

        public async Task ChangeTrack(bool next)
        {
            breakPause = null;
            if (Playback == null) await RefreshPlayback();
            Device device = await Spotify.ResolveDeviceAsync();
            if (Playback == null || Playback.DeviceId != device.Id)
                throw new InvalidOperationException(L.Text("PlayBeforeSwitch"));
            if (next) await Spotify.NextAsync(device.Id); else await Spotify.PreviousAsync(device.Id);
            playbackState.ChangeTrack(DateTime.UtcNow); Panel.UpdatePlayback();
        }

        public async Task SetVolume(int volume)
        {
            Settings.Volume = volume; Store.Save(Settings);
            if (!Spotify.Connected) return;
            Device device = await Spotify.ResolveDeviceAsync();
            if (!device.SupportsVolume) throw new InvalidOperationException(L.Text("VolumeUnsupported"));
            await Spotify.SetVolumeAsync(volume, device.Id);
            playbackState.SetVolume(volume, DateTime.UtcNow); Panel.UpdatePlayback();
        }

        public async Task Seek(int position)
        {
            if (Playback == null || Playback.DeviceId != Settings.DeviceId) return;
            await Spotify.SeekAsync(position, Settings.DeviceId);
            playbackState.Seek(position, DateTime.UtcNow);
            SpotifyClient.Remember(Settings, Playback); Store.Save(Settings); Panel.UpdatePlayback();
        }

        public async Task AddPlaylist(string link, string name)
        {
            string id = Playlist.ParseId(link);
            if (Settings.Playlists.Any(p => p.Id == id)) throw new ArgumentException(L.Text("DuplicatePlaylist"));
            var playlist = new Playlist { Id = id, NamedByUser = !String.IsNullOrWhiteSpace(name), Name = String.IsNullOrWhiteSpace(name) ? L.Text("FallbackPlaylist", id.Substring(18)) : name.Trim() };
            Settings.Playlists.Add(playlist); Store.Save(Settings); Panel.RenderPlaylists(); Panel.FinishAdd();
            if (Spotify.Connected)
            {
                // The link is already persisted even if Spotify denies metadata access.
                try
                {
                    Playlist metadata = await Spotify.GetPlaylistAsync(id);
                    playlist.CoverUrl = metadata.CoverUrl;
                    if (String.IsNullOrWhiteSpace(name)) playlist.Name = metadata.Name;
                    Store.Save(Settings); Panel.RenderPlaylists();
                }
                catch (SpotifyException e) { Status(L.Text("PlaylistMetadataFailed", e.Message), true); return; }
            }
            Status(L.Text("PlaylistSaved"), false);
        }

        public async Task SyncPlaylists()
        {
            var remote = await Spotify.GetUserPlaylistsAsync();
            int added = SpotifyClient.MergeLibrary(Settings, remote);
            Store.Save(Settings);
            Panel.RenderPlaylists();
            Status(L.Text("PlaylistsSynced", remote.Count, added), false);
        }

        public async Task SaveCurrentPlaylist()
        {
            await RefreshPlayback();
            if (Playback == null || String.IsNullOrEmpty(Playback.ContextUri) || !Playback.ContextUri.StartsWith("spotify:playlist:"))
                throw new InvalidOperationException(L.Text("NoCurrentPlaylist"));
            string id = Playlist.ParseId(Playback.ContextUri);
            if (Settings.Playlists.Any(p => p.Id == id))
            { SpotifyClient.Remember(Settings, Playback); Store.Save(Settings); Panel.RenderPlaylists(); Status(L.Text("BookmarkUpdated"), false); return; }
            await AddPlaylist(Playback.ContextUri, "");
            SpotifyClient.Remember(Settings, Playback); Store.Save(Settings); Panel.RenderPlaylists();
        }

        public void RemovePlaylist(Playlist playlist)
        {
            Settings.Playlists.Remove(playlist);
            if (Settings.LastPlaylistId == playlist.Id) Settings.LastPlaylistId = null;
            Store.Save(Settings); Panel.RenderPlaylists();
            Status(L.Text("PlaylistRemoved"), false);
        }

        public void Status(string message, bool error) { Panel.SetStatus(message, error); }

        private void OnPowerMode(object sender, PowerModeChangedEventArgs e)
        {
            Application.Current.Dispatcher.Invoke(new Action(delegate {
                if (e.Mode == PowerModes.Suspend) { systemSuspended = true; Timer.Suspend(); }
                if (e.Mode == PowerModes.Resume)
                {
                    Timer.Resume(); systemSuspended = false;
                    if (Playback != null) Playback.ObservedUtc = DateTime.UtcNow;
                    nextPoll = DateTime.UtcNow;
                    RefreshIcon(true);
                }
            }));
        }
        private void OnPreferences(object sender, UserPreferenceChangedEventArgs e)
        { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { light = TrayIcons.LightTaskbar(); RefreshIcon(true); })); }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            // Windows shutdown does not allow an interactive async exit; keep the latest observed point.
            Application.Current.Dispatcher.Invoke(new Action(delegate {
                if (Playback != null && !systemSuspended) Playback.PositionMs = Playback.CurrentPositionMs;
                SpotifyClient.Remember(Settings, Playback); Store.Save(Settings);
            }));
        }

        public async Task ExitAsync()
        {
            if (Exiting) return;
            if (Busy) { Status(L.Text("WaitToQuit"), false); return; }
            Exiting = true; if (ticker != null) ticker.Stop(); Timer.Pause(); UpdateDesktop(false, true);
            try
            {
                if (Spotify.Connected)
                {
                    Playback current = await Spotify.GetPlaybackAsync();
                    playbackState.Accept(current, DateTime.UtcNow);
                    if (current != null && current.DeviceId == Settings.DeviceId)
                    {
                        if (current.Playing) await Spotify.PauseAsync(Settings.DeviceId);
                        playbackState.SetPlaying(false, DateTime.UtcNow);
                        // Query after pausing to save the actual stopped position, not an old poll.
                        Playback stopped = await Spotify.GetPlaybackAsync();
                        if (stopped == null) throw new InvalidOperationException(L.Text("NoFinalPosition"));
                        playbackState.Accept(stopped, DateTime.UtcNow);
                        SpotifyClient.Remember(Settings, Playback);
                    }
                }
                Store.Save(Settings);
            }
            catch (Exception e)
            {
                Exiting = false; if (ticker != null) ticker.Start();
                Status(L.Text("ExitFailed", MusicError(e)), true);
                Panel.AllowLocalExit(); if (!Panel.Window.IsVisible) ShowPanel(); return;
            }
            Application.Current.Shutdown();
        }

        public void ExitLocally()
        {
            // Explicit user choice after an API failure; no silent fallback.
            if (Playback != null && !systemSuspended) Playback.PositionMs = Playback.CurrentPositionMs;
            SpotifyClient.Remember(Settings, Playback); Store.Save(Settings);
            Application.Current.Shutdown();
        }

        public void Dispose()
        {
            if (ticker != null) ticker.Stop();
            SystemEvents.PowerModeChanged -= OnPowerMode; SystemEvents.UserPreferenceChanged -= OnPreferences; SystemEvents.SessionEnding -= OnSessionEnding;
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (icon != null) icon.Dispose();
            if (desktop != null) desktop.Dispose();
            sounds.Dispose();
            Spotify.Dispose();
            Panel.Close();
        }
    }
}
