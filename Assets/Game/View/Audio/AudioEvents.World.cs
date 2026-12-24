using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The second half of <see cref="AudioEvents"/>: hero wells and bottles, the town wall, building levels, hall tiers and
    /// research, work at the resource points and felled trees, the stores running empty, capture points, objectives, the
    /// map's own events, lightning, the peoples' powers, team calls and the house rules. Each is a difference against the
    /// last tick or a new entry in one of the sim's event lists; nothing is written and nothing allocated once warm.
    /// </summary>
    public sealed partial class AudioEvents
    {
        readonly Dictionary<int, int> levels = new Dictionary<int, int>();
        readonly Dictionary<int, byte> haulers = new Dictionary<int, byte>();
        int[] tiers = new int[0], calls = new int[0], carried = new int[0], points = new int[0], powers = new int[0];
        bool[] roaring = new bool[0];
        int[] siteSoundAt = new int[0];
        int researchSeen, fortSeen, mapSeen, objectiveSeen, rulesSeen, strikesSeen;
        int shortageAt = Never, towerAlertAt = Never;

        void ResetWorld(Match m)
        {
            var s = m.State;
            levels.Clear(); haulers.Clear();
            levels.EnsureCapacity(256); haulers.EnsureCapacity(256);
            if (s.Tech != null) foreach (var b in s.Tech.Buildings) levels[b.BuildingId] = b.Level;
            foreach (var h in s.Gather.Haulers) haulers[h.Id] = (byte)h.State;
            int n = s.Players.Length;
            tiers = new int[n]; calls = new int[n]; roaring = new bool[n]; powers = new int[n * Powers];
            for (int p = 0; p < n; p++)
            {
                tiers[p] = TownTech.HallTier(s, p);
                calls[p] = CallsOf(s, p);
                roaring[p] = Roars(s, p);
                for (int k = 0; k < Powers; k++) powers[p * Powers + k] = PowerCooldown(s, p, k);
            }
            carried = new int[s.Builders != null ? s.Builders.Length : 0];
            for (int i = 0; i < carried.Length; i++) carried[i] = s.Builders[i] != null ? s.Builders[i].HandCarry : 0;
            points = new int[s.Points != null ? s.Points.Length : 0];
            for (int i = 0; i < points.Length; i++) points[i] = s.Points[i].Owner;
            siteSoundAt = new int[s.Lane.Events.Sites.Length];
            for (int i = 0; i < siteSoundAt.Length; i++) siteSoundAt[i] = Never;
            researchSeen = ResearchDone(s);
            fortSeen = s.Fort.Total; mapSeen = s.Lane.Events.Total;
            objectiveSeen = s.Objective.Dropped + s.Objective.Events.Count;
            rulesSeen = s.HouseRules.Total; strikesSeen = s.Storm.Total;
            shortageAt = towerAlertAt = Never;
        }

        /// <summary>A shot that leaves a bullet in a wall; blows, bites, sparks and bottles do not.</summary>
        static bool IsBullet(Sound? s)
        {
            switch (s)
            {
                case Sound.ShotPistol: case Sound.ShotRifle: case Sound.ShotShotgun: case Sound.TowerShot: case Sound.TowerGatling: case Sound.Cannon: return true;
                default: return false;
            }
        }

        /// <summary>How much of a tower stands: 4 nearly whole, then a step at each of 90, 75, 50 and 25 percent.</summary>
        static int Quarter(int hp, int top)
        {
            long part = top > 0 ? hp * 100L / top : 100;
            return part >= 90 ? 4 : part >= 75 ? 3 : part >= 50 ? 2 : part >= 25 ? 1 : 0;
        }

        static int CallsOf(MatchState s, int p) { return s.Support != null && p < s.Support.Sides.Length && s.Support.Sides[p] != null ? s.Support.Sides[p].CallsIssued : 0; }
        static bool Roars(MatchState s, int p) { var r = s.Peoples.Ruckus.Roar; return r != null && p < r.Length && r[p]; }

        // The peoples' powers: a cooldown that jumps up was just used.
        const int Powers = 5;
        static int PowerCooldown(MatchState s, int p, int k)
        {
            var c = k == 0 ? s.Groves.RegrowCooldown : k == 1 ? s.Galleries.SinkholeCooldown : k == 2 ? s.Galleries.WinterCooldown : k == 3 ? s.Lattice.RecallCooldown : s.Lattice.SweepCooldown;
            return c != null && p < c.Length ? c[p] : 0;
        }
        static Sound PowerSound(int k) { return k == 0 ? Sound.AbilityCast : k == 1 ? Sound.Rockslide : k == 2 ? Sound.IceCrack : Sound.AbilityChain; }

        int ResearchDone(MatchState s)
        {
            if (s.Tech == null || s.Tech.Players == null || HumanPlayer >= s.Tech.Players.Length) return 0;
            var done = s.Tech.Players[HumanPlayer].Done;
            int n = 0;
            if (done != null) for (int i = 0; i < done.Length; i++) if (done[i]) n++;
            return n;
        }

        static Vector3 HallOf(MatchState s, int p)
        {
            var halls = s.Map.TownHalls;
            return halls != null && p >= 0 && p < halls.Length ? WorldSpace.TileCenter(halls[p]) : Vector3.zero;
        }

        static void Catch(ref int seen, int dropped, int total)
        {
            if (seen < dropped) seen = dropped;
            if (seen > total) seen = total;
        }

        /// <summary>The town wall's own events, before the buildings are read: a breach must ring as the alarm, not as one post of many.</summary>
        void CollectWalls(MatchState s, List<AudioEvent> into)
        {
            var f = s.Fort;
            Catch(ref fortSeen, f.Dropped, f.Total);
            for (; fortSeen < f.Total; fortSeen++)
            {
                var e = f.Events[fortSeen - f.Dropped];
                if (e.Player != HumanPlayer) continue;
                switch (e.Kind)
                {
                    case FortEventKind.WallBreached: Add(into, Sound.Breach, Vector3.zero, true, 3000); break;
                    case FortEventKind.WallUp: Add(into, Sound.GateBuilt, Vector3.zero, true, 3001, 0.7f); break;
                    case FortEventKind.WallUpgraded: Add(into, Sound.Raised, Vector3.zero, true, 3002); break;
                    case FortEventKind.WallRepaired: case FortEventKind.Fortified: Add(into, Sound.WallPiece, Vector3.zero, true, 3003); break;
                    case FortEventKind.RaidersNear:
                        if (s.Tick - attackAlertAt < tuning.movement.attackAlertTicks / 2) break;
                        attackAlertAt = s.Tick;
                        Add(into, Sound.AttackAlert, Vector3.zero, true, 3004 + s.Tick % 13);
                        break;
                }
            }
        }

        void Frontier(MatchState s, GameDefs d, FrontierEvent e, List<AudioEvent> into)
        {
            switch (e.Kind)
            {
                case FrontierEventKind.WellUsed:
                {
                    var at = buildings.TryGetValue(e.A, out var b) ? b.Pos : HallOf(s, e.Player);
                    if (e.B < 0 || e.B >= d.buildings.Count || !tuning.Well(d.buildings[e.B].id, out var well)) well = Sound.WellWater;
                    Add(into, well, at, false, 3100 + e.A);
                    break;
                }
                case FrontierEventKind.BottleDrunk: Add(into, Sound.WellDrink, WorldSpace.FromMilli(new Vec2i(e.A, e.B)), false, 3150 + e.Lane); break;
                case FrontierEventKind.RodStruck: Add(into, Sound.Lightning, WorldSpace.TileCenter(new TilePos(e.A, e.B)), false, 3160 + e.A); break;
                case FrontierEventKind.PowderBlast: Add(into, Sound.Dynamite, WorldSpace.FromMilli(new Vec2i(e.A, e.B)), false, 3170 + e.A % 97, 0.7f); break;
                case FrontierEventKind.SwitchThrown: Add(into, Sound.SwitchLever, HallOf(s, e.Player), e.Player == HumanPlayer, 3180); break;
                case FrontierEventKind.ChargedWave: Add(into, Sound.AbilityChain, HallOf(s, e.Player), false, 3181, 0.7f); break;
                case FrontierEventKind.BrigadeHired: if (e.Player == HumanPlayer) Add(into, Sound.Purchase, Vector3.zero, true, 3182); break;
            }
        }

        void CollectWorld(Match m, List<AudioEvent> into)
        {
            var s = m.State; var d = m.Defs;
            var mv = tuning.movement;

            // Levels, hall tiers, research, team calls, the peoples' powers.
            if (s.Tech != null)
                for (int i = 0; i < s.Tech.Buildings.Count; i++)
                {
                    var t = s.Tech.Buildings[i];
                    if (!levels.TryGetValue(t.BuildingId, out int was)) was = 1;
                    if (t.Level > was && buildings.TryGetValue(t.BuildingId, out var b)) Add(into, Sound.Raised, b.Pos, false, t.BuildingId);
                    if (t.Level != was) levels[t.BuildingId] = t.Level;
                }
            int research = ResearchDone(s);
            if (research > researchSeen) Add(into, Sound.Research, Vector3.zero, true, 3200);
            researchSeen = research;
            for (int p = 0; p < tiers.Length; p++)
            {
                bool ours = p == HumanPlayer;
                int tier = TownTech.HallTier(s, p);
                if (tier > tiers[p]) Add(into, Sound.HallTier, HallOf(s, p), ours, 3210 + p);
                tiers[p] = tier;
                int made = CallsOf(s, p);
                if (made > calls[p] && ours) Add(into, Sound.TeamCall, Vector3.zero, true, 3220);
                calls[p] = made;
                bool roar = Roars(s, p);
                if (roar && !roaring[p]) Add(into, Sound.Drums, HallOf(s, p), ours, 3230 + p);
                roaring[p] = roar;
                for (int k = 0; k < Powers; k++)
                {
                    int cd = PowerCooldown(s, p, k);
                    // Both sides hear them: they change the ground or the fight.
                    if (cd > powers[p * Powers + k]) Add(into, PowerSound(k), HallOf(s, p), true, 3240 + k, ours ? 0.8f : 0.6f);
                    powers[p * Powers + k] = cd;
                }
            }

            // The stores run empty: knocked on once, and again now and then while the town starves.
            if (HumanPlayer < s.Players.Length)
            {
                var me = s.Players[HumanPlayer];
                bool starving = me.Food < 1000 && me.Population > 0;
                if (starving && s.Tick - shortageAt >= mv.shortageTicks) { shortageAt = s.Tick; Add(into, Sound.Shortage, Vector3.zero, true, 3260 + s.Tick % 7); }
            }

            Work(s, into, mv);

            for (int i = 0; i < points.Length; i++)
            {
                int owner = s.Points[i].Owner;
                if (owner == points[i]) continue;
                var at = WorldSpace.TileCenter(s.Points[i].Pos);
                if (points[i] == HumanPlayer) Add(into, Sound.ObjectiveLost, at, true, 3270 + i, 0.6f);
                else if (owner >= 0) Add(into, Sound.PointTaken, at, owner == HumanPlayer, 3280 + i);
                points[i] = owner;
            }

            var ob = s.Objective;
            int obTotal = ob.Dropped + ob.Events.Count;
            Catch(ref objectiveSeen, ob.Dropped, obTotal);
            for (; objectiveSeen < obTotal; objectiveSeen++)
            {
                var e = ob.Events[objectiveSeen - ob.Dropped];
                switch (e.Kind)
                {
                    case ObjectiveEventKind.Announce: case ObjectiveEventKind.EventStart: Add(into, Sound.ObjectiveHorn, Vector3.zero, true, 3300); break;
                    case ObjectiveEventKind.Progress: Add(into, Sound.PointTaken, WorldSpace.FromMilli(e.Pos), e.Player == HumanPlayer, 3301, e.Player == HumanPlayer ? 0.7f : 0f); break;
                    case ObjectiveEventKind.Won: if (e.Player >= 0) Add(into, e.Player == HumanPlayer ? Sound.ObjectiveWon : Sound.ObjectiveLost, Vector3.zero, true, 3302); break;
                }
            }

            MapEvents(s, d, into);

            // Lightning where it strikes; and its thunder, far off, wherever the camera is.
            var storm = s.Storm;
            Catch(ref strikesSeen, storm.Dropped, storm.Total);
            for (; strikesSeen < storm.Total; strikesSeen++)
            {
                var e = storm.Events[strikesSeen - storm.Dropped];
                Add(into, Sound.Lightning, WorldSpace.FromMilli(new Vec2i(e.X, e.Y)), false, 3400 + strikesSeen % 97);
                Add(into, Sound.ThunderFar, Vector3.zero, true, 3500 + strikesSeen % 97);
            }

            var rules = s.HouseRules;
            Catch(ref rulesSeen, rules.Dropped, rules.Total);
            for (; rulesSeen < rules.Total; rulesSeen++)
            {
                var e = rules.Events[rulesSeen - rules.Dropped];
                bool ours = e.Player == HumanPlayer;
                float far = ours ? 0f : 0.6f;
                var at = WorldSpace.FromMilli(e.At);
                switch (e.Kind)
                {
                    case HouseRuleEventKind.HeroArea:
                    {
                        int hero = s.Heroes[e.Hero].Def;
                        Add(into, tuning.AbilityOf(d.heroes[hero].id, StreamHeroes.AreaOf(d, hero)?.look), at, false, 3610 + e.Hero);
                        break;
                    }
                    case HouseRuleEventKind.TrapBlast: case HouseRuleEventKind.ScrapBlast: Add(into, Sound.Dynamite, at, false, 3620); break;
                    case HouseRuleEventKind.SackDropped: case HouseRuleEventKind.SackPicked: if (ours) Add(into, Sound.Coins, Vector3.zero, true, 3600); break;
                    case HouseRuleEventKind.SackBanked: if (ours) Add(into, Sound.Purchase, Vector3.zero, true, 3601); break;
                    case HouseRuleEventKind.Posted: case HouseRuleEventKind.TornDown: Add(into, Sound.Research, Vector3.zero, true, 3602, 0.8f); break;
                    case HouseRuleEventKind.Claimed: Add(into, ours ? Sound.ObjectiveWon : Sound.ObjectiveLost, Vector3.zero, true, 3603, 0.8f); break;
                    // What the news tells both sides is heard everywhere, the rival's softer; a jail with our hero in it is our business too.
                    case HouseRuleEventKind.BoardStrike: Add(into, tuning.AbilityOf(BuildBoard.Striker(s, d, e.Player)?.id, ""), at, true, 3621, far); break;
                    case HouseRuleEventKind.Stampede: Add(into, Sound.Stampede, at, true, 3622, far); break;
                    case HouseRuleEventKind.RelicHome: Add(into, Sound.RelicHome, at, true, 3623, far); break;
                    case HouseRuleEventKind.InJail: Add(into, Sound.Jailed, at, true, 3624); break;
                    case HouseRuleEventKind.PrisonBreak: Add(into, Sound.JailBreak, at, true, 3625); break;
                    case HouseRuleEventKind.GalleryOpen: Add(into, Sound.IceCrack, at, true, 3626, far); break;
                    // Only the player's own business.
                    case HouseRuleEventKind.BargainOffered: if (ours) Add(into, Sound.BargainOffered, at, true, 3627); break;
                    case HouseRuleEventKind.BargainDue: if (ours) Add(into, Sound.BargainDue, at, true, 3628); break;
                    case HouseRuleEventKind.RelicTaken: Add(into, Sound.RelicTaken, at, ours, 3629); break;
                    // Small and often: only where they happen.
                    case HouseRuleEventKind.Revived: Add(into, Sound.Marches, at, false, 3630); break;
                    case HouseRuleEventKind.Converted: Add(into, Sound.Turns, at, false, 3631); break;
                    case HouseRuleEventKind.ItemFired: Add(into, Sound.ItemFired, at, false, 3632); break;
                    case HouseRuleEventKind.GalleryUp: Add(into, Sound.IceCrack, at, false, 3633, 0.5f); break;
                }
            }
        }

        static Sound WorkSound(Resource r) { return r == Resource.Wood ? Sound.Chop : r == Resource.Gold ? Sound.Pick : Sound.Harvest; }

        /// <summary>The axe, the pick or the scythe nearest the camera, and a tree coming down when a load of wood is cut.</summary>
        void Work(MatchState s, List<AudioEvent> into, MovementTuning mv)
        {
            bool sample = s.Tick % mv.workEvery == 0;
            float best = float.MaxValue;
            Vector3 workAt = default;
            Resource kind = Resource.None;
            int id = 0;
            var list = s.Gather.Haulers;
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                bool had = haulers.TryGetValue(h.Id, out byte was);
                bool cutting = h.State == HaulerState.Loading;
                if (cutting && sample)
                {
                    var at = WorldSpace.FromMilli(h.Pos);
                    float dd = Dist2(at, Focus);
                    if (dd < best) { best = dd; workAt = at; kind = h.Kind; id = h.Id; }
                }
                if (had && was == (byte)HaulerState.Loading && h.State == HaulerState.ToDrop && h.Kind == Resource.Wood && (h.Id + s.Tick) % mv.treeFallOneIn == 0)
                    Add(into, Sound.TreeFall, WorldSpace.FromMilli(h.Pos), false, h.Id + s.Tick);
                if (!had || was != (byte)h.State) haulers[h.Id] = (byte)h.State;
            }
            for (int i = 0; i < carried.Length; i++)
            {
                var b = s.Builders[i];
                if (b == null) continue;
                if (sample && b.HandPoint > 0 && b.HandTimer > 0 && b.HandCarry == 0)
                {
                    int p = b.HandPoint - 1;
                    var at = WorldSpace.FromMilli(b.Pos);
                    float dd = Dist2(at, Focus);
                    if (dd < best && s.Map.ResourcePoints != null && p < s.Map.ResourcePoints.Length) { best = dd; workAt = at; kind = s.Map.ResourcePoints[p].Kind; id = 9000 + i; }
                }
                if (b.HandCarry > carried[i] && b.HandKind == Resource.Wood) Add(into, Sound.TreeFall, WorldSpace.FromMilli(b.Pos), false, 9100 + i + s.Tick);
                carried[i] = b.HandCarry;
            }
            if (kind != Resource.None) Add(into, WorkSound(kind), workAt, false, id + s.Tick);
        }

        Sound SoundOf(MatchState s, int site) { return tuning.MapEvent(s.Map.Features.Events[site].Event, out var snd) ? snd : Sound.Rockslide; }

        /// <summary>The map's events: a warning heard everywhere, then the thing itself where it is for as long as it runs.</summary>
        void MapEvents(MatchState s, GameDefs d, List<AudioEvent> into)
        {
            if (!MapEventSystem.Active(s, d)) return;
            var ev = s.Lane.Events;
            var sites = s.Map.Features.Events;
            Catch(ref mapSeen, ev.Dropped, ev.Total);
            for (; mapSeen < ev.Total; mapSeen++)
            {
                var e = ev.Events[mapSeen - ev.Dropped];
                if (e.Site < 0 || e.Site >= sites.Length) continue;
                if (e.Kind == MapEventLogKind.Warning) Add(into, Sound.MapWarning, Vector3.zero, true, 3700 + e.Site);
                else if (e.Kind == MapEventLogKind.Start)
                {
                    var def = MapEventSystem.Def(d, sites[e.Site]);
                    // A closure (a slide, the ice breaking) is one moment at its place, heard faintly from anywhere.
                    if (def != null && def.kind == MapEventSystem.Closure) Add(into, SoundOf(s, e.Site), Vector3.zero, true, 3710 + e.Site, 0.6f);
                }
                else if (e.Kind == MapEventLogKind.Prize && e.Owner == HumanPlayer) Add(into, Sound.Coins, Vector3.zero, true, 3720);
            }
            for (int i = 0; i < ev.Sites.Length && i < siteSoundAt.Length; i++)
            {
                var st = ev.Sites[i];
                if (st.Phase == MapEventPhase.Idle) continue;
                var def = MapEventSystem.Def(d, sites[i]);
                if (def == null) continue;
                if (def.kind == MapEventSystem.Strikes)
                {
                    // Each spot as it lands: MarkAt is the tick, -1 once it has.
                    for (int k = 0; k < st.Marks.Count && k < st.MarkAt.Count; k++)
                        if (st.MarkAt[k] == s.Tick + 1) Add(into, SoundOf(s, i), WorldSpace.FromMilli(st.Marks[k]), false, 3800 + k);
                }
                else if (st.Phase == MapEventPhase.Active && (def.kind == MapEventSystem.Sweep || def.kind == MapEventSystem.Prize))
                {
                    if (s.Tick - siteSoundAt[i] < RumbleEveryTicks - 5) continue;
                    siteSoundAt[i] = s.Tick;
                    // The front nearest the camera, of the lines that run.
                    float best = float.MaxValue; Vector3 at = default;
                    for (int l = 0; l < sites[i].Lines.Length; l++)
                    {
                        if (!MapEventSystem.LineRuns(def, sites[i], st, l)) continue;
                        var f = WorldSpace.FromMilli(MapEventSystem.FrontPoint(sites[i], st, l));
                        float dd = Dist2(f, Focus);
                        if (dd < best) { best = dd; at = f; }
                    }
                    if (best < float.MaxValue) Add(into, SoundOf(s, i), at, false, 3900 + i + s.Tick);
                }
            }
        }
    }
}
