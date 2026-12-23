// Build-time synthesis of the triumphal theme from Verdi's Aida.
// The score is in A-flat major. Pitch numbers follow MIDI convention.
// No recorded samples, external soundfonts or MIDI files are used.
using System;
using System.IO;
using System.Text;

internal static class Fanfare
{
    const int Rate = 32000;
    const double Beat = 60.0 / 112;
    static readonly double[] Mix = new double[(int)(Rate * (17 * Beat + 1.1))];
    static readonly Random Noise = new Random(1871);

    static void Horn(double beat, int pitch, double length, double gain, double cents, int harmonics)
    {
        double frequency = 440 * Math.Pow(2, (pitch - 69 + cents / 100) / 12);
        double duration = length * Beat;
        int offset = (int)(Rate * (beat * Beat + 0.008 * Noise.NextDouble()));
        double phase = 0;
        for (int i = 0; i < (duration + .17) * Rate; ++i)
        {
            double t = (double)i / Rate;
            double envelope = (1 - Math.Exp(-t * 115)) * (.80 + .20 * Math.Exp(-t * 8))
                * Math.Exp(-Math.Max(0, t - duration) * 39);
            phase += 2 * Math.PI * frequency / Rate *
                (1 - .012 * Math.Exp(-t * 75) + .0018 * Math.Sin(32 * t) * Math.Min(1, t * 3));
            double tone = 0;
            for (int h = 1; h <= harmonics; ++h)
            {
                double strength = h == 1 ? .68 : Math.Exp(-.38 * (h - 2));
                tone += strength * Math.Sin(phase * h) * (1 + .035 * h * Math.Exp(-t * 12));
            }
            Mix[offset + i] += gain * envelope * tone;
        }
    }

    static void Lead(double beat, int pitch, double length)
    {
        Horn(beat, pitch, length * .91, .77, 0, 10);
        Horn(beat, pitch, length * .89, .44, 5, 8);
        Horn(beat, pitch - 12, length * .86, .30, -4, 6);
    }

    static void Chord(double beat, double length, int bass, params int[] notes)
    {
        Horn(beat, bass, length * .87, .56, 0, 5);
        foreach (int note in notes)
            Horn(beat, note, length * .83, .24, -3, 5);
    }

    static void Main()
    {
        for (int i = 0; i < 3; i++) Lead(i, 72, .85);
        Lead(3, 72, 1.0/3); Lead(3+1.0/3, 73, 1.0/3); Lead(3+2.0/3, 68, 1.0/3);
        Lead(4, 72, 1.5); Lead(5.5, 70, .5); Lead(6, 68, .96);
        Lead(8, 70, .5); Lead(8.5, 72, .5); Lead(9, 72, .75); Lead(9.75, 70, .25);
        Lead(10, 68, .62); Lead(11, 70, .75); Lead(11.75, 72, .25);
        Lead(12, 72, 1); Lead(13, 70, .75); Lead(13.75, 72, .25); Lead(14, 72, 1);
        Lead(15, 70, 1.0/3); Lead(15+1.0/3, 72, 1.0/3); Lead(15+2.0/3, 70, 1.0/3);
        Lead(16, 68, 1.65);

        for (int i = 0; i < 4; i++) Chord(i, .76, i % 2 == 0 ? 44 : 39, 51, 56, 60);
        Chord(4, 1.8, 39, 55, 58, 61); Chord(6, 1.6, 44, 51, 56, 60);
        Chord(8, 1.85, 39, 55, 58, 63); Chord(10, .92, 44, 51, 56, 60);
        Chord(11, .95, 39, 55, 58, 61); Chord(12, .96, 44, 51, 56, 60);
        Chord(13, .9, 39, 55, 58, 61); Chord(14, .96, 41, 53, 56, 60);
        Chord(15, .95, 39, 55, 58, 61); Chord(16, 1.65, 44, 51, 56, 60, 63);
        Horn(16, 80, 1.5, .23, 2, 6);

        double peak = 0;
        for (int i = 0; i < Mix.Length; i++)
        {
            if (i >= 2273) Mix[i] += .24 * Mix[i - 2273];
            if (i >= 3581) Mix[i] += .19 * Mix[i - 3581];
            peak = Math.Max(peak, Math.Abs(Mix[i]));
        }
        using (BinaryWriter writer = new BinaryWriter(File.Create("Aida.wav")))
        {
            int bytes = Mix.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + bytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(Rate); writer.Write(Rate * 2);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(bytes);
            foreach (double sample in Mix) writer.Write((short)(15500 * sample / peak));
        }
    }
}
