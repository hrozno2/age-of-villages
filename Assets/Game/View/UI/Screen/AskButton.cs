using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The one round i button beside the minimap (owner, 25 Dec): press it, then click anything, on the ground, on the
    /// small map or on the screen, and its wiki page opens. While it is lit a sheet over the whole screen takes every
    /// click, so none selects, places, buys or sends anything; what the pointer is on gets an outline and its name. The
    /// match stands still from the press until the page is closed (not over the network).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class AskButton : IHudPart
    {
        public const string ButtonName = "ask-button", SheetName = "ask-sheet";
        const string Say = "Click anything to read about it. Right-click to stop.", Nothing = "Nothing here. Try a building, a soldier or a hero.";
        const float HeroReach = 26f, SoldierReach = 20f, MapReach = 7f; // panel pixels round the pointer

        /// <summary>What the pointer is on: its page, its name, and its place on the panel.</summary>
        public struct Target { public string Page, Name; public Rect Box; }

        /// <summary>The part of the match that is on (tests).</summary>
        public static AskButton Current { get; private set; }
        public static bool Lit { get { return Current != null && Current.sheet != null; } }

        static readonly string[] PeoplesParts = { RuckusHud.RowName, DeepRacesHud.GalleryName, DeepRacesHud.BargainName, DeepRacesHud.WindowName };

        // The page of a part of the screen, asked for when it is pointed at.
        static readonly ConditionalWeakTable<VisualElement, Func<string>> pages = new ConditionalWeakTable<VisualElement, Func<string>>();

        /// <summary>Says which page this part of the screen opens. A hover card's <see cref="CardInfo.Wiki"/> does the same.</summary>
        public static void Mark(VisualElement e, Func<string> page) { pages.Remove(e); pages.Add(e, page); }

        MatchRunner runner;
        PlacementController placement;
        HudController hud;
        EndScreen end;
        VisualElement root, sheet, outline;
        Label name, line, dot;
        Button button;
        Vector2 pointer;
        bool wasPaused;
        readonly List<Renderer> parts = new List<Renderer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; }

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            if (Lit) Current.Stop(); // the screen is built anew
            Current = this;
            root = hudRoot;
            runner = matchRunner;
            placement = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            hud = UnityEngine.Object.FindAnyObjectByType<HudController>();
            end = UnityEngine.Object.FindAnyObjectByType<EndScreen>();
            root.Q(ButtonName)?.RemoveFromHierarchy();
            root.Q(SheetName)?.RemoveFromHierarchy();
            button = new Button { name = ButtonName, text = "i", focusable = false };
            button.ClearClassList();
            button.AddToClassList("ask-button");
            button.clickable.clickedWithEventInfo += e => { pointer = e is IPointerEvent p ? (Vector2)p.position : button.worldBound.center; Press(); };
            root.Q("build-dock").Add(button); // it stands on the bar's top edge, however tall the bar is
            foreach (var part in PeoplesParts)
                if (root.Q(part) is var own && own != null) Mark(own, () => "people:" + RaceSystem.Def(runner.Match.State, runner.Match.Defs, runner.HumanPlayer)?.id);
            Mark(root.Q("info-card"), () => { var b = TownTech.Find(runner.Match.State, placement.SelectedBuildingId); return b != null ? "building:" + runner.Match.Defs.buildings[b.Def].id : null; });
            Mark(root.Q("hero-panel"), () => { var h = Teams.At(runner.Match.State, runner.HumanPlayer, UnityEngine.Object.FindAnyObjectByType<HeroPanel>().Slot); return h != null ? "hero:" + runner.Match.Defs.heroes[h.Def].id : null; });
        }

        public void Refresh()
        {
            bool shows = Stream.On(runner.Match.State) && runner.Match.State.Winner == Winner.None;
            button.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (sheet != null && (!shows || runner.MenuUp)) Stop();
        }

        /// <summary>The button: lights it, or puts it out.</summary>
        public void Press()
        {
            if (sheet != null) { Stop(); return; }
            if (runner.MenuUp || runner.IsLoading) return;
            HoverCard.Hide();
            wasPaused = runner.Paused;
            runner.Paused = true;
            WikiPage.Reading = GameKeys.Quiet = true;
            button.AddToClassList("ask-button--lit");
            sheet = new VisualElement { name = SheetName };
            sheet.StretchToParentSize();
            outline = HudArt.Box("ask-outline hidden", sheet, "ask-outline");
            name = HudArt.Text("", "ask-name hidden", sheet, "ask-name");
            line = HudArt.Text("", "ask-line", sheet, "ask-line");
            dot = HudArt.Text("i", "ask-dot", sheet);
            Tell(Say);
            sheet.RegisterCallback<PointerMoveEvent>(e => { pointer = e.position; Aim(); });
            sheet.RegisterCallback<PointerDownEvent>(e => { pointer = e.position; if (e.button == 1) Stop(); else if (e.button == 0) Click(); e.StopPropagation(); });
            sheet.schedule.Execute(Aim).Every(60); // the view can move under a pointer that rests
            root.Add(sheet);
            Aim();
        }

        void Stop()
        {
            sheet.RemoveFromHierarchy();
            sheet = null;
            button.RemoveFromClassList("ask-button--lit");
            WikiPage.Reading = GameKeys.Quiet = false;
            runner.Paused = wasPaused;
        }

        /// <summary>Esc puts a lit i out first.</summary>
        public static bool CloseOnEscape()
        {
            if (!Lit) return false;
            Current.Stop();
            return true;
        }

        void Tell(string words) { line.text = words + "\n" + (runner.Paused ? "Paused" : "The match goes on"); }

        void Click()
        {
            if (button.worldBound.Contains(pointer)) { Stop(); return; }
            var on = At(pointer);
            if (on.Page == null) { Tell(Nothing); return; }
            Stop(); // the page takes the pause over in the same moment
            end.ShowWiki(on.Page);
        }

        void Aim()
        {
            if (sheet == null) return;
            var on = At(pointer);
            outline.EnableInClassList("hidden", on.Page == null);
            name.EnableInClassList("hidden", on.Page == null);
            var all = sheet.layout.size;
            if (on.Page != null)
            {
                name.text = on.Name;
                Put(outline, on.Box.x - 4f, on.Box.y - 4f);
                outline.style.width = on.Box.width + 8f; outline.style.height = on.Box.height + 8f;
                Put(name, Mathf.Clamp(on.Box.x - 4f, 4f, all.x - 220f), on.Box.y > 34f ? on.Box.y - 32f : on.Box.yMax + 6f);
            }
            // Beside the pointer, on the side where there is room.
            float y = pointer.y + 90f < all.y ? pointer.y + 24f : pointer.y - 74f;
            Put(line, pointer.x + 460f < all.x ? pointer.x + 42f : pointer.x - 420f, y);
            Put(dot, pointer.x + 14f, y);
        }

        static void Put(VisualElement e, float x, float y) { e.style.left = x; e.style.top = y; }

        // ---------------- What is there ----------------

        /// <summary>What stands at this point of the panel: a part of the screen, a sign on the small map, or something on
        /// the ground. Its page is null where there is nothing to read about.</summary>
        public Target At(Vector2 at)
        {
            var book = WikiBook.For(runner.Match);
            if (sheet != null) sheet.pickingMode = PickingMode.Ignore;
            var top = root.panel.Pick(at);
            var pixel = Pixel(at);
            bool screen = top != null || placement.IsOverUi(pixel);
            if (sheet != null) sheet.pickingMode = PickingMode.Position;
            var map = hud.Minimap != null ? hud.Minimap.Map : null;
            if (map != null && map.worldBound.Contains(at) && (top == null || map.Contains(top)))
            {
                var mark = Within(book, map, at);
                if (mark.Page != null) return mark;
                var spot = Ground(book, at, w => map.LocalToWorld(hud.Minimap.ToMinimap(w)), hud.Minimap.ToWorld(map.WorldToLocal(at)), true);
                return spot.Page != null ? spot : Named(book, "smallmap", map.worldBound);
            }
            if (!screen)
            {
                bool land = placement.GroundAt(pixel, out var ground);
                return Ground(book, at, w => OnPanel(w), land ? ground : (Vector3?)null, false);
            }
            var inside = top != null ? Within(book, top, at) : default;
            for (var e = top; inside.Page == null && e != null; e = e.parent)
            {
                string page = PageOf(book, e);
                if (page != null) inside = Named(book, page, e.worldBound);
            }
            return inside;
        }

        static Target Named(WikiBook book, string page, Rect box, string whose = "") { return new Target { Page = page, Name = whose + book.NameOf(page), Box = box }; }

        // The innermost part at this point that has a page, whether it takes the pointer or not.
        static Target Within(WikiBook book, VisualElement e, Vector2 at)
        {
            if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || !e.worldBound.Contains(at)) return default;
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--)
            {
                var found = Within(book, e.hierarchy[i], at);
                if (found.Page != null) return found;
            }
            string page = PageOf(book, e);
            return page != null ? Named(book, page, e.worldBound) : default;
        }

        static string PageOf(WikiBook book, VisualElement e)
        {
            string page = pages.TryGetValue(e, out var asked) ? asked() : null;
            return page != null && book.NameOf(page) != null ? page : book.PageOn(e.name);
        }

        Vector2 Pixel(Vector2 at)
        {
            var size = root.panel.visualTree.layout.size;
            return new Vector2(at.x / size.x * Screen.width, (1f - at.y / size.y) * Screen.height);
        }

        Vector2 OnPanel(Vector3 world)
        {
            var v = Camera.main.WorldToViewportPoint(world);
            var size = root.panel.visualTree.layout.size;
            return v.z > 0f ? new Vector2(v.x * size.x, (1f - v.y) * size.y) : new Vector2(-9999f, -9999f);
        }

        // Heroes before soldiers before buildings before the land; of two the nearer one. What the fog hides is not there.
        Target Ground(WikiBook book, Vector2 at, Func<Vector3, Vector2> show, Vector3? ground, bool map)
        {
            var s = runner.Match.State; var d = runner.Match.Defs;
            var best = default(Target);
            float near = float.MaxValue;
            void Try(string page, int owner, Vector3 foot, float tall, float reach)
            {
                Vector2 a = show(foot), b = map ? a : show(foot + Vector3.up * tall);
                float t = Mathf.Clamp01(Vector2.Dot(at - a, b - a) / Mathf.Max(0.01f, (b - a).sqrMagnitude)), dist = (at - Vector2.Lerp(a, b, t)).magnitude;
                if (dist > (map ? MapReach : reach) || dist >= near || book.NameOf(page) == null) return;
                near = dist;
                float wide = map ? 7f : Mathf.Max(12f, (a - b).magnitude * 0.45f);
                best = Named(book, page, Rect.MinMaxRect(Mathf.Min(a.x, b.x) - wide, Mathf.Min(a.y, b.y) - (map ? wide : 0f), Mathf.Max(a.x, b.x) + wide, Mathf.Max(a.y, b.y) + (map ? wide : 4f)),
                    owner >= 0 && !HudArt.Friend(owner, runner.HumanPlayer) ? "Enemy " : "");
            }
            foreach (var u in s.Units)
                if (u.IsHero && u.Hp > 0 && !FogOfWar.Hides(u.Owner, u.Pos)) Try("hero:" + d.heroes[s.Heroes[u.HeroIndex].Def].id, u.Owner, WorldGround.On(WorldSpace.FromMilli(u.Pos)), 1.6f, HeroReach);
            if (best.Page != null) return best;
            foreach (var u in s.Units)
                if (!u.IsHero && u.Hp > 0 && !FogOfWar.Hides(u.Owner, u.Pos)) Try(Camps.IsNeutral(u) ? "camps" : "soldier:" + d.units[u.Def].id, Camps.IsNeutral(u) ? -1 : u.Owner, WorldGround.On(WorldSpace.FromMilli(u.Pos)), 1.2f, SoldierReach);
            for (int p = 0; p < s.Builders.Length && !map; p++)
                if (!FogOfWar.Hides(p, s.Builders[p].Pos)) Try("workers", p, WorldGround.On(WorldSpace.FromMilli(s.Builders[p].Pos)), 1.2f, SoldierReach);
            for (int p = 0; s.Shop != null && p < s.Shop.Players.Length; p++)
                if (s.Shop.Players[p].Wagon.Cart is var cart && cart != null && !FogOfWar.Hides(p, cart.Pos)) Try("wagon", p, WorldGround.On(WorldSpace.FromMilli(cart.Pos)), 1f, SoldierReach);
            if (!map) Drawn<GatherView>("Hauler", "workers", Try);
            if (best.Page != null) return best;

            Drawn<StationTrainView>("Station train", "building:" + d.houseRules.stream.places.station, Try);
            Drawn<TrainView>("Train", "mapevent", Try);
            Drawn<MapEventView>("Map event", "mapevent", Try);
            if (best.Page != null) return best;

            if (ground == null) return best;
            var g = ground.Value;
            var tile = new TilePos(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.z));
            var b0 = TownTech.Find(s, map ? BuildingNear(s, d, g) : placement.BuildingAt(Pixel(at)));
            if (b0 != null)
            {
                var def = d.buildings[b0.Def];
                string id = Walls.IsPieceDef(s, b0.Def) ? "wall" : def.id;
                var centre = WorldSpace.FootprintCenter(b0.Origin, def.width, def.height);
                Rect box = default;
                for (int i = 0; i < 8; i++)
                {
                    var c = show(centre + new Vector3((i & 1) == 0 ? -def.width * 0.5f : def.width * 0.5f, map ? 0f : (i & 2) == 0 ? 0f : 2f, (i & 4) == 0 ? -def.height * 0.5f : def.height * 0.5f));
                    box = i == 0 ? new Rect(c, Vector2.zero) : Rect.MinMaxRect(Mathf.Min(box.xMin, c.x), Mathf.Min(box.yMin, c.y), Mathf.Max(box.xMax, c.x), Mathf.Max(box.yMax, c.y));
                }
                return Named(book, "building:" + id, box, HudArt.Friend(b0.Owner, runner.HumanPlayer) ? "" : "Enemy ");
            }
            // The land: a camp's place, a spot won, trees, a field, gold.
            for (int i = 0; s.Lane != null && i < s.Lane.Camps.Length; i++) if (Near(s.Lane.Camps[i].Pos, 3f)) return Spot("camps");
            for (int i = 0; i < s.Players.Length * Lanes.Count(s.Map); i++)
                if (Stream.WonSpot(s, d, i / Lanes.Count(s.Map), i % Lanes.Count(s.Map), out var spot) && Near(spot, 2.5f)) return Spot("forward");
            for (int i = 0; s.Map.ResourcePoints != null && i < s.Map.ResourcePoints.Length; i++)
                if (Near(s.Map.ResourcePoints[i].Pos, d.gather != null ? d.gather.claimRadius : 2f)) return Spot(s.Map.ResourcePoints[i].Kind.ToString().ToLowerInvariant());
            if (map || tile.X < 0 || tile.Y < 0 || tile.X >= s.Map.Width || tile.Y >= s.Map.Height) return default;
            switch (s.Map.At(tile.X, tile.Y))
            {
                case Sim.Terrain.Forest: return Spot("wood");
                case Sim.Terrain.Fertile: return Spot("food");
                case Sim.Terrain.GoldVein: return Spot("gold");
            }
            return default;

            bool Near(TilePos p, float tiles) { var c = WorldSpace.TileCenter(p); return (c.x - g.x) * (c.x - g.x) + (c.z - g.z) * (c.z - g.z) <= tiles * tiles && FogOfWar.Seen(c); }
            Target Spot(string page) { return Named(book, page, new Rect(at.x - 26f, at.y - 20f, 52f, 40f)); }
        }

        // What only the view knows: the haulers, the trains, the big things of a map. Whatever of them shows now.
        void Drawn<T>(string start, string page, Action<string, int, Vector3, float, float> found) where T : Component
        {
            var view = UnityEngine.Object.FindAnyObjectByType<T>();
            if (view == null) return;
            foreach (Transform child in view.transform) // the views stand on one object: each knows its own parts by name
            {
                if (!child.name.StartsWith(start) || !child.gameObject.activeInHierarchy) continue;
                child.GetComponentsInChildren(false, parts);
                foreach (var r in parts)
                {
                    var b = r.bounds;
                    if (r.enabled && b.extents.magnitude < 4f) found(page, -1, new Vector3(b.center.x, b.min.y, b.center.z), b.size.y, SoldierReach + 4f);
                }
            }
        }

        static int BuildingNear(MatchState s, GameDefs d, Vector3 g)
        {
            var views = UnityEngine.Object.FindAnyObjectByType<BuildingViews>();
            foreach (var b in s.Buildings)
            {
                var def = d.buildings[b.Def];
                if (b.Hp > 0 && g.x >= b.Origin.X - 0.7f && g.z >= b.Origin.Y - 0.7f && g.x <= b.Origin.X + def.width + 0.7f && g.z <= b.Origin.Y + def.height + 0.7f && views.TryGet(b.Id, out var v) && v != null) return b.Id;
            }
            return 0;
        }
    }
}
