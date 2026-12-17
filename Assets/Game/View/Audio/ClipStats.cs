using System;
using System.IO;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a generated clip measures like, so tests can "listen" numerically: peak, RMS, DC offset, clipped samples,
    /// spectral centroid (Hz, a brightness / harshness gauge), length, the first and last samples, and for loops the
    /// jump at the seam against the clip's typical sample-to-sample step.
    /// </summary>
    public struct ClipStats
    {
        public float Peak, Rms, Dc, Seconds, Centroid, First, Last;
        /// <summary>Samples at or above 0.999 of full scale.</summary>
        public int Clipped;
        public bool Finite;
        /// <summary>|x[0] - x[n-1]| and the mean |x[i] - x[i-1]|: a loop is seamless when the seam is no bigger than a step.</summary>
        public float SeamJump, MeanStep;
        /// <summary>RMS of the first and the last half second (a loop's level should match across the seam).</summary>
        public float HeadRms, TailRms;

        public static ClipStats Of(float[] x, int rate)
        {
            double sum = 0, dc = 0, step = 0; float peak = 0; bool finite = true; int clipped = 0;
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { finite = false; continue; }
                float a = Math.Abs(v);
                if (a > peak) peak = a;
                if (a >= 0.999f) clipped++;
                sum += v * (double)v; dc += v;
                if (i > 0) step += Math.Abs(v - x[i - 1]);
            }
            int n = Math.Max(1, x.Length);
            int half = Math.Min(x.Length, rate / 2);
            return new ClipStats
            {
                Peak = peak, Rms = (float)Math.Sqrt(sum / n), Dc = (float)(dc / n), Seconds = x.Length / (float)rate,
                Finite = finite, Clipped = clipped, Centroid = SpectralCentroid(x, rate),
                First = x.Length > 0 ? x[0] : 0f, Last = x.Length > 0 ? x[x.Length - 1] : 0f,
                SeamJump = x.Length > 1 ? Math.Abs(x[0] - x[x.Length - 1]) : 0f, MeanStep = (float)(step / Math.Max(1, x.Length - 1)),
                HeadRms = RmsOf(x, 0, half), TailRms = RmsOf(x, x.Length - half, half),
            };
        }

        static float RmsOf(float[] x, int from, int count)
        {
            double s = 0; int n = 0;
            for (int i = Math.Max(0, from); i < from + count && i < x.Length; i++) { s += x[i] * (double)x[i]; n++; }
            return n > 0 ? (float)Math.Sqrt(s / n) : 0f;
        }

        /// <summary>The power-weighted mean frequency over up to 48 Hann-windowed 2048-sample frames.</summary>
        public static float SpectralCentroid(float[] x, int rate)
        {
            const int N = 2048;
            if (x.Length < 64) return 0f;
            var re = new double[N]; var im = new double[N];
            int frames = Math.Max(1, Math.Min(48, x.Length / N));
            int hop = x.Length > N ? (x.Length - N) / Math.Max(1, frames - 1 == 0 ? 1 : frames - 1) : 0;
            double num = 0, den = 0;
            for (int f = 0; f < frames; f++)
            {
                int at = f * hop;
                for (int i = 0; i < N; i++)
                {
                    int j = at + i;
                    double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1));
                    re[i] = j < x.Length ? x[j] * w : 0; im[i] = 0;
                }
                Fft(re, im);
                for (int k = 1; k < N / 2; k++)
                {
                    double p = re[k] * re[k] + im[k] * im[k];
                    num += p * k * rate / (double)N; den += p;
                }
            }
            return den > 1e-12 ? (float)(num / den) : 0f;
        }

        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                        double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
                    }
                }
            }
        }

        /// <summary>Writes mono 16-bit PCM WAV (for listening outside the game, and for tests that keep shots).</summary>
        public static void WriteWav(string path, float[] x, int rate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = x.Length * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }); w.Write(36 + bytes);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' }); w.Write(bytes);
                for (int i = 0; i < x.Length; i++) w.Write((short)Math.Max(-32767, Math.Min(32767, (int)Math.Round(x[i] * 32767f))));
            }
        }
    }
}
