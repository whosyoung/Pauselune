using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Pauselune;

internal static class CoreTests
{
    private static int passed;
    private static string scratch;
    private static void Check(bool value, string message)
    { if (!value) throw new Exception(message); passed++; Console.WriteLine("PASS: " + message); }
    private static void Elapsed(Pomodoro timer, double seconds)
    { timer.Pause(); typeof(Pomodoro).GetField("accumulated", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(timer, seconds); }

    public static int Main()
    {
        scratch = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "..", "qa", "test-state-" + Guid.NewGuid().ToString("N"));
        try { Run().GetAwaiter().GetResult(); passed += RegressionTests.Run(); Console.WriteLine("\n" + passed + " assertions passed."); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    private static async Task Run()
    {
        var timer = new Pomodoro(25, 5);
        Check(timer.Phase == Phase.Work && timer.RemainingSeconds == 1500, "new session starts with a 25-minute work phase");
        timer.Start(); await Task.Delay(25); timer.Pause(); double stopped = timer.ElapsedSeconds;
        await Task.Delay(25); Check(Math.Abs(timer.ElapsedSeconds - stopped) < .001, "pause freezes elapsed time");
        timer.Start(); timer.Suspend(); double suspended = timer.ElapsedSeconds;
        await Task.Delay(25); Check(Math.Abs(timer.ElapsedSeconds - suspended) < .001 && timer.Running, "sleep suspends time without losing running intent");
        timer.Resume(); await Task.Delay(25); timer.Pause();
        Check(timer.ElapsedSeconds > suspended, "wake resumes a previously running timer");
        timer.Suspend(); timer.Resume(); Check(!timer.Running, "wake preserves a manually paused timer");
        Elapsed(timer, 1499); timer.Tick(); Check(timer.Phase == Phase.Work, "does not transition early");
        int changes = 0; timer.StageChanged += delegate { changes++; };
        Elapsed(timer, 1500); timer.Start(); timer.Tick();
        Check(timer.Phase == Phase.Break && timer.DurationSeconds == 300 && timer.Completed == 1 && timer.Running && changes == 1, "work completion automatically enters break and counts one round");
        Elapsed(timer, 300); timer.Tick(); Check(timer.Phase == Phase.Work && timer.Completed == 1, "break completion automatically starts next work phase");
        timer.Skip(); Check(timer.Phase == Phase.Break && timer.Completed == 1, "manual skip does not count an unfinished work phase");
        timer.BreakMinutes = 8; timer.Reset(); Check(timer.DurationSeconds == 480 && timer.ElapsedSeconds < .05, "reset applies new duration to the current phase");
        var numbers = new Pomodoro(25, 5);
        Check(numbers.IconMinutes(5) == 25, "five-minute numeric icon starts at 25");
        Elapsed(numbers, 299.9); Check(numbers.IconMinutes(5) == 25, "five-minute icon remains unchanged before its interval");
        Elapsed(numbers, 300); Check(numbers.IconMinutes(5) == 20, "five-minute icon updates to 20 exactly at interval");
        Elapsed(numbers, 601); Check(numbers.IconMinutes(5) == 15, "five-minute icon follows phase-aligned buckets");
        Elapsed(numbers, 60); Check(numbers.IconMinutes(1) == 24, "one-minute icon updates every minute");

        const string id = "37i9dQZF1DWWQRwui0ExPn";
        Check(Playlist.ParseId("https://open.spotify.com/playlist/" + id + "?si=abc") == id, "accepts Spotify playlist share links");
        Check(Playlist.ParseId("https://open.spotify.com/intl-zh/playlist/" + id) == id, "accepts localized Spotify playlist links");
        Check(Playlist.ParseId("spotify:playlist:" + id) == id, "accepts Spotify playlist URIs");
        bool rejected = false;
        try { Playlist.ParseId("https://open.spotify.com.evil.test/playlist/" + id); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "rejects a non-Spotify host instead of opening arbitrary links");
        rejected = false;
        try { Playlist.ParseId("https://open.spotify.com/track/" + id); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "rejects track links in the playlist field");

        var store = new Store(scratch); var settings = new Settings();
        settings.WorkMinutes = 35; settings.NumberIntervalMinutes = 5; settings.IconStyle = IconStyle.Minutes;
        settings.Playlists.Clear(); settings.Playlists.Add(new Playlist { Id = id, Name = "中文测试歌单", TrackUri = "spotify:track:track123", PositionMs = 92123, DurationMs = 240000 });
        settings.LastPlaylistId = id; settings.DeviceId = "desktop"; settings.ClientId = new string('a', 32);
        store.Save(settings); settings.Volume = 37; store.Save(settings);
        Settings loaded = store.Load();
        Check(loaded.Playlists.Count == 1 && loaded.Playlists[0].Name == "中文测试歌单", "custom playlist collection survives an application restart");
        Check(loaded.Playlists[0].TrackUri == "spotify:track:track123" && loaded.Playlists[0].PositionMs == 92123, "track identity and exact position survive restart");
        Check(loaded.WorkMinutes == 35 && loaded.NumberIntervalMinutes == 5 && loaded.IconStyle == IconStyle.Minutes && loaded.Volume == 37, "timer, style, numeric interval and volume survive restart");
        var credentials = new Tokens { AccessToken = "test-access", RefreshToken = "test-refresh", ExpiresUtc = DateTime.UtcNow.AddHours(1) };
        store.SaveTokens(credentials);
        Check(store.LoadTokens().RefreshToken == "test-refresh", "Windows DPAPI tokens can be restored by this user");
        Check(!System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(scratch, "spotify.dat"))).Contains("test-refresh"), "saved authorization is encrypted rather than plaintext");

        var playback = new Playback { ContextUri = "spotify:playlist:" + id, DeviceId = "desktop", TrackUri = "spotify:track:new123", Title = "下一首", PositionMs = 45678, DurationMs = 210000 };
        Check(SpotifyClient.Remember(settings, playback) && settings.Playlists[0].PositionMs == 45678, "remembers the matching playlist, track and offset");
        playback.DeviceId = "phone"; playback.PositionMs = 999;
        Check(!SpotifyClient.Remember(settings, playback) && settings.Playlists[0].PositionMs == 45678, "another device cannot overwrite this desktop's saved position");
        playback.DeviceId = "desktop"; playback.ContextUri = "spotify:album:unrelated";
        Check(!SpotifyClient.Remember(settings, playback), "unrelated contexts do not overwrite playlist bookmarks");

        var handler = new FakeHandler();
        using (var spotify = new SpotifyClient(store, settings, new HttpClient(handler)))
        {
            var devices = await spotify.GetDevicesAsync(); Check(devices.Count == 1 && devices[0].SupportsVolume, "reads available computer devices and volume support");
            await spotify.PlayAsync(settings.Playlists[0], devices[0]);
            var payload = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(handler.Bodies.Last());
            Check((string)payload["context_uri"] == "spotify:playlist:" + id && Convert.ToInt32(payload["position_ms"]) == 45678, "resume request includes the playlist context and exact saved milliseconds");
            Check(((Dictionary<string, object>)payload["offset"])["uri"].ToString() == "spotify:track:new123", "resume request identifies the saved song instead of restarting the playlist");
            await spotify.SetVolumeAsync(37, "desktop"); Check(handler.Paths.Last().Contains("volume_percent=37") && handler.Paths.Last().Contains("device_id=desktop"), "volume targets only the selected device");
            await spotify.SeekAsync(12345, "desktop"); Check(handler.Paths.Last().Contains("position_ms=12345"), "seeking sends the desired song offset");
            await spotify.PauseAsync("desktop"); Check(handler.Methods.Last() == "PUT" && handler.Paths.Last().Contains("/pause?device_id=desktop"), "exit can pause only the selected Spotify device");
            var state = await spotify.GetPlaybackAsync();
            Check(state.PositionMs == 63000 && state.Title == "Example" && state.ContextUri.EndsWith(id), "parses current track metadata and playback bookmark");
            int before = handler.Paths.Count; handler.Status = HttpStatusCode.Unauthorized;
            rejected = false; try { await spotify.GetDevicesAsync(); } catch (SpotifyException e) { rejected = e.Status == 401; }
            Check(rejected && handler.Paths.Count == before + 1, "authentication errors remain explicit without hidden retries");
        }
        store.DeleteTokens(); Check(store.LoadTokens() == null, "disconnect removes locally saved authorization");
        using (var one = TrayIcons.Render(IconStyle.Minutes, .5, 1, false, false, false, 32))
        using (var eighteen = TrayIcons.Render(IconStyle.Minutes, .5, 18, false, false, false, 32))
        {
            bool different = false;
            for (int x = 0; x < 32; x++) for (int y = 0; y < 32; y++) if (one.GetPixel(x, y) != eighteen.GetPixel(x, y)) different = true;
            Check(different, "numeric tray icon renders both digits for 18");
        }
        foreach (IconStyle style in Enum.GetValues(typeof(IconStyle)))
        using (var small = TrayIcons.Render(style, .7, 18, false, false, false, 16))
        {
            int visible = 0;
            for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) if (small.GetPixel(x, y).A > 100) visible++;
            Check(visible > 25, style + " remains visible at the smallest 16-pixel tray size");
        }
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly List<string> Paths = new List<string>();
        public readonly List<string> Methods = new List<string>();
        public readonly List<string> Bodies = new List<string>();
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri.PathAndQuery); Methods.Add(request.Method.Method);
            Bodies.Add(request.Content == null ? "" : await request.Content.ReadAsStringAsync());
            string body = "";
            if (request.RequestUri.AbsolutePath.EndsWith("/devices"))
                body = "{\"devices\":[{\"id\":\"desktop\",\"name\":\"My Computer\",\"type\":\"Computer\",\"supports_volume\":true,\"is_restricted\":false}]}";
            else if (request.RequestUri.AbsolutePath == "/v1/me/player")
                body = "{\"is_playing\":true,\"progress_ms\":63000,\"context\":{\"uri\":\"spotify:playlist:37i9dQZF1DWWQRwui0ExPn\"},\"device\":{\"id\":\"desktop\",\"volume_percent\":37,\"supports_volume\":true},\"item\":{\"uri\":\"spotify:track:example\",\"name\":\"Example\",\"duration_ms\":210000,\"artists\":[{\"name\":\"Artist\"}],\"album\":{\"images\":[]}}}";
            if (request.Method != HttpMethod.Get && Status == HttpStatusCode.OK) body = "opaque-control-ack";
            return new HttpResponseMessage(Status) { Content = new StringContent(body) };
        }
    }
}
