using System;
using System.IO;
using System.Media;
using System.Security.Cryptography;
using System.Windows.Media;

namespace Pauselune
{
    internal sealed class PhaseSounds : IDisposable
    {
        private readonly MediaPlayer media = new MediaPlayer();
        private readonly Action<string> reportError;
        private SoundPlayer tone;

        public PhaseSounds(Action<string> reportError)
        {
            this.reportError = reportError;
            media.MediaFailed += delegate { reportError(L.Text("AudioFailed")); };
            media.MediaEnded += delegate { media.Close(); };
        }

        public void Play(AlertSound sound, string path)
        {
            Stop();
            if (sound == AlertSound.Custom)
            {
                if (!File.Exists(path)) { reportError(L.Text("AudioMissing")); return; }
                media.Open(new Uri(path, UriKind.Absolute));
                media.Volume = .72;
                media.Play();
            }
            else if (sound == AlertSound.System) SystemSounds.Asterisk.Play();
            else
            {
                tone = new SoundPlayer(MakeTone(sound));
                tone.Load();
                tone.Play();
            }
        }

        public static string Import(string path, string directory, Phase phase)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new IOException(L.Text("CustomAudioRequired"));
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension != ".wav" && extension != ".mp3") throw new IOException(L.Text("AudioFormat"));
            string hash;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            string dir = Path.Combine(directory, "sounds", phase == Phase.Work ? "work" : "break", hash);
            Directory.CreateDirectory(dir);
            string destination = Path.Combine(dir, Path.GetFileName(path));
            if (!File.Exists(destination))
            {
                string temporary = destination + ".tmp";
                File.Copy(path, temporary, true);
                File.Move(temporary, destination);
            }
            return destination;
        }

        private static MemoryStream MakeTone(AlertSound sound)
        {
            double[] notes;
            double length, spacing, decay, harmonic;
            switch (sound)
            {
                case AlertSound.Wood: notes = new[] { 550d, 420 }; length = .18; spacing = .15; decay = 25; harmonic = 2.37; break;
                case AlertSound.Chime: notes = new[] { 523.25, 659.25, 783.99 }; length = .52; spacing = .15; decay = 7; harmonic = 2; break;
                case AlertSound.Pulse: notes = new[] { 523.25, 523.25 }; length = .14; spacing = .22; decay = 14; harmonic = 3; break;
                default: notes = new[] { 659.25, 880 }; length = .67; spacing = .22; decay = 6; harmonic = 2.76; break;
            }
            const int sampleRate = 22050;
            int samples = (int)((length + (notes.Length - 1) * spacing) * sampleRate);
            var stream = new MemoryStream(44 + samples * 2);
            var writer = new BinaryWriter(stream);
            writer.Write(new[] { 'R', 'I', 'F', 'F' }); writer.Write(36 + samples * 2);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate);
            writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' }); writer.Write(samples * 2);
            for (int i = 0; i < samples; i++)
            {
                double value = 0;
                for (int n = 0; n < notes.Length; n++)
                {
                    double time = (double)i / sampleRate - n * spacing;
                    if (time < 0 || time >= length) continue;
                    double envelope = Math.Min(1, time * 160) * Math.Min(1, (length - time) * 120) * Math.Exp(-time * decay);
                    double angle = notes[n] * time * 2 * Math.PI;
                    value += envelope * (Math.Sin(angle) + .18 * Math.Sin(harmonic * angle));
                }
                writer.Write((short)(value * 7200));
            }
            writer.Flush(); stream.Position = 0;
            return stream;
        }

        public void Stop()
        {
            media.Close();
            if (tone != null)
            {
                var stream = tone.Stream;
                tone.Stop(); tone.Dispose(); stream.Dispose(); tone = null;
            }
        }

        public void Dispose() { Stop(); }
    }
}
