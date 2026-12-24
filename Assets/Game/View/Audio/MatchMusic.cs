using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Which song a match plays, and how loud: a fight song while there is a fight worth one, else a calm song, and after every
    /// song a rest with only the sounds of the world. Each kind goes through its songs in turn; a calm song that a fight broke
    /// off goes on where it was. It only decides: the <see cref="AudioEngine"/> plays it.
    /// </summary>
    public sealed class MatchMusic
    {
        /// <summary>One kind of song: which of them is on, where in it, and how loud 0..1 (0: it does not play).</summary>
        public sealed class Deck
        {
            public int Song = -1;
            public float At, Level;
            readonly float[] seconds, from;

            /// <param name="seconds">How long each song is.</param>
            /// <param name="from">The second each song starts at (missing: its beginning).</param>
            public Deck(float[] seconds, float[] from) { this.seconds = seconds; this.from = from; }

            public float Left { get { return Song < 0 ? 0f : seconds[Song] - At; } }

            public void Next()
            {
                if (seconds.Length == 0) return;
                Song = (Song + 1) % seconds.Length;
                At = Song < from.Length ? from[Song] : 0f;
                Level = 0f;
            }

            public void Turn(bool on, float fade, float dt)
            {
                Level = Mathf.MoveTowards(Level, on ? 1f : 0f, dt / fade);
                if (Level > 0f) At += dt;
            }
        }

        const float HushSeconds = 0.6f;

        public readonly Deck Calm, Fight;
        readonly MusicTuning t;
        bool fighting;
        double clock, calmFrom, fightFrom; // no song of the kind before then: the rests

        public MatchMusic(MusicTuning tuning, float[] calm, float[] fight)
        {
            t = tuning;
            Calm = new Deck(calm, new float[0]);
            Fight = new Deck(fight, tuning.fightFrom);
        }

        /// <summary>A match begins: with the next calm song, at once.</summary>
        public void Begin()
        {
            fighting = false;
            calmFrom = fightFrom = clock;
            Calm.Next();
            Fight.Level = 0f;
        }

        /// <summary>One frame. The fight level: 1 is a fight worth its music. Hush: all of it falls silent (High noon, the end).</summary>
        public void Step(float dt, float fight, bool hush)
        {
            clock += dt;
            if (fighting && (fight < t.fightOver || Fight.Left <= t.fall)) { fighting = false; calmFrom = fightFrom = clock + t.rest; }
            else if (!fighting && fight >= 1f && clock >= fightFrom) { fighting = true; Fight.Next(); }
            if (Calm.Left <= t.fade) { calmFrom = clock + t.rest; if (Calm.Level <= 0f) Calm.Next(); }
            Fight.Turn(fighting && !hush, hush ? HushSeconds : fighting ? t.rise : t.fall, dt);
            Calm.Turn(!fighting && !hush && clock >= calmFrom, hush ? HushSeconds : t.fade, dt);
        }
    }
}
