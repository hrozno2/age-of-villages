using System;
using System.Collections.Generic;

namespace AgeOfVillages.View
{
    /// <summary>The music cues: the title theme, the two match layers, the high-noon cue, the end stings, and one motif per faction.</summary>
    public enum Cue : byte { Title, Town, Tension, HighNoon, Victory, Defeat, Compact, Saints, Kin, Dominion }

    /// <summary>One instrument's line in a piece: its pattern (see <see cref="Score"/>), level, reverb send and steps per beat.</summary>
    public sealed class Part
    {
        public Instrument Ins;
        public float Gain = 1f, Send = 0.2f;
        public int StepsPerBeat = 2;
        public string Pattern;
        public Part(Instrument ins, float gain, float send, string pattern, int stepsPerBeat = 2) { Ins = ins; Gain = gain; Send = send; Pattern = pattern; StepsPerBeat = stepsPerBeat; }
    }

    /// <summary>A piece: tempo, length in 4/4 bars, whether it loops, the reverb's tail and its parts.</summary>
    public sealed class Piece
    {
        public string Id;
        public float Bpm;
        public int Bars;
        public bool Loop;
        /// <summary>Seconds rendered past the end (folded back onto the start for a loop, so it wraps seamlessly).</summary>
        public float Tail = 4f;
        public float Room = 0.9f;
        public Part[] Parts;
        public float BarSeconds { get { return 4f * 60f / Bpm; } }
        public float Seconds { get { return Bars * BarSeconds; } }
    }

    /// <summary>
    /// The score, composed as data: an original Western score in D minor (title, a calm town layer and a tension
    /// layer on the same eight bars and tempo so they cross-fade in step, the high-noon cue with tolling bells and a
    /// held silence, the victory and defeat stings, and a motif per faction). Pattern notation, one token per step
    /// (an eighth note unless the part says otherwise), bar lines "|" ignored:
    /// <list type="bullet">
    /// <item>"D4", "F#3", "Bb2": a note; "!" after it accents, "?" softens; "A3+D4" plays notes together (a pinch).</item>
    /// <item>"@Dm": a strummed chord from <see cref="Chords"/>.</item>
    /// <item>"-": hold the last note one more step; ".": rest.</item>
    /// <item>Drums: "X" accent, "x" hit, "o" ghost.</item>
    /// </list>
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Score
    {
        public static readonly Dictionary<string, string> Chords = new Dictionary<string, string>
        {
            { "Dm", "D3 A3 D4 F4" }, { "D", "D3 A3 D4 F#4" }, { "F", "F2 C3 F3 A3 C4" }, { "C", "C3 E3 G3 C4 E4" },
            { "Bb", "Bb2 D3 F3 Bb3 D4" }, { "Gm", "G2 D3 G3 Bb3 D4" }, { "G", "G2 B2 D3 G3 B3" }, { "A", "A2 E3 A3 C#4 E4" },
            { "Em", "E2 B2 E3 G3 B3" },
        };

        // Eight bars in D minor: Dm Dm Bb F | C Dm Gm A. The town and tension layers share them.
        const string TownGuitar =
            "D2 A3 F3+D4 A3 A2 A3 F3+D4 A3 | D2 A3 F3+D4 A3 A2 A3 F3+D4 E4 | Bb1 F3 D3+Bb3 F3 F2 F3 D3+Bb3 F3 | F2 C4 A3+F4 C4 C3 C4 A3+F4 C4 | " +
            "C3 G3 E3+C4 G3 G2 G3 E3+C4 G3 | D2 A3 F3+D4 A3 A2 A3 F3+D4 A3 | G2 Bb3 G3+D4 Bb3 D3 Bb3 G3+D4 Bb3 | A2 C#4 A3+E4 C#4 E3 C#4 A3+E4 C#4";
        const string TownReed =
            "A4 - - - . . G4 F4 | E4 - D4 - - - . . | D4 - F4 - Bb4 - A4 G4 | A4 - - - - - . . | " +
            "G4 - E4 - C5 - Bb4 A4 | A4 - - - F4 - D4 - | D4 - G4 - Bb4 - A4 G4 | C#5 - - - A4 - - -";
        const string TownBrush = ". . o . . . o . | . . o . . . o . | . . o . . . o . | . . o . . . o o | . . o . . . o . | . . o . . . o . | . . o . . . o . | . . o . o . o o";
        const string TownBanjo = ". . . . . . . . | . . . . . . . . | . . . . . . . . | . . . . . . C5 A4 | . . . . . . . . | . . . . . . . . | . . . . . . . . | . . . . . . E5 C#5";

        const string Gallop = "X . o o x . o o X . o o x . o o";
        const string TensionChug =
            "D2 D2 D2 D2 D2 D2 F2 E2 | D2 D2 D2 D2 D2 D2 A1 C2 | Bb1 Bb1 Bb1 Bb1 Bb1 Bb1 C2 D2 | F2 F2 F2 F2 F2 F2 E2 C2 | " +
            "C2 C2 C2 C2 C2 C2 D2 E2 | D2 D2 D2 D2 D2 D2 F2 E2 | G1 G1 G1 G1 G1 G1 A1 Bb1 | A1 A1 A1 A1 A1 A1 C#2 E2";
        const string TensionBass = "D2 . . . A1 . . . | D2 . . . A1 . . . | Bb1 . . . F1 . . . | F1 . . . C2 . . . | C2 . . . G1 . . . | D2 . . . A1 . . . | G1 . . . D2 . . . | A1 . . . E2 . . .";
        const string TensionWhistle =
            "D5 - - - - - C5 A4 | D5 - - - - - . . | F5 - E5 D5 - - Bb4 - | C5 - - - - - . . | " +
            "E5 - G5 - E5 C5 - - | D5 - - - A4 - - - | Bb4 - D5 - G5 - F5 E5 | E5 - - - C#5 - - -";

        // Title: Dm F C Dm | Bb F Gm A, slower and broader.
        const string TitleStrum =
            "@Dm . @Dm @Dm . @Dm @Dm . | @F . @F @F . @F @F . | @C . @C @C . @C @C . | @Dm . @Dm @Dm . @Dm @Dm . | " +
            "@Bb . @Bb @Bb . @Bb @Bb . | @F . @F @F . @F @F . | @Gm . @Gm @Gm . @Gm @Gm . | @A . @A @A . @A @A .";
        const string TitleWhistle =
            "D5 - - - A4 - D5 E5 | F5 - - - E5 - C5 - | E5 - - - G5 - E5 C5 | D5 - - - - - - - | " +
            "D5 - F5 - Bb5 - A5 G5 | A5 - - - F5 - C5 - | D5 - Bb4 - G4 - Bb4 D5 | C#5 - - - - - . .";
        const string TitleReed = "D4 - - - - - - - | C4 - - - - - - - | E4 - - - - - - - | F4 - - - - - - - | D4 - - - - - - - | C4 - - - - - - - | D4 - - - - - - - | E4 - - - - - - -";
        const string TitleDrum = "X . . . x . . . | X . . . x . . . | X . . . x . . . | X . . . x . x . | X . . . x . . . | X . . . x . . . | X . . . x . . . | X . . . X . x x";
        const string TitleBanjo =
            ". . . . . . . . | . . . . . . . . | . . . . . . . . | . . . . . . . . | " +
            "D4 F4 Bb4 D5 Bb4 F4 D4 F4 | C4 F4 A4 C5 A4 F4 C4 F4 | D4 G4 Bb4 D5 Bb4 G4 D4 G4 | E4 A4 C#5 E5 C#5 A4 E4 A4";

        static readonly Piece[] Pieces =
        {
            new Piece { Id = "title", Bpm = 76, Bars = 8, Loop = true, Tail = 5f, Room = 1f, Parts = new[]
            {
                new Part(Instrument.Guitar, 0.55f, 0.25f, TitleStrum), new Part(Instrument.Whistle, 0.8f, 0.45f, TitleWhistle),
                new Part(Instrument.Reed, 0.3f, 0.3f, TitleReed), new Part(Instrument.Drum, 0.6f, 0.2f, TitleDrum),
                new Part(Instrument.Banjo, 0.3f, 0.2f, TitleBanjo), new Part(Instrument.Bell, 0.6f, 0.5f, "D4 . . . . . . ."),
            } },
            new Piece { Id = "town", Bpm = 88, Bars = 8, Loop = true, Tail = 4f, Parts = new[]
            {
                new Part(Instrument.Guitar, 0.7f, 0.2f, TownGuitar), new Part(Instrument.Reed, 0.55f, 0.3f, TownReed),
                new Part(Instrument.Brush, 0.6f, 0.1f, TownBrush), new Part(Instrument.Banjo, 0.35f, 0.2f, TownBanjo),
            } },
            new Piece { Id = "tension", Bpm = 88, Bars = 8, Loop = true, Tail = 4f, Room = 0.8f, Parts = new[]
            {
                new Part(Instrument.Drum, 0.75f, 0.15f, Repeat(Gallop, 8), 4), new Part(Instrument.Chug, 0.55f, 0.1f, TensionChug),
                new Part(Instrument.Bass, 0.6f, 0.05f, TensionBass), new Part(Instrument.Whistle, 0.65f, 0.4f, TensionWhistle),
            } },
            // The duel at noon: three tolls, then nothing but the held breath, then one reed note swelling.
            new Piece { Id = "highNoon", Bpm = 60, Bars = 3, Loop = false, Tail = 3f, Room = 1.1f, Parts = new[]
            {
                new Part(Instrument.Bell, 1f, 0.6f, "D3 . . . D3 . . . | D3 . . . . . . . | . . . . . . . ."),
                new Part(Instrument.Reed, 0.5f, 0.4f, ". . . . . . . . | . . . . . . . . | . . . . A3 - - -"),
                new Part(Instrument.Drum, 0.45f, 0.3f, ". . . . . . . . | . . . . . . . . | . . o . . . o ."),
            } },
            new Piece { Id = "victory", Bpm = 104, Bars = 4, Loop = false, Tail = 3f, Parts = new[]
            {
                new Part(Instrument.Guitar, 0.6f, 0.2f, "@D . @D @D . @D @D . | @G . @G @G . @G @A . | @D . @D @G . @G @A . | @D - - - - - - -"),
                new Part(Instrument.Whistle, 0.8f, 0.4f, "A4 - D5 - F#5 - E5 D5 | G5 - - F#5 E5 - - - | F#5 - D5 - G5 - F#5 E5 | D5 - - - - - - -"),
                new Part(Instrument.Bell, 0.5f, 0.5f, "D4 . . . . . . . | . . . . . . . . | . . . . . . . . | D5 . . . . . . ."),
                new Part(Instrument.Drum, 0.6f, 0.2f, "X . . x x . x . | X . . x x . x . | X . x . X . x x | X . . . . . . ."),
                new Part(Instrument.Horn, 0.45f, 0.35f, ". . . . . . . . | . . . . . . . . | D3 - - - G3 - A3 - | D4 - - - - - - -"),
                new Part(Instrument.Banjo, 0.3f, 0.2f, "D4 F#4 A4 D5 A4 F#4 D4 F#4 | G4 B4 D5 B4 G4 B4 E5 C#5 | D4 F#4 A4 D5 B4 G4 A4 C#5 | D5 . . . . . . ."),
            } },
            new Piece { Id = "defeat", Bpm = 66, Bars = 3, Loop = false, Tail = 3f, Parts = new[]
            {
                new Part(Instrument.Reed, 0.7f, 0.35f, "A4 - G4 - F4 - E4 - | D4 - - - F4 - E4 - | D4 - - - - - - -"),
                new Part(Instrument.Guitar, 0.5f, 0.2f, "@Dm . . . @Gm . . . | @Bb . . . @A . . . | @Dm . . . . . . ."),
                new Part(Instrument.Drum, 0.55f, 0.3f, "x . . . . . . . | x . . . . . . . | X . . . . . . ."),
                new Part(Instrument.Bell, 0.5f, 0.6f, ". . . . . . . . | . . . . . . . . | D4 . . . . . . ."),
            } },
            // Faction motifs.
            new Piece { Id = "compact", Bpm = 112, Bars = 2, Loop = false, Tail = 2f, Parts = new[]
            {
                new Part(Instrument.Guitar, 0.6f, 0.2f, "@G . @G @C . @D . . | @G . . . . . . ."),
                new Part(Instrument.Reed, 0.7f, 0.3f, "D5 . B4 D5 G5 - - - | . . . . . . . ."),
            } },
            new Piece { Id = "saints", Bpm = 80, Bars = 2, Loop = false, Tail = 2.5f, Room = 1.1f, Parts = new[]
            {
                new Part(Instrument.Bell, 0.8f, 0.6f, "E4 . . . Bb4 . . . | E5 . . . . . . ."),
                new Part(Instrument.Reed, 0.4f, 0.5f, "E3 - - - - - - - | - - - - . . . ."),
            } },
            new Piece { Id = "kin", Bpm = 120, Bars = 2, Loop = false, Tail = 2f, Parts = new[]
            {
                new Part(Instrument.Drum, 0.7f, 0.15f, "X . x x X . x x X . x x X . x x | X . . . . . . . . . . . . . . .", 4),
                new Part(Instrument.Whistle, 0.75f, 0.4f, "E5 F5 E5 D5 C5 D5 E5 - | B4 - - - . . . ."),
                new Part(Instrument.Bass, 0.5f, 0.05f, "E2 . . . E2 . . . | E2 . . . . . . ."),
            } },
            new Piece { Id = "dominion", Bpm = 104, Bars = 2, Loop = false, Tail = 2f, Parts = new[]
            {
                new Part(Instrument.Horn, 0.8f, 0.3f, "C3 . C3 G3 C4 - - - | Bb3 - G3 - C4 - - -"),
                new Part(Instrument.Snare, 0.6f, 0.15f, "X . x . X . x x | X . . . . . . ."),
                new Part(Instrument.Drum, 0.6f, 0.15f, "x . . . x . . . | x . . . . . . ."),
            } },
        };

        static string Repeat(string bar, int n) { var s = bar; for (int i = 1; i < n; i++) s += " | " + bar; return s; }

        public static int Count { get { return Pieces.Length; } }
        public static Piece Of(Cue c) { return Pieces[(int)c]; }
        public static string Id(Cue c) { return Pieces[(int)c].Id; }

        static Dictionary<string, Cue> byId;
        /// <summary>The cue with this id ("title", "town", "tension", "highNoon", "victory", "defeat", "compact", "saints", "kin", "dominion").</summary>
        public static bool TryParse(string id, out Cue c)
        {
            if (byId == null)
            {
                var d = new Dictionary<string, Cue>(Pieces.Length);
                for (int i = 0; i < Pieces.Length; i++) d[Pieces[i].Id] = (Cue)i;
                byId = d;
            }
            c = default;
            return id != null && byId.TryGetValue(id, out c);
        }

        // ---------------- Rendering ----------------

        struct Ev { public int Step, Hold; public float[] Hz; public float Vel; public bool Strum; }

        /// <summary>Midi number of "D4", "F#3", "Bb2"; -1 if it is not a note.</summary>
        public static int Midi(string tok)
        {
            if (string.IsNullOrEmpty(tok)) return -1;
            int pc;
            switch (tok[0]) { case 'C': pc = 0; break; case 'D': pc = 2; break; case 'E': pc = 4; break; case 'F': pc = 5; break; case 'G': pc = 7; break; case 'A': pc = 9; break; case 'B': pc = 11; break; default: return -1; }
            int i = 1;
            if (i < tok.Length && tok[i] == '#') { pc++; i++; }
            else if (i < tok.Length && tok[i] == 'b') { pc--; i++; }
            if (i >= tok.Length || !char.IsDigit(tok[i])) return -1;
            int oct = tok[i] - '0';
            return 12 * (oct + 1) + pc;
        }

        static List<Ev> Parse(string pattern)
        {
            var evs = new List<Ev>();
            int step = 0;
            foreach (var raw in pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (raw == "|") continue;
                if (raw == ".") { step++; continue; }
                if (raw == "-") { if (evs.Count > 0) { var e = evs[evs.Count - 1]; e.Hold++; evs[evs.Count - 1] = e; } step++; continue; }
                if (raw == "X" || raw == "x" || raw == "o")
                {
                    evs.Add(new Ev { Step = step, Hz = new[] { 0f }, Vel = raw == "X" ? 1f : raw == "x" ? 0.7f : 0.4f });
                    step++; continue;
                }
                string tok = raw; float vel = 0.8f;
                if (tok.EndsWith("!")) { vel = 1f; tok = tok.Substring(0, tok.Length - 1); }
                else if (tok.EndsWith("?")) { vel = 0.5f; tok = tok.Substring(0, tok.Length - 1); }
                bool strum = tok.StartsWith("@");
                string[] names = strum ? Chords[tok.Substring(1)].Split(' ') : tok.Split('+');
                var hz = new float[names.Length];
                for (int n = 0; n < names.Length; n++)
                {
                    int m = Midi(names[n]);
                    if (m < 0) throw new FormatException("Not a note: " + names[n] + " in " + raw);
                    hz[n] = Dsp.Hz(m);
                }
                evs.Add(new Ev { Step = step, Hz = hz, Vel = vel, Strum = strum });
                step++;
            }
            return evs;
        }

        /// <summary>How many steps a pattern spans.</summary>
        public static int Steps(string pattern)
        {
            int n = 0;
            foreach (var raw in pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (raw != "|") n++;
            return n;
        }

        static int Seed(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h; } }

        /// <summary>
        /// Renders a cue to mono samples, peak-normalised to <see cref="Synth.OneShotPeak"/> times 0.75. A loop comes
        /// back exactly <see cref="Piece.Seconds"/> long with its tail folded onto the start; a sting keeps its tail.
        /// </summary>
        public static float[] Render(Cue cue, int rate)
        {
            var p = Of(cue);
            int loop = (int)Math.Round(p.Seconds * rate);
            var mix = new float[loop + (int)(p.Tail * rate)];
            var send = new float[mix.Length];
            for (int pi = 0; pi < p.Parts.Length; pi++)
            {
                var part = p.Parts[pi];
                var rng = new Rng(Seed(p.Id) + pi * 977);
                var buf = new float[mix.Length];
                float stepSec = 60f / p.Bpm / part.StepsPerBeat;
                float prevHz = 0f;
                foreach (var e in Parse(part.Pattern))
                {
                    float held = (1 + e.Hold) * stepSec * (Instruments.Sustains(part.Ins) ? 0.96f : 1f);
                    // Humanise: a few milliseconds early or late, a little softer or harder.
                    float t = e.Step * stepSec + rng.Range(-0.004f, 0.006f);
                    float vel = e.Vel * rng.Range(0.9f, 1.05f);
                    for (int n = 0; n < e.Hz.Length; n++)
                    {
                        float spread = e.Strum ? 0.013f : 0.006f;
                        int at = (int)(Math.Max(0f, t + n * spread) * rate);
                        Instruments.Note(part.Ins, buf, at, rate, e.Hz[n], held, vel * (e.Strum ? 0.75f : 1f), prevHz, ref rng);
                    }
                    prevHz = e.Hz[e.Hz.Length - 1];
                }
                for (int i = 0; i < buf.Length; i++) { float v = buf[i] * part.Gain; mix[i] += v; send[i] += v * part.Send; }
            }
            Dsp.Reverb(send, rate, p.Room, 0.45f, 1f, false);
            for (int i = 0; i < mix.Length; i++) mix[i] += send[i];
            Dsp.DcBlock(mix, rate);
            Dsp.Fade(mix, rate, 0.002f, 0.5f);
            var y = p.Loop ? Dsp.Fold(mix, loop) : mix;
            return Dsp.Normalize(y, Synth.OneShotPeak * 0.75f);
        }
    }
}
