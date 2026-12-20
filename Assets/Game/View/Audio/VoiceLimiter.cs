namespace AgeOfVillages.View
{
    /// <summary>
    /// Decides which one-shots may play: a fixed number of voices, a per-sound cap and minimum spacing, and a peak
    /// budget: the sum of the peak amplitudes of every voice still playing never exceeds <see cref="Budget"/>, so the
    /// mix cannot clip whatever lines up. A louder or more important sound may cut a lower-priority one short; a voice
    /// that would get less than minGrant of its wanted level is dropped. Pure C#, driven by a clock in seconds.
    /// </summary>
    public sealed class VoiceLimiter
    {
        public struct Voice
        {
            public bool Active;
            public int Sound, Priority;
            public double Start, End;
            /// <summary>Peak amplitude this voice may reach in the mix.</summary>
            public float Amp;
        }

        readonly Voice[] voices;
        readonly double[] lastStart;
        public float Budget;
        public float MinGrant;
        /// <summary>Per sound its kind (-1 none) and per kind the most voices of it at once; null: no kinds.</summary>
        public int[] GroupOf, GroupMax;
        /// <summary>Called with the slot of a voice cut short to make room (not the one about to be reused), so its source stops.</summary>
        public System.Action<int> Cut;

        public VoiceLimiter(int maxVoices, int soundCount, float budget, float minGrant)
        {
            voices = new Voice[maxVoices];
            lastStart = new double[soundCount];
            for (int i = 0; i < soundCount; i++) lastStart[i] = double.NegativeInfinity;
            Budget = budget;
            MinGrant = minGrant;
        }

        public int Capacity { get { return voices.Length; } }
        public Voice this[int slot] { get { return voices[slot]; } }

        void Expire(double now)
        {
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active && voices[i].End <= now) voices[i].Active = false;
        }

        public int ActiveCount(double now)
        {
            Expire(now);
            int n = 0;
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active) n++;
            return n;
        }

        public int ActiveOf(int sound, double now)
        {
            Expire(now);
            int n = 0;
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active && voices[i].Sound == sound) n++;
            return n;
        }

        public int ActiveOfGroup(int group, double now)
        {
            Expire(now);
            int n = 0;
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active && GroupOf != null && GroupOf[voices[i].Sound] == group) n++;
            return n;
        }

        public float Used(double now)
        {
            Expire(now);
            float u = 0f;
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active) u += voices[i].Amp;
            return u;
        }

        /// <summary>
        /// Asks for a voice of a sound that plays from start to end (seconds) at peak amplitude amp. Returns the slot
        /// to play it on (a voice already there is cut) and the amplitude granted (at most amp), or -1.
        /// </summary>
        public int Start(int sound, double now, double start, double end, float amp, int priority, int maxPerSound, double minInterval, out float granted)
        {
            granted = 0f;
            if (amp <= 0f) return -1;
            Expire(now);
            if (start - lastStart[sound] < minInterval) return -1;
            if (ActiveOf(sound, now) >= maxPerSound) return -1;

            // Its kind is full: it may only take the place of one that matters less, or that is far quieter (further off).
            int group = GroupOf != null ? GroupOf[sound] : -1, loser = -1;
            if (group >= 0 && ActiveOfGroup(group, now) >= GroupMax[group])
            {
                for (int i = 0; i < voices.Length; i++)
                {
                    if (!voices[i].Active || GroupOf[voices[i].Sound] != group) continue;
                    if (voices[i].Priority > priority || (voices[i].Priority == priority && voices[i].Amp * 1.6f > amp)) continue;
                    if (loser < 0 || voices[i].Priority < voices[loser].Priority || (voices[i].Priority == voices[loser].Priority && voices[i].Amp < voices[loser].Amp)) loser = i;
                }
                if (loser < 0) return -1;
            }

            float free = Budget - Used(now);
            if (loser >= 0)
            {
                // Only if the new voice will then fit: otherwise cut nothing.
                if (free + voices[loser].Amp < amp * MinGrant) return -1;
                free += voices[loser].Amp;
                voices[loser].Active = false;
                if (Cut != null) Cut(loser);
            }
            int slot = -1;
            for (int i = 0; i < voices.Length; i++) if (!voices[i].Active) { slot = i; break; }
            // Would cutting every lower-priority voice even make it fit? If not, cut nothing.
            float lower = 0f; bool any = false;
            for (int i = 0; i < voices.Length; i++) if (voices[i].Active && voices[i].Priority < priority) { lower += voices[i].Amp; any = true; }
            if (slot < 0 && !any) return -1;
            if ((amp < free + lower ? amp : free + lower) < amp * MinGrant) return -1;
            // Make room: cut the least important, then oldest, voice below this one's priority.
            while (free < amp || slot < 0)
            {
                int victim = Weakest(priority);
                if (victim < 0) break;
                free += voices[victim].Amp;
                voices[victim].Active = false;
                if (slot < 0) slot = victim;
                else if (Cut != null) Cut(victim);
            }
            if (slot < 0) return -1;
            float g = amp < free ? amp : free;
            if (g < amp * MinGrant) return -1;
            voices[slot] = new Voice { Active = true, Sound = sound, Priority = priority, Start = start, End = end, Amp = g };
            lastStart[sound] = start;
            granted = g;
            return slot;
        }

        int Weakest(int below)
        {
            int pick = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].Active || voices[i].Priority >= below) continue;
                if (pick < 0 || voices[i].Priority < voices[pick].Priority
                    || (voices[i].Priority == voices[pick].Priority && voices[i].Start < voices[pick].Start)) pick = i;
            }
            return pick;
        }

        public void Clear()
        {
            for (int i = 0; i < voices.Length; i++) voices[i].Active = false;
            for (int i = 0; i < lastStart.Length; i++) lastStart[i] = double.NegativeInfinity;
        }
    }
}
