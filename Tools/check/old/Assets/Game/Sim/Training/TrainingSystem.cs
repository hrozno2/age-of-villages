using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Where a tutorial mission stands. Untouched, and out of the checksum, in any other match.</summary>
    public sealed class TrainingState
    {
        /// <summary>The mission playing, as its place in the training file; -1 for none.</summary>
        public int Mission = -1;
        public int Step, StepTicks;
        /// <summary>Ticks left of showing the step's result; 0 while the step still waits for it.</summary>
        public int LingerTicks;
        public bool Done;
        /// <summary>Times a scene was played again because it went wrong.</summary>
        public int Repeats;
        // What the results compare with, taken when the step began.
        public int FirstId, Deaths, Level;
        /// <summary>Lowest health the hero had in this step, the health at which it turned back (-1 not yet), both in percent.</summary>
        public int LowHp = 100, BackHp = -1;
        /// <summary>Most new soldiers of the town on the field at once in this step.</summary>
        public int Marched;
        public List<TrainingPost> Posts = new List<TrainingPost>();
        /// <summary>Per player, where its hero stands when nothing calls it elsewhere.</summary>
        public bool[] HeroHeld = new bool[2];
        public int[] HeroX = new int[2], HeroY = new int[2];
        /// <summary>The player's hero rides with the town's soldiers while any are on the field.</summary>
        public bool WithSoldiers;
    }

    /// <summary>One gang member: its gang's number and, unless it marches, the spot it keeps.</summary>
    public sealed class TrainingPost
    {
        public int UnitId, Gang, X, Y;
        public bool Stays;
    }

    /// <summary>
    /// Plays a mission's steps: runs each step's actions, watches for the result that ends it, and repeats a scene that
    /// went wrong. The town cannot fall while one plays. Everything here does nothing in a match without a mission.
    /// </summary>
    public static class TrainingSystem
    {
        public static readonly string[] Results =
        {
            "dead", "hero.down", "hero.back", "hero.home", "hero.low", "hero.level", "hero.up", "hero.item", "hero.items", "hero.purse",
            "hero.stance", "hero.focus", "hero.beyond", "hero.path", "hero.sig", "built", "site", "staffed", "people", "stock", "marched", "board", "star", "gone",
            "wall", "towers", "ticks", "quest", "lost", "covers", "away", "shelf", "hall",
        };

        public static readonly string[] Actions =
        {
            "gang", "clear", "hero", "post", "give", "set", "people", "build", "raze", "workers", "board", "enlisted", "wave", "growth",
            "heal", "rest", "soldiers", "auto", "tower", "near", "wall", "peace", "with", "hall", "shelf", "mend",
        };

        const int Leash = 7 * Geo.Tile, HoldRange = 400, KeepEvery = 50;

        public static bool On(MatchState s) { return s.Training.Mission >= 0; }

        public static MissionDef MissionOf(MatchState s, GameDefs d) { return On(s) && d.training != null ? d.training.missions[s.Training.Mission] : null; }

        public static StepDef StepOf(MatchState s, GameDefs d)
        {
            var m = MissionOf(s, d);
            return m == null || s.Training.Done || s.Training.Step >= m.steps.Count ? null : m.steps[s.Training.Step];
        }

        /// <summary>Whether the mission has shown this yet ("order:focus", "build:sheriff", "ui:minimap").</summary>
        public static bool Unlocked(MatchState s, GameDefs d, string what)
        {
            var m = MissionOf(s, d);
            if (m == null) return true;
            bool on = m.unlock != null && m.unlock.Contains(what);
            for (int i = 0; i <= s.Training.Step && i < m.steps.Count; i++)
            {
                if (m.steps[i].unlock != null && m.steps[i].unlock.Contains(what)) on = true;
                if (m.steps[i].close != null && m.steps[i].close.Contains(what)) on = false;
            }
            return on;
        }

        /// <summary>The order's name in the unlock lists; null for one no mission gives.</summary>
        public static string OrderOf(Command c, GameDefs d)
        {
            switch (c)
            {
                case PlaceBuilding p: return p.Def >= 0 && p.Def < d.buildings.Count ? "build:" + d.buildings[p.Def].id : null;
                case SetHeroFocus _: return "order:focus";
                case SetHeroStance _: return "order:stance";
                case SetBoardSlot _: case MoveBoardToken _: return "order:board";
                case FuseTokens _: return "order:fuse";
                case SetWorkers _: case AutoWorkers _: return "order:workers";
                case QueueCraft _: case SetShopAuto _: return "order:craft";
                case SetBuildPath _: return "order:path";
                case BuyTownWall _: case UpgradeTownWall _: case RepairTownWall _: return "order:wall";
                case null: return null;
                default: return "order:" + c.GetType().Name; // an order newer than the missions: closed until one opens it by its name
            }
        }

        /// <summary>Whether the player may give this order now: outside a mission always, inside only what it has shown.</summary>
        public static bool Allows(MatchState s, GameDefs d, Command c)
        {
            if (!On(s) || c.Player != 0) return true;
            string what = OrderOf(c, d);
            if (what == null || !Unlocked(s, d, what)) return false;
            return !(c is QueueCraft q) || (q.Item >= 0 && q.Item < d.shop.items.Count && Unlocked(s, d, "item:" + d.shop.items[q.Item].id));
        }

        /// <summary>A line with its names read from the defs: {path} and {item1} to {item6} of the mission's build.</summary>
        public static string Fill(MatchState s, GameDefs d, string line)
        {
            var m = MissionOf(s, d);
            if (m == null || string.IsNullOrEmpty(m.build) || line == null || line.IndexOf('{') < 0) return line;
            int def = s.Heroes[0].Def;
            for (int k = 0; k < BuildPaths.Count(d, def); k++)
            {
                var path = BuildPaths.Get(d, def, k);
                if (path.id != m.build) continue;
                line = line.Replace("{path}", path.name);
                for (int i = 0; i < path.items.Count; i++)
                {
                    int it = ShopSystem.ItemIndex(d, path.items[i]);
                    if (it >= 0) line = line.Replace("{item" + (i + 1) + "}", d.shop.items[it].name);
                }
            }
            return line;
        }

        // ---------------- The map ----------------

        /// <summary>The mission's ground: one valley road between two towns, with no camps, events or towers of its own.</summary>
        public static MapDef Map(MissionDef m)
        {
            var map = MapGenerator.Create(MapLayout.SawtoothGorge, m.seed);
            map.Camps = new CampSite[0];
            if (map.Features != null) map.Features.Events = new MapEventSite[0];
            var towers = new List<LaneTowerSite>();
            foreach (var text in m.towers ?? new List<string>())
            {
                var t = TrainingTerm.Parse("tower " + text);
                towers.Add(new LaneTowerSite { Owner = t.Int(0), Tier = t.Int(1), Lane = 0, Origin = new TilePos(t.Int(2), t.Int(3)) });
            }
            map.LaneTowers = towers.ToArray();
            return map;
        }

        // ---------------- Setup and step ----------------

        internal static void Enter(MatchState s, GameDefs d, MatchSetup setup)
        {
            if (string.IsNullOrEmpty(setup.Training)) return;
            var m = TrainingDefs.Find(d, setup.Training);
            if (m == null) throw new ArgumentException("no tutorial mission '" + setup.Training + "'");
            s.Training.Mission = d.training.missions.IndexOf(m);
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            var m = MissionOf(s, d);
            HeroAway(s, 1);
            foreach (var a in m.setup ?? new List<string>()) Do(s, d, TrainingTerm.Parse(a));
            Begin(s, d, 0);
        }

        static void Begin(MatchState s, GameDefs d, int step)
        {
            var t = s.Training;
            var m = MissionOf(s, d);
            t.Step = step;
            t.StepTicks = 0;
            t.LingerTicks = 0;
            if (step >= m.steps.Count) { t.Step = m.steps.Count - 1; t.Done = true; return; }
            foreach (var a in m.steps[step].start ?? new List<string>()) Do(s, d, TrainingTerm.Parse(a));
            var h = s.Heroes[0];
            t.FirstId = s.NextEntityId;
            t.Deaths = s.Team.Heroes[0].Deaths;
            t.Level = h.Level;
            t.LowHp = 100;
            t.BackHp = -1;
            t.Marched = 0;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            var t = s.Training;
            KeepHall(s, d);
            for (int i = t.Posts.Count - 1; i >= 0; i--) if (Living(s, t.Posts[i].UnitId) == null) t.Posts.RemoveAt(i);
            if (t.Done) return;
            // Moods stay level in a mission, so a scene played after a wait is the scene its lines describe.
            if (s.Morale != null) for (int i = 0; i < s.Morale.Heroes.Length; i++) { s.Morale.Heroes[i].Morale = 0; s.Morale.Heroes[i].DecayRemainder = 0; }
            // Soldiers who ride with the hero wait at home for it: the wave holds while the hero stands guard.
            if (t.WithSoldiers && s.Heroes[0].Focus == HeroFocus.Guard && s.Players[0].WaveCountdown < 5) s.Players[0].WaveCountdown = 5;
            Watch(s, d);
            t.StepTicks++;
            var step = StepOf(s, d);
            if (t.LingerTicks > 0)
            {
                if (--t.LingerTicks == 0) Begin(s, d, t.Step + 1);
                return;
            }
            if (t.StepTicks % KeepEvery == 0)
            {
                var keep = step.keep != null && step.keep.Count > 0 ? step.keep : MissionOf(s, d).keep;
                if (keep != null) foreach (var a in keep) Do(s, d, TrainingTerm.Parse(a));
            }
            if (step.untilTerms == null) { step.untilTerms = TrainingTerm.ParseAll(step.until); step.orTerms = TrainingTerm.ParseAll(step.or); step.failTerms = TrainingTerm.ParseAll(step.fail); }
            if (All(s, d, step.untilTerms) || step.orTerms.Length > 0 && All(s, d, step.orTerms))
            {
                if (step.linger > 0) t.LingerTicks = step.linger; else Begin(s, d, t.Step + 1);
            }
            else if (step.failTerms.Length > 0 && All(s, d, step.failTerms))
            {
                t.Repeats++;
                int to = t.Step;
                var steps = MissionOf(s, d).steps;
                if (!string.IsNullOrEmpty(step.back)) for (int i = 0; i < steps.Count; i++) if (steps[i].id == step.back) to = i;
                Begin(s, d, to);
            }
        }

        // The player's hall is mended before it can fall; nothing else is helped.
        static void KeepHall(MatchState s, GameDefs d)
        {
            var b = Hall(s, d);
            if (b == null) return;
            int full = TownTech.MaxHp(s, d, b);
            if (b.Hp < full / 2) b.Hp = full;
        }

        static Building Hall(MatchState s, GameDefs d)
        {
            int hall = DefIndex.Building(d, Placement.TownHallId);
            foreach (var b in s.Buildings) if (b.Owner == 0 && b.Def == hall) return b;
            return null;
        }

        static void Watch(MatchState s, GameDefs d)
        {
            var t = s.Training;
            var h = s.Heroes[0];
            var u = HeroSystem.HeroUnit(s, h);
            if (u != null)
            {
                int pct = (int)((long)u.Hp * 100 / u.MaxHp);
                if (pct < t.LowHp) t.LowHp = pct;
                if (t.BackHp < 0 && Withdrawn(h)) t.BackHp = pct;
            }
            int n = 0;
            foreach (var c in s.Units) if (c.Owner == 0 && !c.IsHero && c.Hp > 0 && c.Id >= t.FirstId) n++;
            if (n > t.Marched) t.Marched = n;
        }

        static bool Withdrawn(HeroState h) { return h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Recall || h.Mode == HeroMode.Heal; }

        static Unit Living(MatchState s, int id)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == id) return s.Units[i].Hp > 0 ? s.Units[i] : null;
            return null;
        }

        // ---------------- Results ----------------

        static bool All(MatchState s, GameDefs d, TrainingTerm[] terms)
        {
            foreach (var x in terms) if (!Holds(s, d, x)) return false;
            return true;
        }

        static bool Holds(MatchState s, GameDefs d, TrainingTerm x)
        {
            var t = s.Training;
            var p = s.Players[0];
            var h = s.Heroes[0];
            var u = HeroSystem.HeroUnit(s, h);
            switch (x.Word)
            {
                case "dead": return Alive(s, x.Int(0)) == 0 && (x.Int(0) >= 0 || HeroSystem.HeroUnit(s, s.Heroes[s.TeamSize]) == null);
                case "lost": return s.Team.Heroes[0].Deaths > t.Deaths || t.BackHp >= 0;
                case "hero.down": return s.Team.Heroes[0].Deaths > t.Deaths;
                case "hero.back": return t.BackHp >= x.Int(0) && t.BackHp >= 0;
                case "hero.home": return u != null && Defence.InZone(s, d, 0, u.Pos) && (long)u.Hp * 100 >= (long)x.Int(0) * u.MaxHp;
                case "hero.low": return t.LowHp <= x.Int(0);
                case "hero.level": return h.Level >= x.Int(0);
                case "hero.up": return h.Level > t.Level;
                case "hero.item": { int it = ShopSystem.ItemIndex(d, x.Text(0)); return it >= 0 && h.Items.Contains(it); }
                case "shelf": { int it = ShopSystem.ItemIndex(d, x.Text(0)); return it >= 0 && s.Shop.Players != null && s.Shop.Players[0].Shelf.Contains(it); }
                case "hero.items": return h.Items.Count >= x.Int(0);
                case "hero.purse": return h.Purse >= x.Int(0) * 1000;
                case "hero.stance": return h.Stance.ToString() == x.Text(0);
                case "hero.focus": return h.Focus.ToString() == x.Text(0);
                case "hero.beyond": return u != null && Geo.DistSq(u.Pos, Defence.HallCentre(s, d, 0)) >= (long)x.Int(0) * x.Int(0) * Geo.Tile * Geo.Tile;
                case "hero.path": { var path = Signatures.PathOf(s, d, h); return path != null && (x.Args.Length == 0 || path.id == x.Text(0)); }
                case "hero.sig": return Signatures.Stage(s, d, h) >= x.Int(0);
                case "built": return Count(s, d, x.Text(0), true) >= x.Int(1, 1);
                case "site": return Count(s, d, x.Text(0), false) >= x.Int(1, 1);
                case "gone": return Count(s, d, x.Text(0), false) <= x.Int(1);
                case "staffed": { int n = 0; int def = DefIndex.Building(d, x.Text(0)), k = 0; foreach (var b in s.Buildings) if (b.Owner == 0 && b.Def == def && (x.Args.Length < 3 || k++ == x.Int(2))) n += b.Workers; return n >= x.Int(1, 1); }
                case "people": return p.Population >= x.Int(0);
                case "stock": return (x.Text(0) == "Food" ? p.Food : x.Text(0) == "Wood" ? p.Wood : p.Gold) >= x.Int(1) * 1000;
                case "marched": return t.Marched >= x.Int(0, 1) && (x.Args.Length < 2 || Fielded(s, d, x.Text(1), 1) >= x.Int(0, 1));
                case "board": { int n = 0, def = DefIndex.Unit(d, x.Text(0)); foreach (int v in p.BoardSlots) if (v == def) n++; return n >= x.Int(1, 1); }
                case "star": // on the board, and its forge is done
                {
                    int def = DefIndex.Unit(d, x.Text(0));
                    for (int i = 0; i < p.BoardSlots.Length; i++) if (p.BoardSlots[i] == def && Board.Star(s, 0, i) >= x.Int(1, 2) && !Fusion.Forging(s, 0, i)) return true;
                    return false;
                }
                case "wall": { var f = FortSystem.Side(s, 0); return f != null && f.Level >= x.Int(0, 1) && f.Ring.Count > 0 && f.Raise >= f.Ring.Count; }
                case "towers": { int n = 0; foreach (var b in s.Buildings) if (b.Owner == 1 && d.buildings[b.Def].laneTier > 0 && b.Def != DefIndex.Building(d, Placement.TownHallId) && b.Hp > 0) n++; return n <= x.Int(0); }
                case "ticks": return t.StepTicks >= x.Int(0);
                case "hall": { var b = Hall(s, d); return b != null && (long)b.Hp * 100 <= (long)x.Int(0) * TownTech.MaxHp(s, d, b); }
                case "away": return u == null || !Defence.InZone(s, d, 0, u.Pos);
                case "covers":
                {
                    var spot = Geo.TileCenter(new TilePos(x.Int(1), x.Int(2)));
                    int def = DefIndex.Building(d, x.Text(0));
                    foreach (var b in s.Buildings)
                        if (b.Owner == 0 && b.Def == def && b.Complete && b.Hp > 0 && Geo.DistSq(MovementSystem.NearestPoint(d, b, spot), spot) <= (long)d.buildings[def].towerRange * d.buildings[def].towerRange) return true;
                    return false;
                }
                case "quest": { var tp = TownPlan.Of(s, h); return tp != null && tp.Done; }
                default: return false;
            }
        }

        static int Alive(MatchState s, int gang)
        {
            int n = 0;
            foreach (var p in s.Training.Posts) if (p.Gang == gang && Living(s, p.UnitId) != null) n++;
            return n;
        }

        static int Count(MatchState s, GameDefs d, string id, bool complete)
        {
            int def = DefIndex.Building(d, id), n = 0;
            foreach (var b in s.Buildings) if (b.Owner == 0 && b.Def == def && b.Hp > 0 && (b.Complete || !complete)) n++;
            return n;
        }

        static int Fielded(MatchState s, GameDefs d, string unit, int star)
        {
            int def = DefIndex.Unit(d, unit), n = 0;
            foreach (var u in s.Units) if (u.Owner == 0 && !u.IsHero && u.Hp > 0 && u.Def == def && u.Star >= star && u.Id >= s.Training.FirstId) n++;
            return n;
        }

        // ---------------- Actions ----------------

        static void Do(MatchState s, GameDefs d, TrainingTerm x)
        {
            var t = s.Training;
            var p = s.Players[0];
            switch (x.Word)
            {
                case "gang": Gang(s, d, x); break;
                case "clear":
                    foreach (var post in t.Posts) if (post.Gang == x.Int(0)) Remove(s, post.UnitId);
                    t.Posts.RemoveAll(q => q.Gang == x.Int(0));
                    break;
                case "peace":
                    foreach (var post in t.Posts) Remove(s, post.UnitId);
                    t.Posts.Clear();
                    break;
                case "hero": Hero(s, d, x); break;
                case "post":
                    t.HeroHeld[x.Int(0)] = x.Text(1) != "off";
                    t.HeroX[x.Int(0)] = x.Int(1) * Geo.Tile + Geo.Tile / 2;
                    t.HeroY[x.Int(0)] = x.Int(2) * Geo.Tile + Geo.Tile / 2;
                    break;
                case "with": t.WithSoldiers = x.Text(0) != "off"; break;
                case "hall": s.Tech.Players[0].HallTier = x.Int(0, 1); break;
                case "mend": foreach (var b in s.Buildings) if (b.Owner == 0 && b.Complete) b.Hp = TownTech.MaxHp(s, d, b);
                    { var f = FortSystem.Side(s, 0); if (f != null && f.Level > 0) f.Raise = 0; } // lost sections go up again
                    break;
                case "shelf": ShopSystem.Shelve(s, d, 0, x.Text(0)); break;
                case "give":
                    p.Food = Math.Max(p.Food, x.Int(0) * 1000); p.Wood = Math.Max(p.Wood, x.Int(1) * 1000); p.Gold = Math.Max(p.Gold, x.Int(2) * 1000);
                    break;
                case "set": p.Food = x.Int(0) * 1000; p.Wood = x.Int(1) * 1000; p.Gold = x.Int(2) * 1000; break;
                case "people": p.Population = x.Int(0); break;
                case "growth": p.GrowthProgress = x.Int(0); break;
                case "build": Build(s, d, x.Text(0), new TilePos(x.Int(1), x.Int(2)), x.Int(3, -1)); break;
                case "near": CampaignMatchHook.PlaceFree(s, d, 0, x.Text(0)); break;
                case "raze": Raze(s, d, x.Text(0)); break;
                case "workers":
                {
                    int def = DefIndex.Building(d, x.Text(0)), k = 0;
                    foreach (var b in s.Buildings)
                        if (b.Owner == 0 && b.Def == def && (x.Args.Length < 3 || k++ == x.Int(2))) { b.Assigned = x.Int(1); b.HandSet = true; }
                    p.WorkersSetByHand = true;
                    break;
                }
                case "board":
                    if (x.Text(0) == "clear") { for (int i = 0; i < p.BoardSlots.Length; i++) Board.Set(s, 0, i, -1, 1); }
                    else Board.Set(s, 0, x.Int(1), DefIndex.Unit(d, x.Text(0)), x.Int(2, 1));
                    break;
                case "enlisted": // tokens the town has now do not join the board by themselves
                    for (int i = 0; i < p.TokensSeen.Length; i++) { p.TokensSeen[i] = Board.TokensOwned(s, d, 0, i); p.HeldBack[i] = 0; }
                    break;
                case "wave": p.WaveCountdown = x.Int(0); break;
                case "heal": case "rest": // rest: healed at home with the ability ready, so two scenes start the same
                {
                    var h = s.Heroes[0];
                    if (HeroSystem.HeroUnit(s, h) == null) { h.RespawnTicks = 0; HeroSystem.Spawn(s, d, h); }
                    var u = HeroSystem.HeroUnit(s, h);
                    u.Hp = u.MaxHp; s.Team.Heroes[0].LastHp = u.Hp; s.Team.Heroes[0].RecallTicks = 0;
                    h.Mode = HeroMode.Lane;
                    if (x.Word == "rest")
                    {
                        u.Pos = Geo.TileCenter(new TilePos(16, 17)); u.TargetEntityId = 0;
                        s.Team.Heroes[0].AbilityCooldown = 0;
                        if (s.Morale != null && s.Morale.Heroes.Length > 0) { s.Morale.Heroes[0].Morale = 0; s.Morale.Heroes[0].DecayRemainder = 0; } // a good mood hits harder
                    }
                    break;
                }
                case "soldiers": // the town's soldiers leave the field
                    for (int i = s.Units.Count - 1; i >= 0; i--) if (s.Units[i].Owner == 0 && !s.Units[i].IsHero) s.Units.RemoveAt(i);
                    break;
                case "auto": if (s.Shop.Players != null) s.Shop.Players[0].Auto = x.Text(0) == "on"; break;
                case "tower": Tower(s, d, x); break;
                case "wall": { var f = FortSystem.Side(s, 0); if (f != null && f.Level < x.Int(0, 1)) f.Level = x.Int(0, 1); break; }
            }
        }

        static void Remove(MatchState s, int unitId)
        {
            for (int i = 0; i < s.Units.Count; i++) if (s.Units[i].Id == unitId) { s.Units.RemoveAt(i); return; }
        }

        // gang <number> <unit> <count> <x> <y> [stay|march] [health and damage percent; from 180 it shows as a second-star unit]
        static void Gang(MatchState s, GameDefs d, TrainingTerm x)
        {
            int def = DefIndex.Unit(d, x.Text(1));
            if (def < 0) return;
            var ud = d.units[def];
            int percent = x.Int(6, 100), n = x.Int(2, 1), gang = x.Int(0);
            // A scene played again has its gang once, not twice.
            foreach (var post in s.Training.Posts) if (post.Gang == gang) Remove(s, post.UnitId);
            s.Training.Posts.RemoveAll(q => q.Gang == gang);
            for (int i = 0; i < n; i++)
            {
                // Rows of three across the road, the first in front.
                var at = new TilePos(x.Int(3) + i / 3 + (i % 3 - 1), x.Int(4) + i / 3 - (i % 3 - 1));
                int hp = Math.Max(1, (int)((long)ud.hp * d.rules.creepPercent * percent / 10000)), dmg = Math.Max(1, (int)((long)ud.damage * d.rules.creepPercent * percent / 10000));
                var u = new Unit
                {
                    Id = s.NextEntityId++, Owner = 1, Def = def, Slot = -1, Lane = 0, Pos = Geo.TileCenter(at), Hp = hp, MaxHp = hp, Damage = dmg,
                    CooldownTicks = ud.cooldownTicks > 1 ? ud.cooldownTicks : 1, PlainMaxHp = hp, PlainDamage = dmg, Star = percent >= 180 ? 2 : 1,
                };
                s.Units.Add(u);
                s.Training.Posts.Add(new TrainingPost { UnitId = u.Id, Gang = x.Int(0), X = u.Pos.X, Y = u.Pos.Y, Stays = x.Text(5) != "march" });
            }
        }

        static void HeroAway(MatchState s, int player)
        {
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = s.Heroes[player * s.TeamSize + slot];
                Remove(s, h.UnitId);
                h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 0;
            }
        }

        // hero <player> away | up x y | to x y | hp n | level n | item id | bare | path id | focus F | stance S | purse n | ready
        static void Hero(MatchState s, GameDefs d, TrainingTerm x)
        {
            int player = x.Int(0);
            var h = s.Heroes[player * s.TeamSize];
            if (x.Text(1) == "away") { HeroAway(s, player); return; }
            if (x.Text(1) == "up" && HeroSystem.HeroUnit(s, h) == null) { h.RespawnTicks = 0; HeroSystem.Spawn(s, d, h); s.Team.Heroes[h.Index].LastHp = HeroSystem.HeroUnit(s, h).Hp; }
            var u = HeroSystem.HeroUnit(s, h);
            var sp = s.Shop.Players == null ? null : s.Shop.Players[player];
            switch (x.Text(1))
            {
                case "up": case "to": if (u != null) { u.Pos = Geo.TileCenter(new TilePos(x.Int(2), x.Int(3))); u.TargetEntityId = 0; } return;
                case "hp": if (u != null) { u.Hp = Math.Max(1, (int)((long)u.MaxHp * x.Int(2) / 100)); s.Team.Heroes[h.Index].LastHp = u.Hp; } return;
                case "level": h.Level = x.Int(2); h.Xp = d.rules.heroLevelXp[Math.Min(h.Level, d.rules.heroLevelXp.Count) - 1]; break;
                case "item":
                {
                    int it = ShopSystem.ItemIndex(d, x.Text(2));
                    if (it < 0 || sp == null || h.Items.Contains(it) || h.Items.Count >= d.shop.heroSlots) return;
                    h.Items.Add(it); sp.Sold++;
                    break;
                }
                case "bare": if (sp != null) sp.Sold -= h.Items.Count; h.Items.Clear(); break;
                case "build": // the first n pieces of a path, and the path itself, read from the defs
                {
                    if (sp == null) return;
                    sp.Sold -= h.Items.Count; h.Items.Clear();
                    for (int k = 0; k < BuildPaths.Count(d, h.Def); k++)
                    {
                        if (BuildPaths.Get(d, h.Def, k).id != x.Text(2)) continue;
                        sp.Path[0] = k;
                        var items = BuildPaths.Items(s, d, h.Def, k);
                        for (int i = 0; i < items.Length && i < x.Int(3); i++) { h.Items.Add(items[i]); sp.Sold++; }
                    }
                    break;
                }
                case "path": if (x.Text(2) == "none") { if (sp != null) sp.Path[0] = -1; return; }
                    for (int k = 0; k < BuildPaths.Count(d, h.Def); k++) if (BuildPaths.Get(d, h.Def, k).id == x.Text(2)) s.Shop.Players[player].Path[0] = k; return;
                case "focus": h.Focus = (HeroFocus)Enum.Parse(typeof(HeroFocus), x.Text(2)); return;
                case "stance": h.Stance = (HeroStance)Enum.Parse(typeof(HeroStance), x.Text(2)); return;
                case "purse": h.Purse = x.Int(2) * 1000; return;
                case "ready": s.Team.Heroes[h.Index].AbilityCooldown = 0; return; // its ability ready, however long the scene waited
            }
            if (u == null) return;
            HeroSystem.ApplyLevel(d, h, u);
            if (u.Hp > u.MaxHp) u.Hp = u.MaxHp;
        }

        static void Build(MatchState s, GameDefs d, string id, TilePos at, int workers)
        {
            int def = DefIndex.Building(d, id);
            if (def < 0) return;
            var bd = d.buildings[def];
            for (int y = at.Y; y < at.Y + bd.height; y++)
                for (int x = at.X; x < at.X + bd.width; x++)
                    if (!s.Map.InBounds(x, y) || s.Occupancy.BuildingAt(new TilePos(x, y)) != 0) return;
            var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = def, Origin = at, Hp = bd.hp, BuildProgress = bd.buildTicks, Complete = true };
            if (workers >= 0) { b.HandSet = true; b.Assigned = workers; }
            b.Hp = TownTech.MaxHp(s, d, b);
            s.Buildings.Add(b);
            s.Occupancy.Set(b, bd);
        }

        static void Raze(MatchState s, GameDefs d, string id)
        {
            int def = DefIndex.Building(d, id);
            for (int i = s.Buildings.Count - 1; i >= 0; i--)
            {
                var b = s.Buildings[i];
                if (b.Owner != 0 || b.Def != def) continue;
                s.Builders[0].Queue.RemoveAll(o => o.BuildingId == b.Id);
                s.Occupancy.ClearId(b.Id);
                s.Buildings.RemoveAt(i);
            }
        }

        // tower <tier> <x> <y> [health percent]: one enemy lane tower; tower off: none left
        static void Tower(MatchState s, GameDefs d, TrainingTerm x)
        {
            int hall = DefIndex.Building(d, Placement.TownHallId);
            for (int i = s.Buildings.Count - 1; i >= 0; i--)
            {
                var b = s.Buildings[i];
                if (b.Owner != 1 || b.Def == hall || d.buildings[b.Def].laneTier <= 0) continue;
                s.Occupancy.ClearId(b.Id);
                s.Buildings.RemoveAt(i);
            }
            if (x.Text(0) == "off") return;
            int def = DefIndex.LaneTower(d, x.Int(0));
            var bd = d.buildings[def];
            var tower = new Building { Id = s.NextEntityId++, Owner = 1, Lane = 0, Def = def, Origin = new TilePos(x.Int(1), x.Int(2)), Hp = Math.Max(1, (int)((long)bd.hp * x.Int(3, 100) / 100)), BuildProgress = bd.buildTicks, Complete = true };
            s.Buildings.Add(tower);
            s.Occupancy.Set(tower, bd);
        }

        // ---------------- Who stands where ----------------

        /// <summary>The spot a gang member keeps (see <see cref="MovementSystem"/>); false for every other unit.</summary>
        internal static bool Stays(MatchState s, Unit u, out Vec2i at, out Vec2i foe, out bool hasFoe)
        {
            at = foe = default(Vec2i);
            hasFoe = false;
            if (!On(s) || u.Owner != 1 || u.IsHero) return false;
            foreach (var p in s.Training.Posts)
            {
                if (p.UnitId != u.Id) continue;
                if (!p.Stays) return false;
                at = new Vec2i(p.X, p.Y);
                // The gang wakes together: whoever comes near one of its posts has all of them on it.
                long best = long.MaxValue;
                foreach (var e in s.Units)
                {
                    if (e.Owner != 0 || e.Hp <= 0 || !NearGang(s, p.Gang, e.Pos)) continue;
                    long dist = Geo.DistSq(e.Pos, u.Pos);
                    if (dist < best) { best = dist; foe = e.Pos; hasFoe = true; }
                }
                // Nobody near: wounds close, so a scene played again is the same scene.
                if (!hasFoe && u.Hp < u.MaxHp && s.Tick % 5 == 0) u.Hp = Math.Min(u.MaxHp, u.Hp + Math.Max(1, u.MaxHp / 50));
                return true;
            }
            return false;
        }

        static bool NearGang(MatchState s, int gang, Vec2i at)
        {
            foreach (var p in s.Training.Posts)
                if (p.Gang == gang && p.Stays && Geo.DistSq(at, new Vec2i(p.X, p.Y)) <= (long)Leash * Leash) return true;
            return false;
        }

        /// <summary>After the hero AI: a hero with a scene to stand in rides there instead of on down the road.</summary>
        internal static void Steer(MatchState s, GameDefs d)
        {
            if (!On(s)) return;
            for (int player = 0; player < 2; player++)
            {
                if (!s.Training.HeroHeld[player] && !(player == 0 && s.Training.WithSoldiers)) continue;
                var h = s.Heroes[player * s.TeamSize];
                var u = HeroSystem.HeroUnit(s, h);
                if (u == null) continue;
                var at = new Vec2i(s.Training.HeroX[player], s.Training.HeroY[player]);
                if (player == 0 && s.Training.WithSoldiers)
                {
                    // In the middle of the soldiers: the nearest one, so nobody rides ahead alone.
                    long best = long.MaxValue;
                    foreach (var c in s.Units)
                        if (c.Owner == 0 && !c.IsHero && c.Hp > 0 && Geo.DistSq(c.Pos, u.Pos) < best) { best = Geo.DistSq(c.Pos, u.Pos); at = c.Pos; }
                    if (best == long.MaxValue && !s.Training.HeroHeld[0]) continue;
                }
                var th = s.Team.Heroes[h.Index];
                if (player == 1)
                {
                    // The rival waits at its spot, fights whoever comes and never leaves it.
                    th.RecallTicks = 0;
                    bool foe = u.TargetEntityId != 0 && Geo.DistSq(u.Pos, at) <= (long)Leash * Leash;
                    h.Mode = foe ? HeroMode.Fight : HeroMode.Lane;
                    if (!foe && u.Hp < u.MaxHp && s.Tick % 5 == 0) u.Hp = Math.Min(u.MaxHp, u.Hp + Math.Max(1, u.MaxHp / 50));
                }
                if (h.Mode != HeroMode.Lane || (player == 0 && h.Focus == HeroFocus.Guard)) continue;
                th.HasWalk = Geo.DistSq(u.Pos, at) > (long)HoldRange * HoldRange;
                th.WalkTo = at;
                if (!th.HasWalk) { th.HasWalk = true; th.WalkTo = u.Pos; }
                th.FollowId = 0;
                h.Goal = HeroRoute.FallbackGoal(s, d, player, at);
            }
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (!On(s)) return;
            var t = s.Training;
            h.Add(t.Mission); h.Add(t.Step); h.Add(t.StepTicks); h.Add(t.LingerTicks); h.Add(t.Done); h.Add(t.Repeats);
            h.Add(t.FirstId); h.Add(t.Deaths); h.Add(t.Level); h.Add(t.LowHp); h.Add(t.BackHp); h.Add(t.Marched);
            h.Add(t.Posts.Count);
            foreach (var p in t.Posts) { h.Add(p.UnitId); h.Add(p.Gang); h.Add(p.X); h.Add(p.Y); h.Add(p.Stays); }
            h.Add(t.WithSoldiers);
            for (int i = 0; i < t.HeroHeld.Length; i++) { h.Add(t.HeroHeld[i]); h.Add(t.HeroX[i]); h.Add(t.HeroY[i]); }
        }
    }
}
