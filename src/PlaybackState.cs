using System;

namespace Pauselune
{
    // Spotify acknowledges control requests before all reads reflect them.
    // Keep accepted intent visible while normal polling confirms the new state.
    public sealed class PlaybackState
    {
        public Playback Current { get; private set; }
        private int? volume;
        private bool? playing;
        private int? position;
        private string context;
        private string track;
        private string switchingFrom;
        private int switchingPosition;
        private DateTime deadline;
        public bool Pending { get { return volume.HasValue || playing.HasValue || position.HasValue || context != null || switchingFrom != null; } }
        public bool Switching { get { return context != null || switchingFrom != null; } }

        private void Extend(DateTime now) { deadline = now.AddSeconds(8); }
        public void SetVolume(int value, DateTime now)
        { if (Current == null) return; volume = value; Current.Volume = value; Extend(now); }
        public void SetPlaying(bool value, DateTime now)
        {
            if (Current == null) return;
            Current.PositionMs = Current.CurrentPositionMs; Current.ObservedUtc = now;
            Current.Playing = value; playing = value; Extend(now);
        }
        public void Seek(int value, DateTime now)
        {
            if (Current == null) return;
            position = value; track = Current.TrackUri;
            Current.PositionMs = value; Current.ObservedUtc = now; Extend(now);
        }
        public void StartPlaylist(Playlist playlist, Device device, int desiredVolume, DateTime now)
        {
            Clear(); context = playlist.Uri; track = playlist.TrackUri;
            position = playlist.PositionMs; playing = true;
            Current = new Playback { ContextUri = playlist.Uri, TrackUri = playlist.TrackUri,
                Title = playlist.TrackName, TitleKey = String.IsNullOrEmpty(playlist.TrackName) ? "LoadingTrack" : null,
                Artist = playlist.Name, DurationMs = playlist.DurationMs, PositionMs = playlist.PositionMs,
                DeviceId = device.Id, SupportsVolume = device.SupportsVolume, Volume = desiredVolume, Playing = true, ObservedUtc = now };
            if (device.SupportsVolume) volume = desiredVolume;
            Extend(now);
        }
        public void ChangeTrack(DateTime now)
        {
            if (Current == null) return;
            switchingFrom = Current.TrackUri; switchingPosition = Current.CurrentPositionMs;
            context = null; track = null; position = null;
            Current.TrackUri = ""; Current.Title = null; Current.Artist = null;
            Current.TitleKey = "SwitchingTrack"; Current.ArtistKey = "WaitingSpotify";
            Current.CoverUrl = null; Current.PositionMs = 0; Current.DurationMs = 0; Current.ObservedUtc = now;
            Extend(now);
        }
        public void Clear()
        { volume = null; playing = null; position = null; context = null; track = null; switchingFrom = null; }

        // Returns true only when an acknowledged operation was not confirmed in time.
        public bool Accept(Playback remote, DateTime now)
        {
            if (!Pending) { Current = remote; return false; }
            if (now >= deadline) { Clear(); Current = remote; return true; }
            if (remote == null) return false;
            if (Current != null && remote.DeviceId != Current.DeviceId) return false;
            int observedPosition = remote.PositionMs;
            if (context != null)
            {
                if (remote.ContextUri != context || (!String.IsNullOrEmpty(track) && remote.TrackUri != track)) return false;
                context = null;
            }
            if (switchingFrom != null)
            {
                bool changed = remote.TrackUri != switchingFrom || (switchingPosition > 3000 && remote.PositionMs < 3000);
                if (!changed) return false;
                switchingFrom = null;
            }
            if (volume.HasValue)
            {
                if (remote.Volume == volume.Value) volume = null;
                else remote.Volume = volume.Value;
            }
            if (playing.HasValue)
            {
                if (remote.Playing == playing.Value) playing = null;
                else
                {
                    remote.Playing = playing.Value;
                    // A stale pause snapshot must not move the stopped playhead backwards.
                    remote.PositionMs = Current.CurrentPositionMs; remote.ObservedUtc = now;
                }
            }
            if (position.HasValue)
            {
                if (String.IsNullOrEmpty(track) || remote.TrackUri == track)
                {
                    int expected = Current.CurrentPositionMs;
                    if (Math.Abs(observedPosition - expected) <= 2000) position = null;
                    else { remote.PositionMs = expected; remote.ObservedUtc = now; }
                }
                else position = null; // A real track change supersedes a seek in the previous song.
            }
            Current = remote;
            return false;
        }
    }
}
