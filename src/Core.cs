using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Pauselune
{
    public enum Phase { Work, Break }
    public enum IconStyle { Orbit, Capsule, Minutes, Segments, Steps, Line, Gauge, Dots, Battery }
    public enum FloatingCorner { BottomRight, BottomLeft, TopRight, TopLeft }
    public enum AlertSound { System, Bell, Wood, Chime, Pulse, Custom }

    public sealed class Pomodoro
    {
        private readonly Stopwatch clock = new Stopwatch();
        private double accumulated;
        private bool suspended;
        public int WorkMinutes { get; set; }
        public int BreakMinutes { get; set; }
        public Phase Phase { get; private set; }
        public double DurationSeconds { get; private set; }
        public bool Running { get; private set; }
        public int Completed { get; private set; }
        public event Action StageChanged;
        public double ElapsedSeconds { get { return accumulated + clock.Elapsed.TotalSeconds; } }
        public double RemainingSeconds { get { return Math.Max(0, DurationSeconds - ElapsedSeconds); } }
        public double Fraction { get { return RemainingSeconds / DurationSeconds; } }

        public Pomodoro(int workMinutes, int breakMinutes)
        {
            WorkMinutes = workMinutes;
            BreakMinutes = breakMinutes;
            Phase = Phase.Work;
            DurationSeconds = workMinutes * 60;
        }

        public void Start() { Running = true; if (!suspended) clock.Start(); }
        public void Pause() { clock.Stop(); Running = false; }
        public void Toggle() { if (Running) Pause(); else Start(); }
        public void Suspend() { suspended = true; clock.Stop(); }
        public void Resume() { suspended = false; if (Running) clock.Start(); }

        public void Tick()
        {
            if (RemainingSeconds > 0) return;
            double extra = Math.Max(0, ElapsedSeconds - DurationSeconds);
            if (Phase == Phase.Work) Completed++;
            SwitchPhase(extra);
        }

        public void Skip() { SwitchPhase(0); }
        private void SwitchPhase(double elapsed)
        {
            clock.Reset();
            accumulated = elapsed;
            Phase = Phase == Phase.Work ? Phase.Break : Phase.Work;
            DurationSeconds = (Phase == Phase.Work ? WorkMinutes : BreakMinutes) * 60;
            if (Running && !suspended) clock.Start();
            if (StageChanged != null) StageChanged();
        }

        public void Reset()
        {
            clock.Reset(); accumulated = 0;
            DurationSeconds = (Phase == Phase.Work ? WorkMinutes : BreakMinutes) * 60;
            if (Running && !suspended) clock.Start();
        }

        // Numeric icons hold their initial value until the next configured interval.
        public int IconMinutes(int intervalMinutes)
        {
            double bucket = Math.Floor(ElapsedSeconds / (intervalMinutes * 60.0));
            return Math.Max(0, (int)Math.Ceiling((DurationSeconds - bucket * intervalMinutes * 60) / 60));
        }
    }

    public sealed class Playlist
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool NamedByUser { get; set; }
        public string CoverUrl { get; set; }
        public string TrackUri { get; set; }
        public string TrackName { get; set; }
        public int PositionMs { get; set; }
        public int DurationMs { get; set; }
        public string Uri { get { return "spotify:playlist:" + Id; } }
        public string Url { get { return "https://open.spotify.com/playlist/" + Id; } }

        public static string ParseId(string input)
        {
            input = (input ?? "").Trim();
            Match m = Regex.Match(input, @"^spotify:playlist:([A-Za-z0-9]{22})$");
            if (m.Success) return m.Groups[1].Value;
            Uri url;
            if (System.Uri.TryCreate(input, UriKind.Absolute, out url) &&
                url.Scheme == "https" && url.Host.Equals("open.spotify.com", StringComparison.OrdinalIgnoreCase))
            {
                m = Regex.Match(url.AbsolutePath, @"^/(?:intl-[A-Za-z-]+/)?playlist/([A-Za-z0-9]{22})/?$");
                if (m.Success) return m.Groups[1].Value;
            }
            throw new ArgumentException(L.Text("BadPlaylistLink"));
        }
    }

    public sealed class Settings
    {
        public AppLanguage Language { get; set; }
        public int WorkMinutes { get; set; }
        public int BreakMinutes { get; set; }
        public IconStyle IconStyle { get; set; }
        public int NumberIntervalMinutes { get; set; }
        public bool FocusDesktop { get; set; }
        public bool MinimizeOnStart { get; set; }
        public float FloatingSize { get; set; }
        public bool FloatingShowTime { get; set; }
        public IconStyle FloatingStyle { get; set; }
        public FloatingCorner FloatingCorner { get; set; }
        public List<string> BlockedApps { get; set; }
        public AlertSound WorkSound { get; set; }
        public AlertSound BreakSound { get; set; }
        public string WorkSoundFile { get; set; }
        public string BreakSoundFile { get; set; }
        public string LastQuoteAuthor { get; set; }
        public bool Notify { get; set; }
        public bool Sound { get; set; }
        public int Volume { get; set; }
        public string ClientId { get; set; }
        public string DeviceId { get; set; }
        public string LastPlaylistId { get; set; }
        public List<Playlist> Playlists { get; set; }
        public Settings()
        {
            WorkMinutes = 25; BreakMinutes = 5; IconStyle = IconStyle.Orbit;
            NumberIntervalMinutes = 1; Notify = true; Sound = true; Volume = 45;
            FocusDesktop = true; MinimizeOnStart = true; FloatingSize = 36;
            FloatingStyle = IconStyle.Orbit; BlockedApps = new List<string>();
            ClientId = ""; DeviceId = "";
            Playlists = new List<Playlist> {
                new Playlist { Id = "37i9dQZF1DWZeKCadgRdKQ", Name = "Deep Focus" },
                new Playlist { Id = "37i9dQZF1DWWQRwui0ExPn", Name = "lofi beats" },
                new Playlist { Id = "37i9dQZF1DX4sWSpwq3LiO", Name = "Peaceful Piano" }
            };
        }
    }

    public sealed class Tokens
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public DateTime ExpiresUtc { get; set; }
    }

    public sealed class Store
    {
        public string DirectoryPath { get; private set; }
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        public Store(string path) { DirectoryPath = path; }
        public Settings Load()
        {
            string path = Path.Combine(DirectoryPath, "settings.json");
            return File.Exists(path) ? json.Deserialize<Settings>(File.ReadAllText(path, Encoding.UTF8)) : new Settings();
        }
        public void Save(Settings settings) { Write("settings.json", Encoding.UTF8.GetBytes(json.Serialize(settings))); }
        public Tokens LoadTokens()
        {
            string path = Path.Combine(DirectoryPath, "spotify.dat");
            if (!File.Exists(path)) return null;
            byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return json.Deserialize<Tokens>(Encoding.UTF8.GetString(plain));
        }
        public void SaveTokens(Tokens tokens)
        {
            byte[] plain = Encoding.UTF8.GetBytes(json.Serialize(tokens));
            Write("spotify.dat", ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
        }
        public void DeleteTokens()
        {
            string path = Path.Combine(DirectoryPath, "spotify.dat");
            if (File.Exists(path)) File.Delete(path);
        }
        private void Write(string name, byte[] bytes)
        {
            Directory.CreateDirectory(DirectoryPath);
            string path = Path.Combine(DirectoryPath, name);
            string temp = path + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
}
