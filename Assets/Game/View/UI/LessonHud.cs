using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The list of a lesson (<see cref="Lesson"/>), at the top left of an ordinary match: a chapter's goals, in any order and
    /// without a deadline. A goal met ticks itself; a click on one opens its words, and "Show me" points at what it is about.
    /// After the basics the match waits while the player picks: on with the list, or alone. It reads the match only.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LessonHud : IHudPart
    {
        public const string PanelName = "lesson-list", ChoiceName = "lesson-choice";
        const int RefreshTicks = 5;
        const float RestSeconds = 4f; // a finished chapter stays this long before the next one opens
        const string SaveKey = "lesson";

        /// <summary>The part built last (tests).</summary>
        public static LessonHud Current { get; private set; }
        static string loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; loaded = null; }

        /// <summary>Into a save: which lesson, its chapter and the goals met, as "id|chapter|1.0,1.3".</summary>
        public static void Write(SaveFile save)
        {
            if (MatchLaunch.LessonId != null && Current != null) save.Extras[SaveKey] = MatchLaunch.LessonId + "|" + Current.Chapter + "|" + string.Join(",", Current.met);
        }

        public static void Read(SaveFile save)
        {
            loaded = save.Extra(SaveKey);
            MatchLaunch.LessonId = loaded != null ? loaded.Split('|')[0] : null;
        }

        sealed class Line
        {
            public LessonGoal Goal;
            public string Key;
            public Button Row, Show;
            public Label Count, Waits;
        }

        MatchRunner runner;
        PlacementController placement;
        HudController hud;
        VisualElement panel, body, choice;
        Label title, sub, rest;
        Button fold;
        Lesson lesson;
        LessonGuide guide;
        HeroPanel heroes;
        readonly HashSet<string> met = new HashSet<string>();
        readonly List<Line> lines = new List<Line>();
        Match boundTo;
        MatchSession listening;
        int shownTick = int.MinValue, open = -1;
        float doneAt = -1f;
        bool folded;
        readonly HashSet<string> hand = new HashSet<string>(); // goals' kinds the player's own hand has just met
        bool trailSet;
        const int MendTicks = 50;
        int mendTick;

        /// <summary>The chapter on screen, and whether the match waits for the player's choice (tests).</summary>
        public int Chapter { get; private set; }
        public bool Choosing { get; private set; }
        public bool Met(int chapter, int goal) { return met.Contains(chapter + "." + goal); }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Current = this;
            runner = matchRunner;
            placement = UnityEngine.Object.FindAnyObjectByType<PlacementController>();
            hud = UnityEngine.Object.FindAnyObjectByType<HudController>();
            foreach (var n in new[] { PanelName, ChoiceName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var parent = root.Q("hud") ?? root;

            panel = StreamControls.Panel(PanelName);
            var head = HudArt.Box("lesson__head", panel);
            title = HudArt.Text("", "lesson__title", head, "lesson-title");
            fold = StreamControls.Small(head, "lesson-fold", "Hide", () => { folded = !folded; Fold(); });
            body = HudArt.Box("lesson__body", panel);
            WindowFrame.Attach(panel);
            panel.style.display = DisplayStyle.None;
            parent.Add(panel);

            choice = HudArt.Box("lesson-choice", parent, ChoiceName);
            choice.pickingMode = PickingMode.Position;
            var card = StreamControls.Panel("lesson-choice-card");
            choice.Add(card);
            HudArt.Text("You know the basics", "lesson-choice__title", card);
            HudArt.Text("Your town stands and you know what everything is for. The match goes on from here either way.", "lesson-choice__text", card);
            var row = HudArt.Box("lesson-choice__row", card);
            Pick(row, "lesson-go-on", "Keep the list", "Winning a trail, holding the others and the end game, one goal at a time.", GoOn);
            Pick(row, "lesson-alone", "On my own", "The list and the tips go away. You find the rest out yourself.", Alone);
            choice.style.display = DisplayStyle.None;
            guide = new LessonGuide(runner, placement, hud, parent);
            choice.BringToFront();
            boundTo = null;
        }

        static void Pick(VisualElement row, string name, string word, string text, Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("lesson-choice__pick");
            HudArt.Text(word, "lesson-choice__word", b);
            HudArt.Text(text, "lesson-choice__small", b);
            row.Add(b);
        }

        void Begin(Match m)
        {
            boundTo = m;
            met.Clear();
            Chapter = 0; Choosing = false; folded = false; doneAt = -1f; trailSet = false; hand.Clear();
            shownTick = int.MinValue;
            lesson = MatchLaunch.LessonId != null ? Lessons.Find(MatchLaunch.LessonId) : null;
            if (loaded != null && lesson != null)
            {
                var p = loaded.Split('|');
                if (p.Length == 3 && int.TryParse(p[1], out int c)) { Chapter = Mathf.Clamp(c, 0, lesson.chapters.Count - 1); foreach (var k in p[2].Split(',')) if (k.Length > 0) met.Add(k); }
            }
            loaded = null;
            if (listening != null) listening.CommandQueued -= OnCommand;
            listening = lesson != null ? runner.Session : null;
            if (listening != null) listening.CommandQueued += OnCommand;
            choice.style.display = DisplayStyle.None;
            if (lesson != null) Fill();
        }

        void OnCommand(int tick, Command c)
        {
            if (c == null || c.Player != runner.HumanPlayer) return;
            if (c is BrewBuff) Did("brew");
            if (c is RepairLaneTower || c is RepairTownWall) Did("repair");
            if (c is SetBuildingLane || c is SendAll) { trailSet = true; Did("trail"); }
        }

        // The chapter's goals as lines.
        void Fill()
        {
            var ch = lesson.chapters[Chapter];
            title.text = lesson.name;
            body.Clear();
            lines.Clear();
            sub = HudArt.Text((Chapter + 1) + " of " + lesson.chapters.Count + "   " + ch.title, "lesson__chapter", body, "lesson-chapter");
            HudArt.Text(ch.line, "lesson__line", body);
            for (int i = 0; i < ch.goals.Count; i++)
            {
                int at = i;
                var g = ch.goals[i];
                var row = new Button(() => Open(open == at ? -1 : at)) { name = "lesson-goal-" + i, focusable = false };
                row.ClearClassList();
                row.AddToClassList("lesson-goal");
                var top = HudArt.Box("lesson-goal__top", row);
                var l = new Line { Goal = g, Key = Chapter + "." + i, Row = row };
                HudArt.Box("lesson-goal__tick", top);
                HudArt.Text(g.title, "lesson-goal__title", top);
                l.Count = HudArt.Text("", "lesson-goal__count", top);
                HudArt.Text(g.text, "lesson-goal__text", row);
                l.Waits = HudArt.Text("", "lesson-goal__waits", row, "lesson-waits-" + i);
                if (CanShow(g)) { l.Show = StreamControls.Small(row, "lesson-show-" + i, "Show me", () => Show(g)); l.Show.AddToClassList("lesson-goal__show"); }
                body.Add(row);
                lines.Add(l);
            }
            rest = HudArt.Text("", "lesson__line", body);
            open = -1;
            Check();
            Open(FirstOpen());
            Fold();
        }

        int FirstOpen() { return lines.FindIndex(l => !met.Contains(l.Key)); }

        void Open(int at)
        {
            open = at;
            for (int i = 0; i < lines.Count; i++) lines[i].Row.EnableInClassList("lesson-goal--open", i == at);
        }

        void Fold()
        {
            body.style.display = folded ? DisplayStyle.None : DisplayStyle.Flex;
            fold.Q<Label>().text = folded ? "Show" : "Hide";
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (panel == null || m == null) return;
            if (boundTo != m) Begin(m);
            var s = m.State;
            if (lesson != null && s.Winner != Winner.None && Sides.Won(s, runner.HumanPlayer) && !Lessons.Won(lesson.id)) Lessons.SetWon(lesson.id);
            bool on = lesson != null && s.Winner == Winner.None;
            panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) { choice.style.display = DisplayStyle.None; guide.Clear(); return; }
            if (Choosing) { guide.Clear(); if (!runner.MenuUp) runner.Paused = true; return; } // Esc and back: it still waits
            Hand(s);
            if (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick && hand.Count == 0) { Next(); if (Guiding && !Choosing) guide.Frame(); return; }
            shownTick = s.Tick;
            Check();
            Next();
            if (lesson == null || Choosing) return;
            var now = open >= 0 && open < lines.Count && !met.Contains(lines[open].Key) ? lines[open] : null;
            if (now != null) Say(now.Waits, LessonGuide.Waits(s, m.Defs, runner.HumanPlayer, now.Goal));
            if (!Guiding) return;
            guide.Point(now != null ? now.Goal : null, true);
            guide.Frame();
        }

        /// <summary>The first match shows every step by itself; the advanced lessons leave the spots to the player.</summary>
        bool Guiding { get { return lesson != null && lesson.id == Lessons.First; } }
        public LessonGuide Guide { get { return guide; } }
        /// <summary>The open goal, or null (tests).</summary>
        public LessonGoal Now { get { return lesson != null && open >= 0 && open < lines.Count ? lines[open].Goal : null; } }

        static void Say(Label l, string words)
        {
            if (l.text == words) return;
            l.text = words;
            l.EnableInClassList("lesson-goal__waits--on", words.Length > 0);
        }

        // What the player's hand does that leaves no mark on the match.
        void Hand(MatchState s)
        {
            if (InfoMode.Asked) { InfoMode.Asked = false; Did("info"); }
            if (hud != null && hud.State != null && hud.State.HeroOpen)
            {
                Did("hero");
                if (heroes == null) heroes = UnityEngine.Object.FindAnyObjectByType<HeroPanel>();
                var h = heroes != null ? Teams.At(s, runner.HumanPlayer, heroes.Slot) : null;
                if (h != null && h.Items.Count > 0) Did("gear");
            }
            if (placement != null && placement.SelectedBuildingId != 0 && ShopSystem.BuildingOf(s, runner.HumanPlayer) is Building shop && shop.Id == placement.SelectedBuildingId) Did("shop");
            // Nothing to mend: the step is done once its button has been in sight for a while.
            var now = Now;
            if (!StreamBoard.Open || now == null || now.kind != "repair" || !NothingToMend(s)) mendTick = s.Tick;
            else if (s.Tick - mendTick >= MendTicks) Did("repair");
            if (Waits("look") && UnityEngine.Object.FindAnyObjectByType<RtsCamera>() is RtsCamera rig && (rig.Focus - EnemyHall(s)).sqrMagnitude < 14f * 14f) Did("look");
        }

        bool NothingToMend(MatchState s)
        {
            var mine = new List<int>();
            foreach (var b in s.Buildings) if (b.Owner == runner.HumanPlayer) mine.Add(b.Id);
            return StreamOrders.Repair(s, runner.Match.Defs, runner.HumanPlayer, mine, true, out _, out _).Count == 0;
        }

        bool Waits(string kind)
        {
            for (int i = 0; i < lines.Count; i++) if (lines[i].Goal.kind == kind && !met.Contains(lines[i].Key)) return true;
            return false;
        }

        void Did(string kind) { if (Waits(kind)) hand.Add(kind); }

        Vector3 EnemyHall(MatchState s) { return WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[Sides.Rival(s, runner.HumanPlayer)])); }

        void Check()
        {
            var m = runner.Match;
            var s = m.State;
            int me = runner.HumanPlayer;
            var ch = lesson.chapters[Chapter];
            foreach (var l in lines)
            {
                var g = l.Goal;
                bool was = met.Contains(l.Key);
                int need = Lessons.Need(g, ch.any), have = 0;
                if (!was)
                {
                    have = Lessons.Have(s, m.Defs, me, g);
                    int lane = StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, me));
                    bool byHand = hand.Contains(g.kind) || (g.kind == "all" && trailSet && lane >= 0 && lane < Lanes.Count(s.Map));
                    if (byHand || (need > 0 && have >= need))
                    {
                        met.Add(l.Key);
                        Sfx.Play(Sound.UiOpen);
                        int at = lines.IndexOf(l);
                        if (open == at) Open(FirstOpen());
                    }
                }
                bool on = met.Contains(l.Key);
                l.Row.EnableInClassList("lesson-goal--met", on);
                string count = !on && need > 1 ? have + " of " + need : "";
                if (l.Count.text != count) l.Count.text = count;
            }
            hand.Clear();
        }

        // A chapter whose goals are all met: a breath, then the choice or the next one. The last one stays.
        void Next()
        {
            if (FirstOpen() >= 0) { doneAt = -1f; return; }
            bool last = Chapter + 1 >= lesson.chapters.Count;
            if (doneAt < 0f)
            {
                doneAt = Time.unscaledTime;
                rest.text = last ? "That is all of it. Now win the match." : "Done. Well built.";
            }
            if (last || Time.unscaledTime - doneAt < RestSeconds || runner.Paused) return;
            if (lesson.chapters[Chapter].choice) { Choosing = true; runner.Paused = true; choice.style.display = DisplayStyle.Flex; choice.BringToFront(); HoverCard.Hide(); return; }
            Turn();
        }

        void Turn() { Chapter++; doneAt = -1f; shownTick = int.MinValue; Fill(); } // the guide looks at once

        void EndChoice() { Choosing = false; choice.style.display = DisplayStyle.None; runner.Paused = false; }

        public void GoOn() { if (!Choosing) return; EndChoice(); Turn(); }

        /// <summary>No list and no tips from here on: the match is an ordinary one.</summary>
        public void Alone()
        {
            EndChoice();
            lesson = null;
            guide.Clear();
            MatchLaunch.LessonId = null;
            GuideHud.Stop();
        }

        // ---------------- Show me ----------------

        static bool CanShow(LessonGoal g)
        {
            switch (g.kind) { case "own": case "site": case "link": case "level": case "hall": case "item": case "shop": case "brew": case "look": case "posts": case "kinds": return true; default: return false; }
        }

        void Show(LessonGoal g)
        {
            var m = runner.Match;
            var s = m.State;
            int me = runner.HumanPlayer;
            switch (g.kind)
            {
                case "look": var rig = UnityEngine.Object.FindAnyObjectByType<RtsCamera>(); if (rig != null) rig.LookAt(EnemyHall(s), 24f); return;
                case "level": case "hall": StreamBoard.SetOpen(true); return;
                case "item": case "shop": case "brew": var shop = ShopSystem.BuildingOf(s, me); if (shop != null && placement != null) placement.Select(shop.Id); return;
                case "posts": case "kinds": Reveal(m, "range"); return;
                case "link": Reveal(m, g.what == StreamNeighbours.SoldierDamage ? "smithy" : g.what == StreamNeighbours.Growth ? "saloon" : "windmill"); return;
            }
            // The first of the list the town has not got.
            foreach (var id in g.what.Split(','))
                if (g.kind == "site" || g.amount > 1 || !s.Buildings.Exists(b => b.Owner == me && m.Defs.buildings[b.Def].id == id)) { Reveal(m, id); return; }
        }

        void Reveal(Match m, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            if (def >= 0 && hud != null) hud.BuildBar.Reveal(def);
        }
    }
}
