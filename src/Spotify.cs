using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;

namespace Pauselune
{
    public sealed class SpotifyException : Exception
    {
        public int Status { get; private set; }
        public SpotifyException(int status, string message) : base(message) { Status = status; }
    }

    internal static class Json
    {
        public static Dictionary<string, object> Object(object value) { return value as Dictionary<string, object>; }
        public static object Get(object obj, string key)
        {
            var d = Object(obj); object value;
            return d != null && d.TryGetValue(key, out value) ? value : null;
        }
        public static string Text(object obj, string key) { return Convert.ToString(Get(obj, key)); }
        public static int Number(object obj, string key) { return Convert.ToInt32(Get(obj, key)); }
        public static bool Bool(object obj, string key) { return Convert.ToBoolean(Get(obj, key)); }
        public static object[] Array(object obj, string key) { return Get(obj, key) as object[] ?? new object[0]; }
    }

    public sealed class Device
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool SupportsVolume { get; set; }
        public bool IsComputer { get; set; }
        public override string ToString() { return Name; }
    }

    public sealed class Playback
    {
        public string ContextUri { get; set; }
        public string TrackUri { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        internal string TitleKey { get; set; }
        internal string ArtistKey { get; set; }
        public string DisplayTitle { get { return TitleKey == null ? Title : L.Text(TitleKey); } }
        public string DisplayArtist { get { return ArtistKey == null ? Artist : L.Text(ArtistKey); } }
        public string CoverUrl { get; set; }
        public int PositionMs { get; set; }
        public int DurationMs { get; set; }
        public bool Playing { get; set; }
        public string DeviceId { get; set; }
        public int Volume { get; set; }
        public bool SupportsVolume { get; set; }
        public DateTime ObservedUtc { get; set; }
        public int CurrentPositionMs
        {
            get { int value = PositionMs + (Playing ? (int)(DateTime.UtcNow - ObservedUtc).TotalMilliseconds : 0); return DurationMs > 0 ? Math.Min(DurationMs, value) : value; }
        }
    }

    public sealed class SpotifyClient : IDisposable
    {
        public const string RedirectUri = "http://127.0.0.1:43821/callback";
        private readonly Store store;
        private readonly Settings settings;
        private readonly HttpClient http;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly SemaphoreSlim tokenGate = new SemaphoreSlim(1, 1);
        private Tokens tokens;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private CancellationTokenSource authorization;
        public bool Connected { get { return tokens != null; } }
        public bool Authorizing { get { return authorization != null; } }
        public void CancelAuthorization() { if (authorization != null) authorization.Cancel(); }

        public SpotifyClient(Store store, Settings settings, HttpClient http = null)
        {
            this.store = store; this.settings = settings;
            this.http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            tokens = store.LoadTokens();
        }

        public async Task AuthorizeAsync(string clientId)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(clientId ?? "", "^[A-Fa-f0-9]{32}$"))
                throw new ArgumentException(L.Text("BadClientId"));
            string verifier = RandomString(48), state = RandomString(24);
            string challenge;
            using (var sha = SHA256.Create()) challenge = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            var listener = new TcpListener(IPAddress.Loopback, 43821);
            listener.Start();
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
            {
                authorization = timeout;
                timeout.CancelAfter(TimeSpan.FromMinutes(3));
                using (timeout.Token.Register(listener.Stop))
                {
                    try
                    {
                        string url = "https://accounts.spotify.com/authorize?" + Query(new Dictionary<string, string> {
                            { "client_id", clientId }, { "response_type", "code" }, { "redirect_uri", RedirectUri },
                            { "scope", "user-read-playback-state user-modify-playback-state playlist-read-private playlist-read-collaborative" },
                            { "code_challenge_method", "S256" }, { "code_challenge", challenge }, { "state", state }
                        });
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                        string code;
                        using (TcpClient connection = await listener.AcceptTcpClientAsync())
                        using (NetworkStream stream = connection.GetStream())
                        using (var cancelRead = timeout.Token.Register(connection.Close))
                        using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
                        {
                            string request = await reader.ReadLineAsync();
                            string header;
                            do { header = await reader.ReadLineAsync(); } while (!String.IsNullOrEmpty(header));
                            string target = request == null ? "" : request.Split(' ').ElementAtOrDefault(1);
                            Uri callback;
                            if (!Uri.TryCreate("http://127.0.0.1:43821" + target, UriKind.Absolute, out callback) || callback.AbsolutePath != "/callback")
                                throw new InvalidOperationException(L.Text("BadCallback"));
                            var query = HttpUtility.ParseQueryString(callback.Query);
                            bool valid = query["state"] == state && !String.IsNullOrEmpty(query["code"]);
                            string message = valid ? L.Text("AuthReceived") : L.Text("AuthNotReceived");
                            string brand = HttpUtility.HtmlEncode(L.Brand);
                            byte[] body = Encoding.UTF8.GetBytes("<!doctype html><html lang='" + L.Tag +
                                "'><meta charset='utf-8'><title>" + brand + "</title><body style='background:#142326;color:#dcf5ec;font:20px Segoe UI;padding:64px'><h1>" + brand +
                                "</h1><p>" + HttpUtility.HtmlEncode(message) + "</p></body></html>");
                            byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 " + (valid ? "200 OK" : "400 Bad Request") + "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                            await stream.WriteAsync(response, 0, response.Length);
                            await stream.WriteAsync(body, 0, body.Length);
                            if (!valid) throw new InvalidOperationException(L.Text("AuthRejected"));
                            code = query["code"];
                        }
                        var result = await TokenRequest(new Dictionary<string, string> {
                            { "client_id", clientId }, { "grant_type", "authorization_code" },
                            { "code", code }, { "redirect_uri", RedirectUri }, { "code_verifier", verifier }
                        });
                        tokens = ReadTokens(result, null);
                        settings.ClientId = clientId;
                        store.SaveTokens(tokens); store.Save(settings);
                    }
                    catch (Exception e)
                    {
                        if (timeout.IsCancellationRequested) throw new OperationCanceledException(L.Text("AuthTimedOut"), e);
                        throw;
                    }
                    finally { listener.Stop(); authorization = null; }
                }
            }
        }

        public void Disconnect() { tokens = null; store.DeleteTokens(); }

        private async Task<string> AccessToken()
        {
            await tokenGate.WaitAsync();
            try
            {
                if (tokens == null) throw new InvalidOperationException(L.Text("ConnectInSettings"));
                if (tokens.ExpiresUtc <= DateTime.UtcNow.AddSeconds(45))
                {
                    var data = await TokenRequest(new Dictionary<string, string> {
                        { "client_id", settings.ClientId }, { "grant_type", "refresh_token" }, { "refresh_token", tokens.RefreshToken }
                    });
                    tokens = ReadTokens(data, tokens.RefreshToken); store.SaveTokens(tokens);
                }
                return tokens.AccessToken;
            }
            finally { tokenGate.Release(); }
        }

        private async Task<object> TokenRequest(Dictionary<string, string> form)
        {
            using (var content = new FormUrlEncodedContent(form))
            using (var response = await http.PostAsync("https://accounts.spotify.com/api/token", content))
            {
                string body = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new SpotifyException((int)response.StatusCode, L.Text("BadSpotifyConfig"));
                return json.DeserializeObject(body);
            }
        }

        private static Tokens ReadTokens(object obj, string refresh)
        {
            return new Tokens { AccessToken = Json.Text(obj, "access_token"),
                RefreshToken = String.IsNullOrEmpty(Json.Text(obj, "refresh_token")) ? refresh : Json.Text(obj, "refresh_token"),
                ExpiresUtc = DateTime.UtcNow.AddSeconds(Json.Number(obj, "expires_in")) };
        }

        private async Task<object> Request(HttpMethod method, string path, object payload = null)
        {
            string token = await AccessToken();
            using (var request = new HttpRequestMessage(method, "https://api.spotify.com/v1/" + path))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                if (payload != null) request.Content = new StringContent(json.Serialize(payload), Encoding.UTF8, "application/json");
                using (var response = await http.SendAsync(request))
                {
                    string body = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                    {
                        int status = (int)response.StatusCode;
                        string message;
                        switch (status)
                        {
                            case 401: message = L.Text("AuthExpired"); break;
                            case 403: message = path.StartsWith("me/playlists")
                                ? L.Text("SpotifyPlaylistsForbidden")
                                : L.Text("SpotifyForbidden"); break;
                            case 404: message = path.StartsWith("playlists/")
                                ? L.Text("PlaylistNotFound")
                                : L.Text("DeviceNotFound"); break;
                            case 429: message = L.Text("SpotifyRateLimit"); break;
                            default: message = L.Text("SpotifyHttpError", status); break;
                        }
                        throw new SpotifyException(status, message);
                    }
                    // Player commands have no JSON result contract. Some successful
                    // responses contain an opaque acknowledgement, not a JSON document.
                    if (method != HttpMethod.Get) return null;
                    return String.IsNullOrWhiteSpace(body) ? null : json.DeserializeObject(body);
                }
            }
        }

        public async Task<List<Device>> GetDevicesAsync()
        {
            object data = await Request(HttpMethod.Get, "me/player/devices");
            return Json.Array(data, "devices").Where(x => !Json.Bool(x, "is_restricted")).Select(x => new Device {
                Id = Json.Text(x, "id"), Name = Json.Text(x, "name"), SupportsVolume = Json.Bool(x, "supports_volume"),
                IsComputer = Json.Text(x, "type") == "Computer"
            }).ToList();
        }

        public async Task<Device> ResolveDeviceAsync()
        {
            var devices = await GetDevicesAsync();
            if (!String.IsNullOrEmpty(settings.DeviceId))
            {
                var saved = devices.FirstOrDefault(d => d.Id == settings.DeviceId);
                if (saved != null) return saved;
                throw new InvalidOperationException(L.Text("SavedDeviceUnavailable"));
            }
            var computers = devices.Where(d => d.IsComputer).ToList();
            if (computers.Count != 1)
                throw new InvalidOperationException(L.Text("PickSpotifyDevice"));
            settings.DeviceId = computers[0].Id; store.Save(settings);
            return computers[0];
        }

        public async Task<Playlist> GetPlaylistAsync(string id)
        {
            object data = await Request(HttpMethod.Get, "playlists/" + id + "?fields=id,name,images");
            return new Playlist { Id = Json.Text(data, "id"), Name = Json.Text(data, "name"),
                CoverUrl = Json.Array(data, "images").Select(x => Json.Text(x, "url")).FirstOrDefault() };
        }

        public async Task<List<Playlist>> GetUserPlaylistsAsync()
        {
            var playlists = new List<Playlist>();
            int offset = 0;
            while (true)
            {
                object page = await Request(HttpMethod.Get, "me/playlists?limit=50&offset=" + offset);
                object[] items = Json.Array(page, "items");
                foreach (object item in items)
                {
                    if (item == null) continue; // Spotify can return unavailable library entries.
                    playlists.Add(new Playlist { Id = Json.Text(item, "id"), Name = Json.Text(item, "name"),
                        CoverUrl = Json.Array(item, "images").Select(x => Json.Text(x, "url")).FirstOrDefault() });
                }
                if (String.IsNullOrEmpty(Json.Text(page, "next"))) break;
                offset += items.Length;
            }
            return playlists;
        }

        public static int MergeLibrary(Settings settings, IEnumerable<Playlist> remote)
        {
            int added = 0;
            foreach (Playlist item in remote)
            {
                Playlist existing = settings.Playlists.FirstOrDefault(p => p.Id == item.Id);
                if (existing == null) { settings.Playlists.Add(item); added++; }
                else { existing.CoverUrl = item.CoverUrl; if (!existing.NamedByUser) existing.Name = item.Name; }
            }
            return added;
        }

        public async Task<Playback> GetPlaybackAsync()
        {
            object data = await Request(HttpMethod.Get, "me/player");
            if (data == null || Json.Get(data, "item") == null) return null;
            object item = Json.Get(data, "item"), device = Json.Get(data, "device");
            return new Playback {
                ContextUri = Json.Text(Json.Get(data, "context"), "uri"), TrackUri = Json.Text(item, "uri"),
                Title = Json.Text(item, "name"), Artist = String.Join(" · ", Json.Array(item, "artists").Select(x => Json.Text(x, "name"))),
                CoverUrl = Json.Array(Json.Get(item, "album"), "images").Select(x => Json.Text(x, "url")).FirstOrDefault(),
                PositionMs = Json.Number(data, "progress_ms"), DurationMs = Json.Number(item, "duration_ms"),
                Playing = Json.Bool(data, "is_playing"), DeviceId = Json.Text(device, "id"),
                Volume = Json.Number(device, "volume_percent"), SupportsVolume = Json.Bool(device, "supports_volume"), ObservedUtc = DateTime.UtcNow
            };
        }

        public async Task PlayAsync(Playlist playlist, Device device)
        {
            var body = new Dictionary<string, object> { { "context_uri", playlist.Uri }, { "position_ms", playlist.PositionMs } };
            if (!String.IsNullOrEmpty(playlist.TrackUri)) body["offset"] = new Dictionary<string, object> { { "uri", playlist.TrackUri } };
            await Request(HttpMethod.Put, "me/player/play?device_id=" + Uri.EscapeDataString(device.Id), body);
        }
        public async Task PauseAsync(string device) { await Request(HttpMethod.Put, "me/player/pause?device_id=" + Uri.EscapeDataString(device)); }
        public async Task ResumeAsync(string device) { await Request(HttpMethod.Put, "me/player/play?device_id=" + Uri.EscapeDataString(device)); }
        public async Task NextAsync(string device) { await Request(HttpMethod.Post, "me/player/next?device_id=" + Uri.EscapeDataString(device)); }
        public async Task PreviousAsync(string device) { await Request(HttpMethod.Post, "me/player/previous?device_id=" + Uri.EscapeDataString(device)); }
        public async Task SetVolumeAsync(int volume, string device) { await Request(HttpMethod.Put, "me/player/volume?volume_percent=" + volume + "&device_id=" + Uri.EscapeDataString(device)); }
        public async Task SeekAsync(int positionMs, string device) { await Request(HttpMethod.Put, "me/player/seek?position_ms=" + positionMs + "&device_id=" + Uri.EscapeDataString(device)); }

        public static bool Remember(Settings settings, Playback playback)
        {
            if (playback == null || playback.DeviceId != settings.DeviceId || String.IsNullOrEmpty(playback.TrackUri)) return false;
            var playlist = settings.Playlists.FirstOrDefault(p => p.Uri == playback.ContextUri);
            if (playlist == null) return false;
            playlist.TrackUri = playback.TrackUri; playlist.TrackName = playback.Title;
            playlist.PositionMs = playback.PositionMs; playlist.DurationMs = playback.DurationMs;
            settings.LastPlaylistId = playlist.Id;
            return true;
        }

        public static string Query(Dictionary<string, string> values)
        { return String.Join("&", values.Select(v => Uri.EscapeDataString(v.Key) + "=" + Uri.EscapeDataString(v.Value))); }
        private static string RandomString(int bytes)
        { byte[] buffer = new byte[bytes]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(buffer); return Base64Url(buffer); }
        private static string Base64Url(byte[] bytes) { return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        public void Dispose() { lifetime.Cancel(); lifetime.Dispose(); http.Dispose(); }
    }
}
