using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>One of the deputy's tips (defs.json houseRules.stream.guide): what it says, and the number its moment waits for.</summary>
    [Serializable]
    public class GuideTip
    {
        public string id, title, text;
        public int amount;
    }

    /// <summary>
    /// The tutorial: an ordinary core-game match (<see cref="MatchLaunch.Guided"/>) in which the deputy says one thing at
    /// a time, when the match gives a reason. The
    /// match never waits: a tip goes when what it asks is done, on "Got it", or after a while. "Skip all tips" leaves
    /// the match as a normal one. It reads the match only; its buttons give the same orders as the HUD's.
    /// On the core screen (<see cref="CoreScreen"/>) the tip is a line in the message list, with its buttons on it, and
    /// the box at the top right stays away; an answered tip keeps its words there and loses its buttons.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class GuideHud : IHudPart
    {
        public const string PanelName = "guide";
        // Ticks a tip stays when its task is not done, and the quiet between two tips.
        const int StayTicks = 450;
        public const int GapTicks = 450; // 45 s between two tips (owner: fewer, not spam)
        /// <summary>The tip on screen (null for none), and the tips shown so far in this match, in order (for tests).</summary>
        public static string Now { get; private set; }
        public static readonly List<string> History = new List<string>();
        /// <summary>True once the player skipped all tips.</summary>
        public static bool Skipped { get; private set; }
        // The ids of the tips this match is done with, and those of a save just loaded, for the match about to begin.
        static readonly HashSet<string> seen = new HashSet<string>();
        static string loaded;
        const string SaveKey = "guide", SkippedWord = "skipped";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Now = null; History.Clear(); Skipped = false; seen.Clear(); loaded = null; }

        /// <summary>Puts into a save that it is the tutorial, and how far the deputy has come.</summary>
        public static void Write(SaveFile save) { if (MatchLaunch.Guided) save.Extras[SaveKey] = Skipped ? SkippedWord : string.Join(",", seen); }

        /// <summary>A loaded match is the tutorial again if it was, and the deputy goes on where he stopped.</summary>
        public static void Read(SaveFile save)
        {
            loaded = save.Extra(SaveKey);
            MatchLaunch.Guided = loaded != null;
        }

        MatchRunner runner;
        VisualElement root, panel;
        Label title, body, count;
        Button show;
        List<GuideTip> tips;
        int current = -1, shownAt, closedAt = -100000, lastTick = -1;
        Match boundTo;
        MatchSession listening;
        // What the tip on screen is about: a building, a trail, a hero, a number; and whether its order was given.
        int subject, lane, number, hero = -1;
        bool ordered;
        // The core screen: the tip's line in the list, and the words it said there last.
        bool listed;
        string saidWords = "";

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            runner = matchRunner;
            root = hudRoot;
            var old = root.Q(PanelName);
            if (old != null) old.RemoveFromHierarchy();
            if (tips == null) tips = Load();
            panel = new VisualElement { name = PanelName };
            var p = panel.style;
            p.position = Position.Absolute; p.top = 104; p.right = 12; p.width = 340;
            p.paddingLeft = p.paddingRight = 12; p.paddingTop = 8; p.paddingBottom = 8;
            p.backgroundColor = new Color(0.12f, 0.08f, 0.05f, 0.95f);
            p.borderTopWidth = p.borderBottomWidth = p.borderLeftWidth = p.borderRightWidth = 2;
            p.borderTopColor = p.borderBottomColor = p.borderLeftColor = p.borderRightColor = HudArt.Brass;
            p.borderTopLeftRadius = p.borderTopRightRadius = p.borderBottomLeftRadius = p.borderBottomRightRadius = 5;
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row; head.style.alignItems = Align.Center; head.style.marginBottom = 4;
            var star = HudArt.Icon("icon-g-guard");
            star.style.width = 26; star.style.height = 26; star.style.marginRight = 8; star.style.flexShrink = 0;
            head.Add(star);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1; words.style.flexShrink = 1;
            var who = new Label(TrainingOverlay.Speaker) { name = "guide-speaker", pickingMode = PickingMode.Ignore };
            who.style.color = HudArt.Brass; who.style.fontSize = 13;
            title = new Label { name = "guide-title", pickingMode = PickingMode.Ignore };
            title.style.color = HudArt.Cream; title.style.fontSize = 17; title.style.unityFontStyleAndWeight = FontStyle.Bold; title.style.whiteSpace = WhiteSpace.Normal;
            words.Add(who); words.Add(title);
            head.Add(words);
            count = new Label { name = "guide-count", pickingMode = PickingMode.Ignore };
            count.style.color = HudArt.Neutral; count.style.fontSize = 13; count.style.flexShrink = 0;
            head.Add(count);
            panel.Add(head);
            body = new Label { name = "guide-text", pickingMode = PickingMode.Ignore };
            body.style.color = HudArt.Cream; body.style.fontSize = 15; body.style.whiteSpace = WhiteSpace.Normal; body.style.marginBottom = 8;
            panel.Add(body);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row; row.style.justifyContent = Justify.FlexEnd; row.style.flexWrap = Wrap.Wrap;
            show = Button("guide-show", "Show me", Show);
            row.Add(show);
            row.Add(Button("guide-next", "Got it", Close));
            row.Add(Button("guide-skip-all", "Skip all tips", SkipAll));
            panel.Add(row);
            panel.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(panel);
        }

        static Button Button(string name, string text, Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("trade-button");
            b.style.marginLeft = 6; b.style.marginTop = 2;
            var t = new Label(text) { pickingMode = PickingMode.Ignore };
            t.AddToClassList("trade-button__text");
            b.Add(t);
            return b;
        }

        // The tips from defs.json (houseRules.stream.guide); the rules' own reader leaves them out.
        [Serializable] class File { public Rules houseRules; }
        [Serializable] class Rules { public Tips stream; }
        [Serializable] class Tips { public List<GuideTip> guide; }

        /// <summary>A tip's words as the data has them (the help page shows two), or null.</summary>
        public static string TextOf(string id) { return Load().Find(t => t.id == id)?.text; }

        static List<GuideTip> Load()
        {
            var asset = Resources.Load<TextAsset>(DefsLoader.ResourceName);
            var f = asset != null ? JsonUtility.FromJson<File>(asset.text) : null;
            return f != null && f.houseRules != null && f.houseRules.stream != null && f.houseRules.stream.guide != null ? f.houseRules.stream.guide : new List<GuideTip>();
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (panel == null || m == null) return;
            if (boundTo != m) Begin(m);
            bool on = MatchLaunch.Guided && Stream.On(m.State) && !Skipped && tips.Count > 0;
            if (!on) { panel.style.display = DisplayStyle.None; Now = null; return; }
            var s = m.State;
            listed = CoreScreen.On(runner);
            panel.style.display = !listed && current >= 0 && s.Winner == Winner.None ? DisplayStyle.Flex : DisplayStyle.None;
            if (s.Tick == lastTick) return;
            lastTick = s.Tick;
            if (current >= 0)
            {
                if (Done(m, tips[current].id) || s.Tick - shownAt >= StayTicks) Close();
                else Say(m);
                return;
            }
            // No pause after the first choice: the play style is picked, what now?
            bool taken = History.Count > 0 && History[History.Count - 1] == "welcome" && Done(m, "welcome");
            if (s.Tick - closedAt < GapTicks && !taken) return;
            for (int i = 0; i < tips.Count; i++)
            {
                if (seen.Contains(tips[i].id) || !Ready(m, tips[i])) continue;
                ordered = false;
                if (Done(m, tips[i].id)) { seen.Add(tips[i].id); continue; } // already done: no need to say it
                Open(m, i);
                return;
            }
        }

        void Begin(Match m)
        {
            boundTo = m;
            current = -1; closedAt = -100000; lastTick = -1;
            Now = null; History.Clear();
            seen.Clear();
            if (loaded != null) seen.UnionWith(loaded.Split(','));
            Skipped = loaded == SkippedWord;
            loaded = null;
            if (listening != null) listening.CommandQueued -= OnCommand;
            listening = runner.Session;
            if (listening != null) listening.CommandQueued += OnCommand;
        }

        // An order the tip on screen asked for.
        void OnCommand(int tick, Command c)
        {
            if (current < 0 || c == null || c.Player != runner.HumanPlayer) return;
            var m = runner.Match;
            string id = tips[current].id;
            if (id == "trails" && c is SetBuildingLane) ordered = true;
            else if (id == "upgrades" && (c is BuyLevel || c is BuyUpgrade)) ordered = true;
            else if (id == "brew" && c is BrewBuff) ordered = true;
            else if (id == "raid" && c is PlaceBuilding pb && m != null && pb.Def >= 0 && pb.Def < m.Defs.buildings.Count && m.Defs.buildings[pb.Def].category == "Defence") ordered = true;
        }

        void Open(Match m, int i)
        {
            current = i;
            shownAt = m.State.Tick;
            Now = tips[i].id;
            History.Add(Now);
            Say(m);
            panel.style.display = listed ? DisplayStyle.None : DisplayStyle.Flex;
            panel.BringToFront();
        }

        void Say(Match m)
        {
            var t = tips[current];
            title.text = t.title;
            body.text = Fill(m, t.text);
            count.text = (current + 1) + " / " + tips.Count;
            show.style.display = CanShow(t.id) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!listed || body.text == saidWords) return;
            saidWords = body.text;
            var got = new NewsButton("guide-next", "Got it", Close);
            var skip = new NewsButton("guide-skip-all", "Skip all", SkipAll);
            string words = TrainingOverlay.Speaker + ": " + t.title + ". " + body.text;
            if (CanShow(t.id)) EventFeed.PostButtons(NewsKind.Brass, "guide:" + t.id, words, "icon-g-guard", 600f, new NewsButton("guide-show", "Show me", Show), got, skip);
            else EventFeed.PostButtons(NewsKind.Brass, "guide:" + t.id, words, "icon-g-guard", 600f, got, skip);
        }

        /// <summary>"Got it": this tip goes; the next comes when its moment does.</summary>
        public void Close()
        {
            if (current < 0) return;
            EventFeed.Retire("guide:" + tips[current].id);
            saidWords = "";
            seen.Add(tips[current].id);
            current = -1;
            Now = null;
            closedAt = runner != null && runner.Match != null ? runner.Match.State.Tick : 0;
            panel.style.display = DisplayStyle.None;
        }

        /// <summary>No more tips: the match goes on as a normal one.</summary>
        public void SkipAll()
        {
            Close();
            Skipped = true;
            Now = null;
        }

        // ---------------- When a tip comes, and when it is done ----------------

        bool Ready(Match m, GuideTip t)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            switch (t.id)
            {
                case "welcome": return BuildBoard.Due(s, d, me) == BoardChoice.Build;
                // The build board: its Town pair open, and the first time the points buy a perk.
                case "boardtown": return BuildBoard.CanPickBranch(s, d, me, 0);
                case "boardperk":
                    if (!BuildBoard.On(s, d) || BuildBoard.PerkCount(s, me) > 0) return false;
                    for (int i = 0; i < BuildBoard.Rules(d).perks.Count; i++) if (BuildBoard.CanPickPerk(s, d, me, i)) return true;
                    return false;
                case "economy": return s.Tick >= t.amount;
                case "trails": subject = FirstPost(s, d, me, true); return subject != 0;
                case "heroes": return s.Tick >= t.amount;
                case "neighbour":
                    if (s.Tick < t.amount) return false;
                    int smithy = DefIndex.Building(d, "smithy");
                    foreach (var b in s.Buildings) if (b.Owner == me && b.Complete && Trains(d, b.Def) && StreamNeighbours.Friends(s, d, me, b.Def).Contains(smithy)) { subject = b.Id; return true; }
                    return false;
                case "raid": return Raid(s, d, me, t.amount);
                case "upgrades":
                    if (s.Players[me].Gold / 1000 < t.amount) return false;
                    foreach (var b in s.Buildings)
                        if (b.Owner == me && b.Complete && Trains(d, b.Def) && TownTech.CheckLevel(s, d, me, b.Id) == TechResult.Ok) { subject = b.Id; return true; }
                    return false;
                case "shop":
                    var shop = ShopSystem.BuildingOf(s, me);
                    if (shop == null) return false;
                    if (s.Players[me].Gold / 1000 < t.amount) return false; // no hero gold: the town pays for gear
                    foreach (var h in s.Heroes)
                        if (h.Owner == me && ShopSystem.NextWanted(s, d, h, false) >= 0) { subject = shop.Id; hero = h.Index; number = s.Players[me].Gold / 1000; return true; }
                    return false;
                case "brew":
                    if (me >= s.HouseRules.Spoils.Length || ShopSystem.BuildingOf(s, me) == null) return false;
                    foreach (int n in s.HouseRules.Spoils[me].Stock) if (n > 0) { subject = ShopSystem.BuildingOf(s, me).Id; return true; }
                    return false;
                case "bugle": return s.HouseRules.AllWait[me] == 0 && Pushed(s, d, me, t.amount);
                case "ghost": return s.HouseRules.GhostCame;
                case "tower":
                    for (int l = 0; l < Lanes.Count(s.Map); l++) if (Stream.FallenTowers(s, d, me, l) > 0) { lane = l; return true; }
                    return false;
                default: return false;
            }
        }

        bool Done(Match m, string id)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var sel = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            int picked = sel != null ? sel.SelectedBuildingId : 0;
            switch (id)
            {
                case "welcome": return !BuildBoard.On(s, d) ? Posts(s, d, me, false) > 0 : BuildBoard.BuildOf(s, me) >= 0;
                case "boardtown": return BuildBoard.BranchOf(s, me, 0) >= 0;
                case "boardperk": return BuildBoard.PerkCount(s, me) > 0;
                case "economy": return Has(s, d, me, "homestead") && Has(s, d, me, "lumbercamp") && Has(s, d, me, "mine");
                case "trails": return ordered || (picked != 0 && IsPost(s, d, picked));
                case "upgrades": return ordered;
                case "shop": return picked != 0 && picked == subject;
                case "brew": return ordered || (picked != 0 && picked == subject);
                case "bugle": return s.HouseRules.AllWait[me] > 0;
                case "raid": return ordered;
                case "neighbour": return StreamNeighbours.Links(s, d).Exists(l => StreamNeighbours.Pairs(d)[l.Pair].effect == StreamNeighbours.SoldierDamage && s.Buildings.Exists(b => b.Id == l.A && b.Owner == me));
                case "ghost": foreach (var side in s.HouseRules.Spoils) if (side.LegendWon) return true; return false;
                default: return false;
            }
        }

        static bool Trains(GameDefs d, int def) { return !string.IsNullOrEmpty(d.buildings[def].unlocksUnit); }

        static int Posts(MatchState s, GameDefs d, int me, bool complete)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == me && Trains(d, b.Def) && (!complete || b.Complete)) n++;
            return n;
        }

        static int FirstPost(MatchState s, GameDefs d, int me, bool complete)
        {
            foreach (var b in s.Buildings) if (b.Owner == me && Trains(d, b.Def) && (!complete || b.Complete)) return b.Id;
            return 0;
        }

        static bool IsPost(MatchState s, GameDefs d, int id)
        {
            foreach (var b in s.Buildings) if (b.Id == id) return Trains(d, b.Def);
            return false;
        }

        static bool Has(MatchState s, GameDefs d, int me, string id)
        {
            foreach (var b in s.Buildings) if (b.Owner == me && d.buildings[b.Def].id == id) return true;
            return false;
        }

        // Soldiers of the given side near a spot, heroes and camps left out.
        static int Near(MatchState s, Vec2i at, int side, bool hostile)
        {
            long near = 16L * Geo.Tile * 16L * Geo.Tile;
            int n = 0;
            foreach (var u in s.Units)
            {
                if (u.IsHero || u.Hp <= 0 || u.Owner == Camps.Neutral || Geo.DistSq(u.Pos, at) > near) continue;
                if (hostile ? Sides.Hostile(s, u.Owner, side) : u.Owner == side) n++;
            }
            return n;
        }

        // A raid on its way: at least `most` enemy soldiers near one of the town's trail towers, more than its own there.
        bool Raid(MatchState s, GameDefs d, int me, int most)
        {
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || b.Hp <= 0 || d.buildings[b.Def].laneTier <= 0) continue;
                var at = Geo.TileCenter(b.Origin);
                int theirs = Near(s, at, me, true);
                if (theirs >= most && theirs > Near(s, at, me, false)) { lane = b.Lane; number = theirs; subject = b.Id; return true; }
            }
            return false;
        }

        // A trail pushed: at least `most` of the town's soldiers at the enemy's next building there, twice theirs.
        public bool Pushed(MatchState s, GameDefs d, int me, int most)
        {
            int post = FirstPost(s, d, me, true), all = StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, me));
            if (post == 0) return false;
            for (int l = 0; l < Lanes.Count(s.Map); l++)
            {
                var next = Lanes.NextEnemyStructure(s, d, me, l);
                if (next == null || l == all) continue; // they all go there already
                var at = Geo.TileCenter(next.Origin);
                int ours = Near(s, at, me, false);
                if (ours >= most && ours >= 2 * Near(s, at, me, true)) { lane = l; subject = post; number = ours; return true; }
            }
            return false;
        }

        string Fill(Match m, string text)
        {
            var s = m.State; var d = m.Defs; var r = d.houseRules.stream;
            string building = "", heroName = "";
            foreach (var b in s.Buildings) if (b.Id == subject) { building = d.buildings[b.Def].name; break; }
            if (hero >= 0 && hero < s.Heroes.Length && s.Heroes[hero].Def >= 0 && s.Heroes[hero].Def < d.heroes.Count) heroName = d.heroes[s.Heroes[hero].Def].name;
            return GameKeys.Fill(text ?? "")
                .Replace("{trail}", StreamActions.LaneName(lane))
                .Replace("{building}", building)
                .Replace("{hero}", heroName)
                .Replace("{gold}", number.ToString())
                .Replace("{count}", number.ToString())
                .Replace("{percent}", r.levelPercent.ToString())
                .Replace("{seconds}", (r.allTicks / 10).ToString())
                .Replace("{all}", StreamControls.TrailWord(Lanes.Count(s.Map), Lanes.Count(s.Map)));
        }

        // ---------------- Show me ----------------

        static bool CanShow(string id)
        {
            return id == "trails" || id == "upgrades" || id == "shop" || id == "brew" || id == "bugle" || id == "raid" || id == "neighbour";
        }

        void Show()
        {
            var m = runner.Match;
            if (m == null || current < 0) return;
            if (tips[current].id == "upgrades") { StreamBoard.ShowBuildings(); return; } // its one button levels them all
            Building b = null;
            foreach (var x in m.State.Buildings) if (x.Id == subject) { b = x; break; }
            if (b == null) return;
            var rig = UnityEngine.Object.FindAnyObjectByType<RtsCamera>();
            if (rig != null) rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(b.Origin)), 18f);
            if (tips[current].id == "raid") return; // the tower: looked at, not opened
            var sel = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            if (sel != null) sel.Select(b.Id);
        }
    }
}
