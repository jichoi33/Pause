using System;
using System.IO;
using System.Media;
using System.Reflection;
using System.Text;

internal sealed class AudioSource : IDisposable
{
    private readonly NLayer.MpegFile mp3;
    private readonly BinaryReader wave;
    private long dataOffset, frames;
    private int bytes, channels, rate;
    private bool floating;
    internal int Milliseconds { get { return (int)Math.Min(int.MaxValue, frames * 1000 / rate); } }

    internal AudioSource(string path)
    {
        try
        {
            if (path != null && Path.GetExtension(path).Equals(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                mp3 = new NLayer.MpegFile(path);
                rate = mp3.SampleRate;
                channels = mp3.Channels;
                frames = mp3.Length / (sizeof(float) * channels);
            }
            else
            {
                Stream stream = path == null ? typeof(AudioSource).Assembly.GetManifestResourceStream("Chime.wav")
                    : File.OpenRead(path);
                wave = new BinaryReader(stream);
                ReadHeader();
            }
            if (rate < 8000 || rate > 192000 || channels < 1 || channels > 2 || frames <= 0 || Milliseconds < 1)
                throw new InvalidDataException("Choose a mono or stereo MP3 or WAV file.");
        }
        catch { Dispose(); throw; }
    }

    private void ReadHeader()
    {
        Stream stream = wave.BaseStream;
        if (wave.ReadUInt32() != 0x46464952) throw new InvalidDataException("Invalid WAV header.");
        wave.ReadUInt32();
        if (wave.ReadUInt32() != 0x45564157) throw new InvalidDataException("Invalid WAV file.");
        while (stream.Position + 8 <= stream.Length)
        {
            uint chunk = wave.ReadUInt32();
            long size = wave.ReadUInt32();
            long end = stream.Position + size;
            if (end > stream.Length) throw new InvalidDataException("Incomplete WAV file.");
            if (chunk == 0x20746D66 && size >= 16)
            {
                int format = wave.ReadUInt16();
                channels = wave.ReadUInt16();
                rate = wave.ReadInt32();
                wave.ReadUInt32();
                int align = wave.ReadUInt16();
                int bits = wave.ReadUInt16();
                if (format == 65534 && size >= 40)
                {
                    stream.Position += 8;
                    format = wave.ReadUInt16();
                }
                floating = format == 3 && bits == 32;
                if ((!floating && format != 1) || bits < 8 || bits > 32 || bits % 8 != 0 ||
                    channels < 1 || channels > 2 || align != channels * bits / 8)
                    throw new InvalidDataException("Use a mono or stereo PCM or 32-bit float WAV.");
                bytes = bits / 8;
            }
            else if (chunk == 0x61746164 && bytes > 0)
            {
                dataOffset = stream.Position;
                frames = size / (bytes * channels);
                return;
            }
            stream.Position = end + (size & 1);
        }
        throw new InvalidDataException("Missing WAV audio.");
    }

    private float Sample()
    {
        if (floating) return wave.ReadSingle();
        switch (bytes)
        {
            case 1: return (wave.ReadByte() - 128) / 128f;
            case 2: return wave.ReadInt16() / 32768f;
            case 3: return (wave.ReadByte() | (wave.ReadInt16() << 8)) / 8388608f;
            default: return wave.ReadInt32() / 2147483648f;
        }
    }

    internal byte[] Render(int startMs, int lengthMs, int volume)
    {
        if (startMs < 0 || startMs >= Milliseconds || lengthMs < 1 || lengthMs > 300000 ||
            volume < 0 || volume > 100) throw new InvalidDataException("Check the start, length and volume.");
        long first = (long)startMs * rate / 1000;
        int count = (int)Math.Min(frames - first, (long)lengthMs * rate / 1000);
        if (mp3 != null) mp3.Position = first * channels * sizeof(float);
        else wave.BaseStream.Position = dataOffset + first * channels * bytes;
        // Downmix to mono and decimate high-rate sources to bound the playback buffer.
        int step = (rate > 48000 && rate % 4 == 0 && rate > 96000) ? 4 :
            (rate > 48000 && rate % 2 == 0 ? 2 : 1);
        int outputRate = rate / step;
        using (MemoryStream output = new MemoryStream(44 + 2 * (count / step)))
        using (BinaryWriter writer = new BinaryWriter(output))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(0);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(outputRate); writer.Write(outputRate * 2);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(0);
            float[] buffer = new float[4096 * channels];
            int position = 0;
            while (position < count)
            {
                int samples = Math.Min(4096, count - position) * channels;
                if (mp3 != null) samples = mp3.ReadSamples(buffer, 0, samples);
                else for (int i = 0; i < samples; i++) buffer[i] = Sample();
                if (samples < channels) break;
                for (int i = 0; i + step * channels <= samples; i += step * channels)
                {
                    double sum = 0;
                    for (int j = 0; j < step * channels; j++) sum += buffer[i + j];
                    int frame = position + i / channels;
                    double fade = Math.Min(1, Math.Min(frame, count - frame - 1) / (.006 * rate));
                    double sample = sum / (step * channels) * fade * volume / 100;
                    writer.Write((short)(Math.Max(-1, Math.Min(1, sample)) * 32767));
                }
                position += samples / channels;
            }
            int size = (int)output.Length;
            if (size <= 44) throw new InvalidDataException("No audio in this range.");
            output.Position = 4; writer.Write(size - 8);
            output.Position = 40; writer.Write(size - 44);
            return output.ToArray();
        }
    }

    public void Dispose()
    {
        if (mp3 != null) mp3.Dispose();
        if (wave != null) wave.Dispose();
    }
}

internal sealed class SoundSettings
{
    internal static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pause", "Sound");
    private static readonly string Pointer = Path.Combine(Root, "current.txt");
    internal string Source;
    internal string Name = "Crystal chime";
    internal int StartMs, LengthMs = 2400, Volume = 75;
    private string directory;

    internal static SoundSettings Load()
    {
        try
        {
            if (!File.Exists(Pointer)) return new SoundSettings();
            string folder = Path.Combine(Root, Guid.ParseExact(File.ReadAllText(Pointer), "N").ToString("N"));
            using (BinaryReader reader = new BinaryReader(File.OpenRead(Path.Combine(folder, "settings.bin"))))
            {
                SoundSettings s = new SoundSettings();
                s.directory = folder;
                s.Name = reader.ReadString();
                string ext = reader.ReadString();
                if (ext == ".mp3" || ext == ".wav") s.Source = Path.Combine(folder, "source" + ext);
                s.StartMs = reader.ReadInt32();
                s.LengthMs = reader.ReadInt32();
                s.Volume = reader.ReadInt32();
                if (s.StartMs < 0 || s.LengthMs < 1 || s.LengthMs > 300000 || s.Volume < 0 || s.Volume > 100)
                    return new SoundSettings();
                return s;
            }
        }
        catch (Exception) { return new SoundSettings(); }
    }

    internal byte[] Render()
    {
        using (AudioSource audio = new AudioSource(Source))
            return audio.Render(StartMs, LengthMs, Volume);
    }

    internal void Save()
    {
        string id = Guid.NewGuid().ToString("N");
        string folder = Path.Combine(Root, id);
        string temp = folder + ".tmp";
        Directory.CreateDirectory(folder);
        try
        {
            string ext = Source == null ? "" : Path.GetExtension(Source).ToLowerInvariant();
            string copy = null;
            if (Source != null)
            {
                if (ext != ".mp3" && ext != ".wav") throw new InvalidDataException("Choose an MP3 or WAV.");
                copy = Path.Combine(folder, "source" + ext);
                using (Stream original = File.OpenRead(Source))
                using (Stream local = File.Create(copy)) original.CopyTo(local);
            }
            using (AudioSource audio = new AudioSource(copy))
                File.WriteAllBytes(Path.Combine(folder, "clip.wav"), audio.Render(StartMs, LengthMs, Volume));
            using (BinaryWriter writer = new BinaryWriter(File.Create(Path.Combine(folder, "settings.bin"))))
            {
                writer.Write(Name); writer.Write(ext);
                writer.Write(StartMs); writer.Write(LengthMs); writer.Write(Volume);
            }
            File.WriteAllText(temp, id);
            if (File.Exists(Pointer)) File.Replace(temp, Pointer, null);
            else File.Move(temp, Pointer);
            Source = copy;
        }
        catch
        {
            Remove(folder);
            if (File.Exists(temp)) File.Delete(temp);
            throw;
        }
        if (directory != null) Remove(directory);
        directory = folder;
    }

    private static void Remove(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal Stream Playback()
    {
        if (directory != null)
        {
            try { return File.OpenRead(Path.Combine(directory, "clip.wav")); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return new MemoryStream(Render(), false);
    }
}

internal sealed class CelebrationMusic : IDisposable
{
    private Stream audio;
    private SoundPlayer player;
    internal CelebrationMusic()
    {
        try
        {
            SoundSettings settings = SoundSettings.Load();
            if (settings.Volume == 0) return;
            audio = settings.Playback();
            player = new SoundPlayer(audio);
            player.Load();
        }
        catch (Exception) { Dispose(); }
    }

    internal void Start()
    {
        try { if (player != null) player.Play(); }
        catch (Exception) { BreakLog.Write("Sound playback failed."); }
    }
    public void Dispose()
    {
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        if (audio != null) { audio.Dispose(); audio = null; }
    }
}
