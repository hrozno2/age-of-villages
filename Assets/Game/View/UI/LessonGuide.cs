using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Shows a lesson's open goal by itself (<see cref="LessonHud"/>): it opens the building's tab, lights its button and
    /// stands its ghost on a good spot, or lights the button the goal needs. <see cref="Waits"/> says what holds a goal up.
    /// It reads the match only; the player still places and clicks everything.
    /// </summary>
    public sealed class LessonGuide
    {
        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly HudController hud;
        readonly VisualElement root, glow;
        readonly TrainingMarks marks;
        LessonGoal goal;
        string shown = "";
        int searchedAt;
        string point = ""; // the open goal's buttons now

        /// <summary>The building the open goal asks for (-1: none), and its spot, if there is one.</summary>
        public int Def { get; private set; } = -1;
        public bool HasSpot { get; private set; }
        public TilePos Spot { get; private set; }
        /// <summary>The lit button, or null.</summary>
        public VisualElement Lit { get; private set; }

        public LessonGuide(MatchRunner runner, PlacementController placement, HudController hud, VisualElement root)
        {
            this.runner = runner; this.placement = placement; this.hud = hud; this.root = root;
            var old = root.Q("lesson-glow");
            if (old != null) old.RemoveFromHierarchy();
            glow = HudArt.Box("lesson-glow", root, "lesson-glow");
            glow.style.display = DisplayStyle.None;
            marks = new TrainingMarks(runner, placement);
        }

        public void Clear()
        {
            goal = null; Def = -1; HasSpot = false;
            glow.style.display = DisplayStyle.None;
            Lit = null;
            Mark("");
            marks.Draw(false);
        }

        /// <summary>A few times a second: what the open goal needs now. Look: the view may go to a spot that is off the screen.</summary>
        public void Point(LessonGoal g, bool look)
        {
            if (g == null) { Clear(); return; }
            var m = runner.Match; var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            int def = Wanted(s, d, me, g);
            bool fresh = g != goal || def != Def;
            goal = g; Def = def;
            point = Buttons(s, d, me, g);
            if (fresh || (HasSpot ? !Free(s, d, me, def, Spot) : s.Tick >= searchedAt + 50 || s.Tick < searchedAt))
            {
                searchedAt = s.Tick;
                HasSpot = LessonSpots.Find(s, d, me, def, g, out var at);
                Spot = at;
                if (HasSpot && fresh && look && !placement.Active) LookAt(def, at);
            }
            if (fresh && def >= 0 && !placement.Active) hud.BuildBar.Reveal(def);
            var shop = g.kind == "shop" ? ShopSystem.BuildingOf(s, me) : null;
            Mark(HasSpot ? "ghost " + d.buildings[def].id + " " + Spot.X + " " + Spot.Y : shop != null ? "building " + d.buildings[shop.Def].id + " 0" : "");
        }

        /// <summary>Every frame: the light on the button, and the marks on the ground.</summary>
        public void Frame()
        {
            marks.Draw(goal != null);
            var target = goal != null ? Target() : null;
            glow.style.display = target != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (target != Lit && target != null)
            {
                glow.BringToFront(); // over a window that has just opened
                target.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(target);
            }
            Lit = target;
            if (target == null) return;
            var min = root.WorldToLocal(target.worldBound.min);
            var max = root.WorldToLocal(target.worldBound.max);
            float pad = 4f + 1.5f * Mathf.Sin(Time.unscaledTime * 4f);
            glow.style.left = min.x - pad; glow.style.top = min.y - pad;
            glow.style.width = max.x - min.x + 2f * pad; glow.style.height = max.y - min.y + 2f * pad;
        }

        VisualElement Target()
        {
            var d = runner.Match.Defs;
            if (Def >= 0) { var close = First("board-close|shop-close"); if (close != null) return close; } // the ground is under it
            if (Def >= 0) return placement.Active && placement.Def == Def ? null : First("build-" + d.buildings[Def].id);
            return First(point);
        }

        // The buttons to light, the first on screen. A goal about heroes: the one that does it now.
        string Buttons(MatchState s, GameDefs d, int me, LessonGoal g)
        {
            if ((g.kind == "hall" || g.kind == "level") && Waits(s, d, me, g) == "On its way.") return ""; // the button itself fills up
            if (g.kind == "level" && TownTech.HallTier(s, me) < 2) return "board-hall-up|board-tab-town|board-open";
            if (g.kind == "gear") { int slot = Geared(s, me); return slot < 0 ? "" : "roster-tile-" + slot; }
            if (g.kind == "brew") return Drink(s, d, me, out int brew, out int hero) == SpoilResult.Ok ? "brew-" + brew + "-" + hero + "|" + g.point : "";
            return g.point;
        }

        // The first hero who carries an item, or -1.
        static int Geared(MatchState s, int me)
        {
            for (int k = 0; k < s.TeamSize; k++) if (Teams.At(s, me, k) is HeroState h && h.Items.Count > 0) return k;
            return -1;
        }

        // A drink the shop can make now and a hero for it; else why not.
        static SpoilResult Drink(MatchState s, GameDefs d, int me, out int brew, out int hero)
        {
            var why = SpoilResult.None;
            hero = 0;
            for (brew = d.houseRules.stream.brews.Count - 1; brew >= 0; brew--) // the shop's own order: its top row first
                for (hero = 0; hero < s.TeamSize; hero++)
                {
                    var r = StreamSpoils.CheckBrew(s, d, me, brew, hero);
                    if (r == SpoilResult.Ok) return r;
                    if (r != SpoilResult.None) why = r;
                }
            return why;
        }

        // The first of these that is on screen.
        VisualElement First(string names)
        {
            if (string.IsNullOrEmpty(names)) return null;
            foreach (var n in names.Split('|')) { var e = root.Q(n); if (e != null && TrainingOverlay.OnScreen(e)) return e; if (e != null) e = root.Query(n).ToList().Find(TrainingOverlay.OnScreen); if (e != null) return e; }
            return null;
        }

        void Mark(string world)
        {
            if (world == shown) return;
            shown = world;
            marks.Show(world, out _);
        }

        void LookAt(int def, TilePos at)
        {
            var b = runner.Match.Defs.buildings[def];
            var spot = WorldSpace.FootprintCenter(at, b.width, b.height);
            var cam = Camera.main;
            var rig = UnityEngine.Object.FindAnyObjectByType<RtsCamera>();
            if (cam == null || rig == null) return;
            var p = cam.WorldToViewportPoint(spot);
            if (p.z <= 0f || p.x < 0.25f || p.x > 0.85f || p.y < 0.3f || p.y > 0.85f) rig.LookAt(spot, RtsCamera.HomeHeight);
        }

        internal static bool Free(MatchState s, GameDefs d, int me, int def, TilePos at)
        {
            var r = Placement.Validate(s, d, me, def, at);
            return r == PlacementResult.Ok || r == PlacementResult.CannotAfford;
        }

        // ---------------- What a goal asks for ----------------

        static int Count(MatchState s, GameDefs d, int me, string id)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == me && b.Hp > 0 && d.buildings[b.Def].id == id) n++;
            return n;
        }

        static bool Rising(MatchState s, GameDefs d, int me, Predicate<string> of)
        {
            return s.Buildings.Exists(b => b.Owner == me && b.Hp > 0 && !b.Complete && of(d.buildings[b.Def].id));
        }

        /// <summary>The building to put up next for this goal, or -1: it asks for none, or enough of them stand or are going up.</summary>
        static int Wanted(MatchState s, GameDefs d, int me, LessonGoal g)
        {
            string id = null;
            switch (g.kind)
            {
                case "own":
                    foreach (var one in g.what.Split(','))
                        if (Count(s, d, me, one) < (g.what.Contains(",") ? 1 : g.amount) && Stream.Offered(s, d, DefIndex.Building(d, one), me)) { id = one; break; }
                    break;
                case "site": if (!Rising(s, d, me, x => x == g.what)) id = g.what; break;
                case "link":
                    // The helper first; when it stands with nothing beside it, the building it helps.
                    string helper = g.what == StreamNeighbours.SoldierDamage ? "smithy" : g.what == StreamNeighbours.Growth ? "saloon" : "windmill";
                    string helped = g.what == StreamNeighbours.SoldierDamage ? "range" : g.what == StreamNeighbours.Growth ? "house" : null;
                    if (!Rising(s, d, me, x => x == helper || x == helped)) id = helped == null || Count(s, d, me, helper) == 0 ? helper : helped;
                    break;
                case "posts": case "kinds":
                    if (Rising(s, d, me, x => !string.IsNullOrEmpty(d.buildings[DefIndex.Building(d, x)].unlocksUnit))) break;
                    for (int i = 0; i < d.buildings.Count && id == null; i++)
                        if (!string.IsNullOrEmpty(d.buildings[i].unlocksUnit) && !d.buildings[i].requiresPower && Count(s, d, me, d.buildings[i].id) == 0 && Stream.Offered(s, d, i, me)
                            && BuildBoard.HallTierFor(s, d, me, i) <= TownTech.HallTier(s, me)) id = d.buildings[i].id;
                    break;
            }
            return id == null ? -1 : DefIndex.Building(d, id);
        }

        /// <summary>What an unmet goal waits for, in plain words; empty when the player can do it now.</summary>
        public static string Waits(MatchState s, GameDefs d, int me, LessonGoal g)
        {
            int tier = TownTech.HallTier(s, me);
            if (g.kind == "hall")
            {
                var r = TownTech.CheckTier(s, d, me);
                return r == TechResult.Busy ? "On its way." : r == TechResult.CannotAfford ? Lacks(s, me, BountyBoard.Price(s, me, TownTech.TierPrice(d, tier + 1))) : "";
            }
            if ((g.kind == "level" || g.kind == "perk") && tier < 2) return "First: Town Hall level 2.";
            if (g.kind == "level")
            {
                string why = "";
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != me || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit) || TownTech.Level(s, b) >= 2) continue;
                    var r = TownTech.CheckLevel(s, d, me, b.Id);
                    if (r == TechResult.Ok) return "";
                    if (r == TechResult.Busy) return "On its way.";
                    if (r == TechResult.NeedsStaff) why = "It waits for a worker: build a House.";
                    else if (r == TechResult.CannotAfford) why = Lacks(s, me, StreamOrders.LevelPrice(s, d, me, b.Id));
                }
                return why;
            }
            if (g.kind == "gear") return Geared(s, me) < 0 ? "The first item is on its way." : "";
            if (g.kind == "brew")
            {
                var r = Drink(s, d, me, out _, out _);
                return r == SpoilResult.Ok ? "" : r == SpoilResult.None ? "First your heroes must clear a wild camp." : "Wait a moment: the shop is busy.";
            }
            int def = Wanted(s, d, me, g);
            if (def < 0) return g.kind == "own" || g.kind == "link" || g.kind == "site" ? "On its way." : "";
            int needs = BuildBoard.HallTierFor(s, d, me, def);
            if (needs > tier) return "First: Town Hall level " + needs + ".";
            if (Stream.NextIsFree(s, d, me, def)) return "";
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int gold, out int stone);
            return Lacks(s, me, new TechPrice { Wood = wood, Gold = gold, Stone = stone });
        }

        static string Lacks(MatchState s, int me, TechPrice price)
        {
            var p = s.Players[me];
            var parts = new List<string>();
            Lack(parts, price.Wood, p.Wood, "wood"); Lack(parts, price.Stone, p.Stone, "stone"); Lack(parts, price.Gold, p.Gold, "gold");
            return parts.Count == 0 ? "" : "Wait for " + string.Join(" and ", parts) + ".";
        }

        static void Lack(List<string> into, int price, int have, string word)
        {
            if (have < price * 1000) into.Add((price - have / 1000) + " more " + word);
        }
    }

    /// <summary>A good spot for a building in the tutorial: legal, beside what it helps, off the trails and off the ground camps need.</summary>
    public static class LessonSpots
    {
        const int Reach = 22;

        public static bool Find(MatchState s, GameDefs d, int me, int def, LessonGoal g, out TilePos best)
        {
            best = default(TilePos);
            if (def < 0) return false;
            var b = d.buildings[def];
            var hall = s.Map.TownHalls[me];
            var sites = new StreamNeighbours.Sites();
            sites.Prepare(s, d, me, def);
            var links = new List<NeighbourLink>();
            var anchor = Anchor(s, d, me, g.near, b.id == "depot");
            var from = anchor != null ? anchor.Origin : hall;
            bool camp = Gathering.IsCamp(d, def), found = false;
            float top = 0f;
            var ahead = new Vector2(s.Map.Width * 0.5f - hall.X, s.Map.Height * 0.5f - hall.Y).normalized;
            foreach (var c in Centres(s, d, me, def, camp, from))
                for (int y = c.Y - c.Reach; y <= c.Y + c.Reach; y++)
                    for (int x = c.X - c.Reach; x <= c.X + c.Reach; x++)
                    {
                        if (x < 0 || y < 0 || x > s.Map.Width - b.width || y > s.Map.Height - b.height) continue;
                        float score = -4f * Mathf.Sqrt((x - from.X) * (x - from.X) + (y - from.Y) * (y - from.Y));
                        if (camp) score += c.Point ? -6f * Mathf.Sqrt((x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y)) : 4f * Trees(s, x, y);
                        else
                        {
                            links.Clear();
                            score += sites.At(x, y, links);
                            foreach (var l in links) if (g.kind == "link" && StreamNeighbours.Pairs(d)[l.Pair].effect == g.what) score += 1000f;
                            float way = (x - hall.X) * ahead.x + (y - hall.Y) * ahead.y;
                            score += g.side == "front" ? 3f * way : g.side == "back" ? -3f * way : 0f;
                            score -= Harm(s, d, me, b, x, y, links);
                        }
                        // The cheap part first: only a better spot is asked whether it is allowed.
                        if ((found && score <= top) || !LessonGuide.Free(s, d, me, def, new TilePos(x, y))) continue;
                        if (g.kind == "site" && Taken(s, d, me, def, new TilePos(x, y))) continue;
                        found = true; top = score; best = new TilePos(x, y);
                    }
            return found;
        }

        struct Area { public int X, Y, Reach; public bool Point; }

        // Where to look: round the veins, fields and rocks of a camp's kind; else round the town or what it goes beside.
        static List<Area> Centres(MatchState s, GameDefs d, int me, int def, bool camp, TilePos from)
        {
            var list = new List<Area>();
            var kind = Gathering.CampResource(d, def);
            if (camp && kind != Resource.Wood)
                foreach (var p in s.Map.ResourcePoints) if (p.Kind == kind) list.Add(new Area { X = p.Pos.X, Y = p.Pos.Y, Reach = 6, Point = true });
            if (list.Count == 0) list.Add(new Area { X = from.X, Y = from.Y, Reach = Reach });
            return list;
        }

        // The building it goes near: the first of the list the town has; for a Depot the one farthest from the hall.
        static Building Anchor(MatchState s, GameDefs d, int me, string near, bool farthest)
        {
            if (string.IsNullOrEmpty(near)) return null;
            var hall = s.Map.TownHalls[me];
            foreach (var id in near.Split(','))
            {
                Building at = null;
                int most = -1;
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != me || b.Hp <= 0 || d.buildings[b.Def].id != id) continue;
                    int far = (b.Origin.X - hall.X) * (b.Origin.X - hall.X) + (b.Origin.Y - hall.Y) * (b.Origin.Y - hall.Y);
                    if (at != null && (!farthest || far <= most)) continue;
                    at = b; most = far;
                }
                if (at != null) return at;
            }
            return null;
        }

        static int Trees(MatchState s, int x, int y)
        {
            int n = 0;
            for (int j = y - 3; j <= y + 4; j++) for (int i = x - 3; i <= x + 4; i++) if (i >= 0 && j >= 0 && i < s.Map.Width && j < s.Map.Height && Land.TreeStands(s, i, j)) n++;
            return Mathf.Min(n, 20);
        }

        // What a spot spoils: the hall's own room, a camp's side where its helper goes, fields and veins, a trail.
        static float Harm(MatchState s, GameDefs d, int me, BuildingDef b, int x, int y, List<NeighbourLink> links)
        {
            float harm = 0f;
            foreach (var o in s.Buildings)
            {
                if (o.Owner != me || o.Hp <= 0) continue;
                var od = d.buildings[o.Def];
                int gap = Mathf.Max(Gap(x, b.width, o.Origin.X, od.width), Gap(y, b.height, o.Origin.Y, od.height));
                if (od.id == Placement.TownHallId && gap < 2) harm += 40f;
                if (gap < 1 && Gathering.IsCamp(d, o.Def) && !links.Exists(l => l.A == o.Id || l.B == o.Id)) harm += 90f;
            }
            for (int j = y; j < y + b.height; j++) for (int i = x; i < x + b.width; i++)
            {
                var t = s.Map.At(i, j);
                if (t == Sim.Terrain.Fertile || t == Sim.Terrain.GoldVein) harm += 40f;
            }
            var centre = Land.Centre(b, new TilePos(x, y));
            for (int l = 0; l < Lanes.Count(s.Map); l++) if (SupplyLine.OnLane(s, me, l, centre, 2 * Geo.Tile, out _)) { harm += 60f; break; }
            return harm;
        }

        static int Gap(int a, int aw, int b, int bw) { return Mathf.Max(b - (a + aw), a - (b + bw)); }

        static bool Taken(MatchState s, GameDefs d, int me, int def, TilePos at)
        {
            int point = Gathering.PointAt(s, d, def, at);
            return s.Buildings.Exists(b => b.Owner == me && b.Def == def && b.Hp > 0 && Gathering.PointOf(s, d, b) == point);
        }
    }
}
