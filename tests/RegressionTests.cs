using System;
using Pauselune;

internal static class RegressionTests
{
    public static int Run()
    {
        int count = 0;
        Action<bool, string> check = delegate(bool ok, string message) {
            if (!ok) throw new Exception(message); count++; Console.WriteLine("PASS: " + message);
        };
        DateTime now = DateTime.UtcNow;
        Func<int, bool, int, string, Playback> snapshot = delegate(int volume, bool playing, int position, string song) {
            return new Playback { DeviceId = "desktop", ContextUri = "spotify:playlist:0000000000000000000001", TrackUri = song,
                Volume = volume, Playing = playing, PositionMs = position, DurationMs = 240000, ObservedUtc = DateTime.UtcNow };
        };
        var state = new PlaybackState();
        state.Accept(snapshot(40, true, 60000, "old"), now);
        state.SetVolume(20, now);
        state.Accept(snapshot(40, true, 61000, "old"), DateTime.UtcNow);
        check(state.Current.Volume == 20 && state.Pending, "volume 20 cannot bounce to a stale remote volume 40");
        state.Accept(snapshot(20, true, 62000, "old"), DateTime.UtcNow);
        check(!state.Pending && state.Current.Volume == 20, "volume confirmation clears the pending intent");
        state.SetPlaying(false, DateTime.UtcNow);
        int pausedAt = state.Current.PositionMs;
        state.Accept(snapshot(20, true, 59000, "old"), DateTime.UtcNow);
        check(!state.Current.Playing && state.Current.PositionMs == pausedAt, "stale playing state cannot undo pause or move the paused playhead backwards");
        state.Accept(snapshot(20, false, pausedAt, "old"), DateTime.UtcNow);
        check(!state.Pending, "pause confirmation clears pending state");
        state.SetPlaying(true, DateTime.UtcNow);
        state.Accept(snapshot(20, false, pausedAt, "old"), DateTime.UtcNow);
        check(state.Current.Playing, "stale paused state cannot undo resume");
        state.Accept(snapshot(20, true, pausedAt + 500, "old"), DateTime.UtcNow);
        state.Seek(120000, DateTime.UtcNow);
        state.Accept(snapshot(20, true, 63000, "old"), DateTime.UtcNow);
        check(state.Current.PositionMs >= 120000 && state.Pending, "stale progress cannot undo a seek to two minutes");
        state.Accept(snapshot(20, true, 120500, "old"), DateTime.UtcNow);
        check(!state.Pending, "remote seek confirmation restores normal polling");
        state.ChangeTrack(DateTime.UtcNow);
        state.Accept(snapshot(20, true, 121000, "old"), DateTime.UtcNow);
        check(state.Switching && state.Current.DisplayTitle == "Changing tracks…", "old song metadata is withheld during a track switch");
        state.Accept(snapshot(20, true, 0, "new"), DateTime.UtcNow);
        check(!state.Switching && state.Current.TrackUri == "new", "new song metadata confirms the track switch");
        state.ChangeTrack(DateTime.UtcNow);
        bool expired = state.Accept(snapshot(20, true, 2000, "new"), DateTime.UtcNow.AddSeconds(9));
        check(expired && !state.Pending, "unconfirmed controls expire explicitly rather than masking real device state forever");
        state.SetVolume(30, DateTime.UtcNow);
        var phone = snapshot(90, true, 0, "phone-song"); phone.DeviceId = "phone";
        state.Accept(phone, DateTime.UtcNow);
        check(state.Current.DeviceId == "desktop" && state.Current.Volume == 30, "another device's response cannot overwrite a pending desktop operation");
        check(Quotes.All.Length >= 64 && Array.TrueForAll(Quotes.All, q => !String.IsNullOrWhiteSpace(q.Text) && !String.IsNullOrWhiteSpace(q.Author) && !String.IsNullOrWhiteSpace(q.Source) && q.SourceUrl.StartsWith("https://") && !q.Author.Contains("意译") && !q.Author.Contains("原创")), "expanded collection of sourced quotes have authors and original-work links, without paraphrase labels");
        return count;
    }
}
