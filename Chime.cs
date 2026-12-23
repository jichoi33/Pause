// Original three-note notification sound. All tones are synthesized at build time.
using System;
using System.IO;
using System.Text;

internal static class Chime
{
    static void Main()
    {
        const int rate = 44100;
        const int frames = rate * 24 / 10;
        double[] tones = { 659.255, 987.767, 1318.51 };
        using (BinaryWriter file = new BinaryWriter(File.Create("Chime.wav")))
        {
            file.Write(Encoding.ASCII.GetBytes("RIFF"));
            file.Write(36 + frames * 2);
            file.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            file.Write(16); file.Write((short)1); file.Write((short)1);
            file.Write(rate); file.Write(rate * 2);
            file.Write((short)2); file.Write((short)16);
            file.Write(Encoding.ASCII.GetBytes("data")); file.Write(frames * 2);
            for (int i = 0; i < frames; i++)
            {
                double sample = 0;
                for (int n = 0; n < tones.Length; n++)
                {
                    double t = i / (double)rate - n * .135;
                    if (t < 0) continue;
                    double angle = 2 * Math.PI * tones[n] * t;
                    double envelope = (1 - Math.Exp(-170 * t)) * Math.Exp(-3.1 * t);
                    sample += envelope * (Math.Sin(angle) + .17 * Math.Sin(2.007 * angle) * Math.Exp(-5 * t));
                }
                file.Write((short)(sample * 10800 * Math.Min(1, (frames - i) / 2205.0)));
            }
        }
    }
}
