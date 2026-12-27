using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// "The Race for Kade": the story laid over the conquest rules. Act I, the nations race for the relics of the
    /// unknown lands. Act II, the finds at the story's three regions (the ancient elves thawed, the hags' mark, the
    /// Glacians woken). Act III, the Elder Pact (the hag covens and the Glacians they deceived) enters as a fifth power,
    /// its Dread rises each round, and the player must bring every rival nation under one Banner, by oath (sworn) or
    /// by force (taken), before The Black Spire can be attacked. That attack is the final battle; winning it wins the
    /// campaign, with an ending named for how the nations were united. All of it is off when the data has no faction
    /// marked "elder".
    /// </summary>
    public sealed partial class CampaignGame
    {
        /// <summary>Whether the story rules are on (the data names an Elder Pact).</summary>
        public bool Story { get { return Defs.Elder >= 0; } }
        /// <summary>The Elder Pact's faction index, or -1.</summary>
        public int Elder { get { return Defs.Elder; } }
        public bool IsElder(int f) { return f >= 0 && f == Defs.Elder; }
        /// <summary>A nation other than the player's (not the Elder Pact).</summary>
        public bool IsRival(int f) { return f >= 0 && f < FactionCount && f != State.Player && !IsElder(f); }
        /// <summary>The Black Spire: the Elder Pact's seat and the final battle's ground; -1 with the story off.</summary>
        public int Spire { get { return Story ? Capital(Defs.Elder) : -1; } }
        public bool ElderEntered { get { return State.ElderEntered; } }
        public int Dread { get { return State.Dread; } }
        public Ending Ending { get { return State.Ending; } }
        public IReadOnlyList<int> Beats { get { return State.Beats; } }
        public bool HasBeat(StoryBeat b) { return State.Beats.Contains((int)b); }

        /// <summary>1 the race, 2 from the thawing of the ancient elves, 3 once the Elder Pact is on the map.</summary>
        public int Act
        {
            get
            {
                if (!Story) return 1;
                if (State.ElderEntered) return 3;
                return Defs.StoryElves >= 0 && IsDiscovered(Defs.StoryElves) ? 2 : 1;
            }
        }

        /// <summary>Whether the story has said who these people are. The three that sleep or hide are strangers until they are found, or until the Elder Pact shows itself.</summary>
        public bool Named(string race)
        {
            if (!Story) return true;
            switch (race)
            {
                case "hag": return HasBeat(StoryBeat.Hags) || HasBeat(StoryBeat.Pact);
                case "glacian": return HasBeat(StoryBeat.Glacians) || HasBeat(StoryBeat.Pact);
                case "ancient_elf": return HasBeat(StoryBeat.Elves);
                default: return true;
            }
        }

        // ---- relics --------------------------------------------------------------------------------------------

        /// <summary>The faction carrying the relic of this region, or -1 (still in the ground, or the region has none).</summary>
        public int TreasureHolder(int territory)
        {
            return State.Treasure != null && territory >= 0 && territory < State.Treasure.Length ? State.Treasure[territory] : -1;
        }

        /// <summary>How many relics the faction carries.</summary>
        public int Treasures(int faction)
        {
            int n = 0;
            foreach (var tr in Defs.Treasures) if (TreasureHolder(tr.Index) == faction) n++;
            return n;
        }

        /// <summary>The relic the player would hand over next: the one found last. -1 with none.</summary>
        public int TreasureToGive()
        {
            int p = State.Player;
            for (int k = State.DiscoveredOrder.Count - 1; k >= 0; k--)
            {
                int t = State.DiscoveredOrder[k];
                if (Defs.TreasureAt(t) != null && TreasureHolder(t) == p) return t;
            }
            foreach (var tr in Defs.Treasures) if (TreasureHolder(tr.Index) == p) return tr.Index;
            return -1;
        }

        // A region has just been discovered by f: its relic goes with the finder, and the story's finds are told.
        void Found(int territory, int f)
        {
            // Its people send that relic only to a player who left them in peace: whoever marches in finds none.
            var gift = Defs.Deal(territory);
            bool hidden = f == State.Player && gift != null && gift.Kind == DealKind.Gift;
            if (State.Treasure != null && Defs.TreasureAt(territory) != null && State.Treasure[territory] < 0 && !hidden)
            {
                State.Treasure[territory] = f;
                Add(EventKind.Treasure, f, -1, territory, 0, "", -1);
            }
            if (!Story) return;
            if (territory == Defs.StoryElves) Beat(StoryBeat.Elves);
            if (territory == Defs.StoryHags) Beat(StoryBeat.Hags);
            if (territory == Defs.StoryGlacians) Beat(StoryBeat.Glacians);
        }

        // Relics add to a battle after the caps on what held land gives; their buildings have a cap of their own.
        void AddTreasures(BattleBonus b, int faction)
        {
            int buildings = 0;
            foreach (var tr in Defs.Treasures)
            {
                if (TreasureHolder(tr.Index) != faction) continue;
                b.StartGold += tr.StartGold;
                b.WavePercent += tr.WavePercent;
                if (!string.IsNullOrEmpty(tr.FreeBuilding) && buildings < Rules.MaxTreasureBuildings) { b.FreeBuildings.Add(tr.FreeBuilding); buildings++; }
            }
        }

        internal void Beat(StoryBeat beat)
        {
            if (State.Beats.Contains((int)beat)) return;
            State.Beats.Add((int)beat);
            Add(EventKind.Story, -1, -1, -1, (int)beat, "", -1);
        }

        // ---- the Banner ----------------------------------------------------------------------------------------

        /// <summary>How a rival nation stands toward the player: taken (its capital is the player's), sworn, or apart.</summary>
        public UnityState UnityOf(int f)
        {
            if (!IsRival(f)) return UnityState.Apart;
            if (State.Owner[Capital(f)] == State.Player) return UnityState.Taken;
            return State.Factions[f].Sworn && State.Factions[f].Alive ? UnityState.Sworn : UnityState.Apart;
        }

        /// <summary>How many rival nations stand this way.</summary>
        public int UnityCount(UnityState u)
        {
            int n = 0;
            for (int f = 0; f < FactionCount; f++) if (IsRival(f) && UnityOf(f) == u) n++;
            return n;
        }

        public int RivalCount { get { int n = 0; for (int f = 0; f < FactionCount; f++) if (IsRival(f)) n++; return n; } }

        /// <summary>The Banner flies once the Elder Pact is on the map and every rival nation is sworn or taken.</summary>
        public bool BannerFlying { get { return Story && State.ElderEntered && UnityCount(UnityState.Apart) == 0; } }

        /// <summary>The ending a win would have now: all sworn, all taken, or mixed.</summary>
        public Ending EndingNow
        {
            get
            {
                if (!Story) return Ending.None;
                int sworn = UnityCount(UnityState.Sworn), taken = UnityCount(UnityState.Taken);
                if (sworn + taken < RivalCount) return Ending.LastMarch;
                return taken == 0 ? Ending.OpenHand : sworn == 0 ? Ending.IronRoad : Ending.LongTable;
            }
        }

        /// <summary>The Black Spire falls to no single nation: only the player may attack it, and only under the Banner (or on a last march, see <see cref="LastMarch"/>).</summary>
        public bool SpireBarred(int f, int territory)
        {
            return Story && territory == Spire && !IsElder(f) && !(f == State.Player && (BannerFlying || LastMarch));
        }

        /// <summary>
        /// Whether the player may march on this region from where it stands: next to its own land, or The Black Spire when
        /// the road to it is open. The Spire has one neighbour, so that road is open to a last march from anywhere, and
        /// under the Banner also once the Dread is full or a sworn nation holds the land before it. Without this, a player
        /// shut in behind a rival that holds the rest of the map could never end the campaign.
        /// </summary>
        public bool Reaches(int territory) { return Borders(State.Player, territory) || (territory == Spire && RoadOpen); }

        bool RoadOpen
        {
            get
            {
                if (LastMarch) return true;
                if (!BannerFlying) return false;
                if (State.Dread >= Rules.DreadCap) return true;
                foreach (int k in Defs.Territories[Spire].Links)
                    if (UnityOf(State.Owner[k]) == UnityState.Sworn) return true;
                return false;
            }
        }

        /// <summary>Everything that keeps this rival from swearing now, in the order a screen would list it; empty when it will.</summary>
        public List<SwearBlock> SwearBlocks(int f)
        {
            var r = new List<SwearBlock>();
            if (!Story || !IsRival(f)) { r.Add(SwearBlock.NotANation); return r; }
            if (!State.Factions[f].Alive && UnityOf(f) != UnityState.Taken) { r.Add(SwearBlock.Gone); return r; }
            if (UnityOf(f) == UnityState.Taken) { r.Add(SwearBlock.Taken); return r; }
            if (State.Factions[f].Sworn) { r.Add(SwearBlock.AlreadySworn); return r; }
            int p = State.Player;
            if (State.Phase != CampaignPhase.PlayerTurn) r.Add(SwearBlock.NotYourTurn);
            if (!State.ElderEntered) r.Add(SwearBlock.TooEarly);
            if (StanceOf(p, f) != Stance.Pact) r.Add(SwearBlock.NoPact);
            if (Relation(p, f) < Rules.SwornRelation) r.Add(SwearBlock.Relation);
            var d = Defs.Factions[f].Demand;
            var m = MemoryOf(f, p);
            if (d.NoBrokenFaith && m.Betrayals + m.Broken > 0) r.Add(SwearBlock.BrokenFaith);
            if (d.PeaceTurns > 0 && PeaceTurnsLeft(f) > 0) r.Add(SwearBlock.PeaceTurns);
            if (d.Unfortified.Length > 0 && FortsOn(d.Unfortified) > 0) r.Add(SwearBlock.Fortified);
            if (State.Factions[p].Gold < d.Gold) r.Add(SwearBlock.Gold);
            if (State.Factions[p].Food < d.Food) r.Add(SwearBlock.Food);
            if (Treasures(p) < d.Treasures) r.Add(SwearBlock.Treasure);
            if (d.Regions > 0 && CedeRegion(f) < 0) r.Add(SwearBlock.Region);
            return r;
        }

        /// <summary>The first thing in the way of this rival's oath, or None.</summary>
        public SwearBlock CanSwear(int f)
        {
            var r = SwearBlocks(f);
            return r.Count == 0 ? SwearBlock.None : r[0];
        }

        /// <summary>Turns still to wait before a rival that asks for quiet (its demand's PeaceTurns) forgives the last march on it.</summary>
        public int PeaceTurnsLeft(int f)
        {
            int need = Defs.Factions[f].Demand.PeaceTurns, at = State.Factions[f].AttackedTurn;
            if (need <= 0 || at <= 0) return 0;
            int left = need - (State.Turn - at);
            return left > 0 ? left : 0;
        }

        /// <summary>How many of the player's regions with this special carry a fort.</summary>
        public int FortsOn(string special)
        {
            int n = 0;
            for (int i = 0; i < State.Owner.Length; i++)
                if (State.Owner[i] == State.Player && State.Fort[i] > 0 && Defs.Territories[i].Special == special) n++;
            return n;
        }

        /// <summary>
        /// The region the player would hand this rival for its oath: the poorest one next to the rival's land, never the
        /// player's capital; with none next to it, the poorest anywhere. -1 with nothing to give (its last region
        /// is never handed over).
        /// </summary>
        public int CedeRegion(int f)
        {
            int p = State.Player, cap = Capital(p), best = -1, bestWorth = 0;
            bool bestNear = false;
            if (Held(p) <= 1) return -1;
            for (int i = 0; i < State.Owner.Length; i++)
            {
                if (State.Owner[i] != p || i == cap || (Story && i == Spire)) continue;
                bool near = Borders(f, i);
                int worth = Defs.Territories[i].Gold + Defs.Territories[i].Food;
                if (best < 0 || (near && !bestNear) || (near == bestNear && worth < bestWorth)) { best = i; bestWorth = worth; bestNear = near; }
            }
            return best;
        }

        /// <summary>
        /// Takes a rival's oath to the Banner: it must be in a pact with the player, warm enough, and its demand met.
        /// What the demand asks is handed over (gold, food, the relic found last, a region); the rival keeps its lands,
        /// marches with the player against the Elder Pact, and will not turn on the player while the pact holds.
        /// </summary>
        public ActionResult Swear(int f)
        {
            var block = CanSwear(f);
            if (block == SwearBlock.NotYourTurn) return ActionResult.NotYourTurn;
            if (block == SwearBlock.NotANation || block == SwearBlock.Gone) return ActionResult.Unknown;
            if (block == SwearBlock.AlreadySworn || block == SwearBlock.Taken) return ActionResult.AlreadyActed;
            if (block == SwearBlock.NoPact) return ActionResult.NoPact;
            if (block == SwearBlock.Gold || block == SwearBlock.Food || block == SwearBlock.Treasure || block == SwearBlock.Region) return ActionResult.CannotAfford;
            if (block != SwearBlock.None) return ActionResult.Refused;
            int p = State.Player;
            var d = Defs.Factions[f].Demand;
            var ps = State.Factions[p];
            var fs = State.Factions[f];
            ps.Gold -= d.Gold; fs.Gold += d.Gold;
            ps.Food -= d.Food; fs.Food += d.Food;
            for (int k = 0; k < d.Treasures; k++)
            {
                int t = TreasureToGive();
                if (t < 0) break;
                State.Treasure[t] = f;
                Add(EventKind.TreasureGiven, p, f, t, 0, "", -1);
            }
            for (int k = 0; k < d.Regions; k++)
            {
                int t = CedeRegion(f);
                if (t < 0) break;
                State.Owner[t] = f;
                State.Fort[t] = 0;
                for (int i = State.Leases.Count - 1; i >= 0; i--)
                    if (State.Leases[i].Territory == t) State.Leases.RemoveAt(i);
                Add(EventKind.Ceded, p, f, t, 0, "", -1);
            }
            fs.Sworn = true;
            Shift(f, p, Rules.PactGain);
            RefreshUnity();
            return ActionResult.Ok;
        }

        /// <summary>Pulls down the fort on a region of the player's (a nation may ask for it); the gold is not returned.</summary>
        public ActionResult Unfortify(int territory)
        {
            if (!PlayerTurn) return ActionResult.NotYourTurn;
            if (territory < 0 || territory >= TerritoryCount) return ActionResult.Unknown;
            if (State.Owner[territory] != State.Player) return ActionResult.NotYours;
            if (State.Fort[territory] <= 0) return ActionResult.AtMax;
            State.Fort[territory] = 0;
            Add(EventKind.Fortified, State.Player, -1, territory, 0, "", -1);
            return ActionResult.Ok;
        }

        // Reports each rival's change of standing once, and the Banner's rising and falling.
        void RefreshUnity()
        {
            if (!Story) return;
            int p = State.Player;
            for (int f = 0; f < FactionCount; f++)
            {
                if (!IsRival(f)) continue;
                var fs = State.Factions[f];
                int u = (int)UnityOf(f);
                if (u == fs.Unity) continue;
                fs.Unity = u;
                Add(EventKind.Unity, f, p, -1, u, u == (int)UnityState.Sworn ? CampaignEvents.Pact : "", u == (int)UnityState.Sworn ? f : -1);
            }
            bool up = BannerFlying;
            if (up == State.BannerUp) return;
            State.BannerUp = up;
            Add(EventKind.Banner, p, -1, -1, up ? 1 : 0, "", -1);
            if (up) Beat(StoryBeat.Banner);
        }

        // In a battle between the player and the Elder Pact, every rival under the Banner brings what the data says
        // for how it came (sworn or taken); at The Black Spire that battle is the final one, and the hags' city brings its own.
        void AddBanner(BattleSetup b)
        {
            if (!Story) return;
            int p = State.Player;
            bool playerAttacks = b.Attacker == p && IsElder(b.Defender), playerDefends = b.Defender == p && IsElder(b.Attacker);
            if (!playerAttacks && !playerDefends) return;
            var mine = playerAttacks ? b.AttackerBonus : b.DefenderBonus;
            for (int f = 0; f < FactionCount; f++)
            {
                if (!IsRival(f)) continue;
                var u = UnityOf(f);
                if (u == UnityState.Apart) continue;
                Add(mine, u == UnityState.Sworn ? Defs.Factions[f].Sworn : Defs.Factions[f].Taken);
                b.Joined.Add(Defs.Factions[f].Id);
                b.JoinedSworn.Add(u == UnityState.Sworn);
            }
            if (playerAttacks && b.Territory == Spire)
            {
                b.Final = true;
                Add(b.DefenderBonus, Defs.Factions[Elder].Final);
            }
        }

        static void Add(BattleBonus to, BonusDef from)
        {
            to.StartGold += from.StartGold;
            to.WavePercent += from.WavePercent;
            foreach (var id in from.FreeBuildings) to.FreeBuildings.Add(id);
        }

        // ---- the Elder Pact ------------------------------------------------------------------------------------

        /// <summary>How much the Dread rises a turn, on this difficulty.</summary>
        public int DreadRise
        {
            get
            {
                int rise = Rules.DreadPerTurn + Rules.DreadPerTaken * UnityCount(UnityState.Taken);
                return Difficulty == null ? rise : System.Math.Max(1, Percent(rise, Difficulty.DreadPercent));
            }
        }

        // The end of a round: the Elder Pact enters once the Glacians have been woken; after that its Dread rises
        // and the lands of nations held by force cost food.
        void StoryRound()
        {
            if (!Story) return;
            if (!State.ElderEntered)
            {
                if (Defs.StoryGlacians < 0 || IsDiscovered(Defs.StoryGlacians)) { if (Defs.StoryGlacians >= 0) EnterElder(); }
                return;
            }
            int p = State.Player;
            int dread = State.Dread + DreadRise;
            if (dread > Rules.DreadCap) dread = Rules.DreadCap;
            if (dread != State.Dread) { State.Dread = dread; Add(EventKind.Dread, Elder, -1, -1, dread, "", -1); }
            int unrest = 0;
            for (int f = 0; f < FactionCount; f++)
            {
                if (!IsRival(f) || UnityOf(f) != UnityState.Taken) continue;
                foreach (int home in Homes(f)) if (State.Owner[home] == p) unrest += Rules.UnrestFood;
            }
            var ps = State.Factions[p];
            if (unrest > ps.Food) unrest = ps.Food;
            if (unrest > 0) { ps.Food -= unrest; Add(EventKind.Unrest, p, -1, -1, unrest, "", -1); }
        }

        /// <summary>A faction's home regions: its capital and the lands it started with.</summary>
        public List<int> Homes(int f)
        {
            var r = new List<int> { Capital(f) };
            foreach (var id in Defs.Factions[f].Start) { int k = Defs.Territory(id); if (k >= 0 && !r.Contains(k)) r.Add(k); }
            return r;
        }

        // The Elder Pact rises over its home regions. Empty ones and a rival's are simply its own; the player's are
        // each fought for (see StartContest).
        void EnterElder()
        {
            int e = Elder;
            State.ElderEntered = true;
            State.Factions[e].Alive = true;
            for (int g = 0; g < FactionCount; g++)
            {
                if (g == e) continue;
                State.Stances[State.Pair(e, g)] = State.Stances[State.Pair(g, e)] = Stance.War;
                State.StanceTurn[State.Pair(e, g)] = State.StanceTurn[State.Pair(g, e)] = State.Turn;
            }
            foreach (int h in Homes(e))
            {
                int o = State.Owner[h];
                if (o == State.Player) { State.Contests.Add(h); continue; }
                State.Owner[h] = e;
                State.Fort[h] = Rules.ElderStartFort > Rules.FortifyMax ? Rules.FortifyMax : Rules.ElderStartFort;
                for (int i = State.Leases.Count - 1; i >= 0; i--)
                    if (State.Leases[i].Territory == h) State.Leases.RemoveAt(i);
                Add(EventKind.ElderRose, e, o, h, 0, "", -1);
                if (o >= 0) Lost(o, e, h);
            }
            Beat(StoryBeat.Pact);
            RefreshUnity();
        }

        // The next of the Elder Pact's claims on the player's land becomes a battle; true when one now waits.
        bool StartContest()
        {
            while (State.Contests.Count > 0 && State.Phase == CampaignPhase.PlayerTurn)
            {
                int t = State.Contests[0];
                State.Contests.RemoveAt(0);
                if (State.Owner[t] != State.Player) continue;
                if (StartAttack(Elder, t)) return true;
            }
            return false;
        }

        // The Elder Pact's turn: now and then a fort on a threatened region, and a strike on the best land in reach,
        // more often as the Dread rises; a home region it has lost comes first.
        bool ElderTurn(int e)
        {
            if (Roll(100) < Rules.ElderFortifyChance)
            {
                int best = -1, bestScore = int.MinValue;
                for (int i = 0; i < TerritoryCount; i++)
                {
                    if (State.Owner[i] != e || State.Fort[i] >= Rules.FortifyMax) continue;
                    int threat = 0;
                    foreach (int k in Defs.Territories[i].Links) if (State.Owner[k] >= 0 && State.Owner[k] != e) threat++;
                    if (threat == 0 && i != Spire) continue;
                    int score = threat * 10 + (i == Spire ? 5 : 0) - State.Fort[i] * 20;
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                if (best >= 0) { State.Fort[best]++; Add(EventKind.Fortified, e, -1, best, State.Fort[best], "", -1); }
            }
            if (Roll(100) >= Rules.ElderStrikeChance + State.Dread * Rules.ElderStrikePerDread / 100) return false;
            int target = KeepWord(e, ElderTarget(e), false); // what it announced (CampaignIntent.cs)
            return target >= 0 && StartAttack(e, target);
        }
    }
}
