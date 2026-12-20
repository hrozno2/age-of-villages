namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// The hags' blight, 0 to 100 a region. It stirs at the hags' mark once that is found, fills the Elder Pact's own
    /// lands when it rises, and creeps from those into the regions beside them, one step and no further: land it has
    /// only sickened does not pass it on. A fort slows it, and a strong one stops it. At 100 the region is lost: its
    /// people leave and it lies unclaimed, for anyone to take back. A capital sickens but is never lost, a faction's
    /// last regions are left to it, and one region at most goes in a round. Taking a source region from the Elder Pact
    /// breaks its blight at once, and with no source beside it land heals by itself. Whole numbers only, no dice.
    /// </summary>
    public sealed partial class CampaignGame
    {
        /// <summary>The amounts an <see cref="EventKind.Blight"/> event carries.</summary>
        public const int BlightSeen = 1, BlightDeep = 2, BlightLost = 3, BlightBroken = 4;

        public int BlightOf(int territory)
        {
            return State.Blight != null && territory >= 0 && territory < State.Blight.Length ? State.Blight[territory] : 0;
        }

        /// <summary>How much the blight of this region grows this round (negative: it heals).</summary>
        public int BlightStep(int i)
        {
            if (!Story) return 0;
            if (IsElder(State.Owner[i])) return Rules.BlightHome;
            if (!State.ElderEntered && i == Defs.StoryHags && HasBeat(StoryBeat.Hags)) return Rules.BlightSpread;
            int sources = 0;
            foreach (int k in Defs.Territories[i].Links) if (IsElder(State.Owner[k])) sources++;
            if (sources == 0) return -Rules.BlightHeal;
            if (sources > Rules.BlightMaxSources) sources = Rules.BlightMaxSources;
            int step = sources * Rules.BlightSpread - State.Fort[i] * Rules.BlightFortSlow;
            return step > 0 ? step : 0;
        }

        /// <summary>Rounds until this region is lost if nothing is done, or -1 when it will not be.</summary>
        public int BlightRounds(int i)
        {
            if (!CanRot(i)) return -1;
            int step = BlightStep(i);
            return step <= 0 ? -1 : (100 - BlightOf(i) + step - 1) / step;
        }

        bool CanRot(int i)
        {
            int o = State.Owner[i];
            return State.ElderEntered && o >= 0 && !IsElder(o) && !Defs.Territories[i].Capital && Held(o) > Rules.BlightSpare;
        }

        // The end of a round.
        void BlightRound()
        {
            if (!Story) return;
            if (State.Blight == null || State.Blight.Length != TerritoryCount) State.Blight = new int[TerritoryCount];
            int lost = -1;
            for (int i = 0; i < TerritoryCount; i++)
            {
                int was = State.Blight[i], now = was + BlightStep(i);
                if (!State.ElderEntered && now > Rules.BlightStirCap) now = was > Rules.BlightStirCap ? was : Rules.BlightStirCap;
                if (now < 0) now = 0;
                if (now > 100) now = 100;
                State.Blight[i] = now;
                int o = State.Owner[i];
                if (IsElder(o) || now <= was) continue;
                if (now >= 100 && lost < 0 && CanRot(i)) lost = i;
                else if (o == State.Player && was < 1) Add(EventKind.Blight, Elder, o, i, BlightSeen, "", -1);
                else if (o == State.Player && was < Rules.BlightDeepAt && now >= Rules.BlightDeepAt) Add(EventKind.Blight, Elder, o, i, BlightDeep, "", -1);
            }
            if (lost >= 0) Rot(lost);
        }

        void Rot(int i)
        {
            int o = State.Owner[i];
            State.Owner[i] = -1;
            State.Fort[i] = 0;
            for (int k = State.Leases.Count - 1; k >= 0; k--)
                if (State.Leases[k].Territory == i) State.Leases.RemoveAt(k);
            State.Blight[i] = Rules.BlightAfterLoss;
            Add(EventKind.Blight, Elder, o, i, BlightLost, "", -1);
            Lost(o, Elder, i);
            RefreshUnity();
        }

        // New people on sick land clear most of it at once, whoever held it before.
        void BreakBlight(int i, int from, int by)
        {
            if (State.Blight == null || IsElder(by) || State.Blight[i] <= 0) return;
            State.Blight[i] = State.Blight[i] * Rules.BlightFreedPercent / 100;
            Add(EventKind.Blight, by, from, i, BlightBroken, "", -1);
        }
    }
}
