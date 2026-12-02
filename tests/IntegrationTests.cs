using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Pauselune;

internal static class IntegrationTests
{
    private const string Id = "0000000000000000000001";
    private static int count;
    private static void Check(bool ok, string message)
    { if (!ok) throw new Exception(message); count++; Console.WriteLine("PASS: " + message); }

    private static void Wait(Task task)
    {
        if (!task.IsCompleted)
        {
            var frame = new DispatcherFrame();
            task.ContinueWith(delegate { Application.Current.Dispatcher.BeginInvoke(new Action(delegate { frame.Continue = false; })); });
            Dispatcher.PushFrame(frame);
        }
        task.GetAwaiter().GetResult();
    }
    private static void WaitForControl(PauseluneApp app)
    {
        if (!app.Busy) return;
        var frame = new DispatcherFrame(); DateTime limit = DateTime.UtcNow.AddSeconds(3);
        var ticks = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        ticks.Tick += delegate { if (!app.Busy || DateTime.UtcNow >= limit) { ticks.Stop(); frame.Continue = false; } };
        ticks.Start(); Dispatcher.PushFrame(frame);
        if (app.Busy) throw new Exception("Music control did not finish in the test.");
    }

    public static void Run(string directory)
    {
        var store = new Store(directory);
        var settings = new Settings { DeviceId = "desktop", ClientId = new string('a', 32), LastPlaylistId = Id };
        settings.Playlists.Clear();
        settings.Playlists.Add(new Playlist { Id = Id, Name = "我的自定义名称", NamedByUser = true, TrackUri = "spotify:track:old", PositionMs = 63000, DurationMs = 240000 });
        store.Save(settings);
        store.SaveTokens(new Tokens { AccessToken = "fake", RefreshToken = "fake", ExpiresUtc = DateTime.UtcNow.AddHours(1) });
        var handler = new Fixture();
        SynchronizationContext previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Application.Current.Dispatcher));
        try
        {
            using (var app = new PauseluneApp(store, true, new HttpClient(handler)))
            {
                Wait(app.RefreshPlayback());
                Slider volume = (Slider)app.Panel.Window.FindName("VolumeSlider");
                Slider seek = (Slider)app.Panel.Window.FindName("SeekSlider");
                Wait(app.SetVolume(20)); Wait(app.RefreshPlayback());
                Check(app.Playback.Volume == 20 && (int)volume.Value == 20, "real volume slider stays at 20 when Spotify still reports 40");
                handler.BlockVolume = new TaskCompletionSource<bool>();
                Task volumeCommand = app.MusicAction(async delegate { await app.SetVolume(25); });
                Task pauseTimer = app.ToggleTimer();
                Check(!app.Timer.Running, "timer pauses immediately while a music command is in flight");
                handler.BlockVolume.SetResult(true);
                Wait(Task.WhenAll(volumeCommand, pauseTimer)); handler.BlockVolume = null;
                Check(handler.Paths.Any(p => p.Contains("/pause?")) && !app.Playback.Playing, "pause requested during another command is queued and reaches Spotify");
                Wait(app.RefreshPlayback());
                Check(!app.Playback.Playing && ((Button)app.Panel.Window.FindName("MusicToggle")).Content.ToString() == "\uE768", "real pause button cannot bounce back to playing after a stale read");
                Wait(app.ToggleTimer());
                Check(app.Timer.Running && app.Playback.Playing && handler.Paths.Last().Contains("/play?"), "timer continue resumes Spotify playback without rebuilding its playlist");
                var toggle = (Button)app.Panel.Window.FindName("MusicToggle");
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitForControl(app);
                Check(!app.Playback.Playing && toggle.Content.ToString() == "\uE768", "music-page pause button updates immediately after a non-JSON success acknowledgement");
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitForControl(app);
                Check(app.Playback.Playing && toggle.Content.ToString() == "\uE769", "music-page resume button updates without a second user action");
                Wait(app.Seek(120000)); Wait(app.RefreshPlayback());
                Check(app.Playback.PositionMs >= 120000 && seek.Value >= 120000, "real seek slider stays at the requested position after a stale read");
                handler.Volume = 25; handler.Position = 120500;
                Wait(app.RefreshPlayback());
                Wait(app.ChangeTrack(true)); Wait(app.RefreshPlayback());
                Check(app.SwitchingTrack && ((TextBlock)app.Panel.Window.FindName("TrackTitle")).Text == "Changing tracks…", "track switch displays a pending title rather than restoring old song metadata");
                handler.Track = "spotify:track:new"; handler.Position = 0;
                Wait(app.RefreshPlayback());
                Check(!app.SwitchingTrack && app.Playback.TrackUri == handler.Track, "new track appears on confirmation without requiring another user action");
                int savedPosition = app.Settings.Playlists[0].PositionMs;
                Wait(app.SyncPlaylists());
                Check(app.Settings.Playlists.Count == 3 && handler.Paths.Any(p => p.Contains("me/playlists?limit=50&offset=2")), "account sync follows pagination and imports all playlist pages");
                Check(app.Settings.Playlists[0].Name == "我的自定义名称" && app.Settings.Playlists[0].PositionMs == savedPosition, "account sync preserves custom names and existing playback bookmarks");
                Check(store.Load().Playlists.Count == 3, "imported account playlists survive an application restart");
                Check(!handler.Paths.Any(p => p.Contains("/v1/playlists/")), "account sync does not fail first on unrelated curated playlist metadata");
                string quote = ((TextBlock)app.Panel.Window.FindName("QuoteText")).Text;
                ((Button)app.Panel.Window.FindName("NextQuote")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(((TextBlock)app.Panel.Window.FindName("QuoteText")).Text != quote, "change quote button updates the Chinese sentence");
                app.Panel.UpdateTime();
                Check(((TextBlock)app.Panel.Window.FindName("QuoteText")).Text != quote, "timer redraw does not reset the chosen quote");
                for (int i = 0; i < 100; i++)
                {
                    string previousAuthor = app.Panel.CurrentQuoteAuthorId;
                    app.Panel.NextQuote();
                    if (app.Panel.CurrentQuoteAuthorId == previousAuthor) throw new Exception("Adjacent authors repeated.");
                }
                Check(true, "100 quote changes avoid repeating the previous author");

                handler.Playing = true;
                Wait(app.RefreshPlayback());
                int firstPause = handler.Paths.Count(p => p.Contains("/pause?"));
                app.SkipTimer(); WaitForControl(app);
                Check(app.Timer.Phase == Phase.Break && !app.Playback.Playing &&
                    handler.Paths.Count(p => p.Contains("/pause?")) == firstPause + 1, "entering a break pauses Spotify once");
                handler.Playing = false;
                int firstResume = handler.Paths.Count(p => p.Contains("/play?"));
                app.SkipTimer(); WaitForControl(app);
                Check(app.Timer.Phase == Phase.Work && app.Playback.Playing &&
                    handler.Paths.Count(p => p.Contains("/play?")) == firstResume + 1, "next work phase resumes the same Spotify track without restarting it");
                handler.Playing = true;
                app.SkipTimer(); WaitForControl(app);
                handler.Playing = false;
                handler.Track = "spotify:track:manual";
                int manualResume = handler.Paths.Count(p => p.Contains("/play?"));
                app.SkipTimer(); WaitForControl(app);
                Check(handler.Paths.Count(p => p.Contains("/play?")) == manualResume, "a track selected during the break is left alone");

                Wait(app.RefreshPlayback());
                int alreadyPaused = handler.Paths.Count(p => p.Contains("/pause?"));
                app.SkipTimer(); WaitForControl(app);
                app.SkipTimer(); WaitForControl(app);
                Check(handler.Paths.Count(p => p.Contains("/pause?")) == alreadyPaused &&
                    handler.Paths.Count(p => p.Contains("/play?")) == manualResume, "a manually paused track stays paused across both phases");
            }
        }
        finally { SynchronizationContext.SetSynchronizationContext(previous); }
        Console.WriteLine(count + " controller/UI regression assertions passed.");
    }

    internal sealed class Fixture : HttpMessageHandler
    {
        public int Volume = 40;
        public int Position = 63000;
        public string Track = "spotify:track:old";
        public TaskCompletionSource<bool> BlockVolume;
        public int Latency = 0;
        public bool Playing = true;
        public readonly List<string> Paths = new List<string>();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string path = request.RequestUri.PathAndQuery; Paths.Add(path);
            if (Latency > 0) await Task.Delay(Latency);
            object response = null;
            if (path.Contains("/volume?") && BlockVolume != null) await BlockVolume.Task;
            if (request.Method == HttpMethod.Get && path.StartsWith("/v1/me/player/devices"))
                response = new { devices = new[] { new { id = "desktop", name = "Computer", type = "Computer", supports_volume = true, is_restricted = false } } };
            else if (request.Method == HttpMethod.Get && path == "/v1/me/player")
                response = new { is_playing = Playing, progress_ms = Position, context = new { uri = "spotify:playlist:" + Id },
                    device = new { id = "desktop", volume_percent = Volume, supports_volume = true },
                    item = new { uri = Track, name = Track.EndsWith("old") ? "Old song" : "New song", duration_ms = 240000,
                        artists = new[] { new { name = "Artist" } }, album = new { images = new object[0] } } };
            else if (request.Method == HttpMethod.Get && path.StartsWith("/v1/me/playlists"))
            {
                if (path.EndsWith("offset=0")) response = new { items = new[] {
                    new { id = Id, name = "Remote name", images = new object[0] },
                    new { id = "0000000000000000000002", name = "Second playlist", images = new object[0] }
                }, next = "https://api.spotify.com/v1/me/playlists?offset=2" };
                else response = new { items = new[] { new { id = "0000000000000000000003", name = "Third playlist", images = new object[0] } }, next = (string)null };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(request.Method != HttpMethod.Get ? "opaque-control-ack" : response == null ? "" : json.Serialize(response)) };
        }
    }
}
