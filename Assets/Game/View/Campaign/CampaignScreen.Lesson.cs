using System;
using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The campaign's training section, "Boomtown Harbour": the same map screen on a small map of its own, with Barnaby
    // Quill's one line over it, a light on what it is about, and nothing on screen that no chapter has shown yet. The
    // rules are in CampaignLesson. Nothing here writes the campaign's save or its prizes.
    public sealed partial class CampaignScreen
    {
        /// <summary>The chronicler who talks the player through the training.</summary>
        public const string Quill = "Barnaby Quill";
        const float HintAfter = 20f, HintAfterAlone = 60f, ReadSeconds = 5f;
        const string ProgressPrefix = "campaign.";

        static bool skipped;           // "Straight to the race", for this sitting

        CampaignLesson lesson;
        VisualElement lessonLayer, lessonCard, lessonGlow, lessonEnd;
        Label lessonLine, lessonCount;
        Button lessonGo;
        float lessonQuiet, lessonRead, lessonMarked;
        int lessonStep = -1;

        /// <summary>The training chapter playing, or null in the campaign (tests read it).</summary>
        public CampaignLesson Lesson { get { return lesson; } }
        public string LessonLine { get { return lessonLine != null ? lessonLine.text : ""; } }

        internal static void ForgetLesson() { skipped = false; }

        /// <summary>Whether the screen may show this: always in the campaign, in a chapter only once it was shown.</summary>
        bool Can(string what) { return lesson == null || lesson.Unlocked(what); }

        static CampaignLessonDefs lessonDefs;

        public static CampaignLessonDefs LoadLessons()
        {
            if (lessonDefs != null) return lessonDefs;
            var a = Resources.Load<TextAsset>("campaign");
            var b = Resources.Load<TextAsset>("campaign-training");
            if (a == null || b == null) return null;
            try { lessonDefs = CampaignLessonDefs.Parse(a.text, b.text); }
            catch (Exception e) { Debug.LogWarning("Campaign training: " + e.Message); }
            return lessonDefs;
        }

        static bool ChapterDone(string id) { return TrainingProgress.Done(ProgressPrefix + id); }

        static ChapterDef FirstOpenChapter(CampaignLessonDefs d)
        {
            foreach (var c in d.Chapters) if (!ChapterDone(c.Id)) return c;
            return null;
        }

        // ---------------- The offer and the list ----------------

        // Over the nations: the ropes first for whoever has not learned them, or straight on.
        void RopesRow(VisualElement card)
        {
            var d = LoadLessons();
            if (d == null) return;
            var next = FirstOpenChapter(d);
            bool offer = next != null && !skipped && savedGame == null;
            var row = MenuUi.Box("campaign-continue-row campaign-ropes", card, "campaign-ropes");
            row.Add(FrontendUi.Button("campaign-learn", "Learn the ropes", ShowChapters, offer, "campaign-continue"));
            if (offer) row.Add(FrontendUi.Button("campaign-straight", "Straight to the race", () => { skipped = true; ShowPick(); }, false, "campaign-continue"));
            MenuUi.Text(offer ? "Seven short chapters on a small map, one thing at a time." : "The training chapters, on a small map of their own.",
                "fe-body campaign-continue-text", row, "campaign-ropes-text");
        }

        /// <summary>The training chapters: each can be played, played again or left out.</summary>
        public void ShowChapters()
        {
            var d = LoadLessons();
            if (d == null) { ShowPick(); return; }
            LeaveLesson();
            Showing = View.Chapters;
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet fe-load fe-lessons", root, "campaign-chapters");
            FrontendArt.Trim(card);
            Head(card, "Boomtown Harbour", "Learn the ropes, one thing at a time. In any order.");
            var list = MenuUi.Box("fe-load__list", card);
            var next = FirstOpenChapter(d);
            list.Add(FrontendUi.Button("campaign-chapter-tour", "The campaign's map, all of it: a guided tour" + (TrainingProgress.Done(TourKey) ? ", seen: take it again" : ""), ShowTourOnly, false, "menu-button--slot fe-slot"));
            foreach (var c in d.Chapters)
            {
                string id = c.Id;
                list.Add(FrontendUi.Button("chapter-" + id, c.Number + ".  " + c.Concept + (ChapterDone(id) ? ", done: play it again" : ""),
                    () => StartChapter(id), next != null && next.Id == id, "menu-button--slot fe-slot"));
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-chapters-race", next == null ? "To the race" : "Straight to the race", ToTheRace, next == null));
            FrontendArt.Skin(card);
        }

        void ToTheRace()
        {
            LeaveLesson();
            skipped = true;
            ShowPick();
        }

        // The campaign's own map, words and save again.
        void LeaveLesson()
        {
            lesson = null;
            tourOnly = false; tourLayer = null; TourStop = -1;
            game = null; mapView = null; modal = null; lessonLayer = null;
            CardShown = Card.None;
            defs = LoadDefs();
            text = CampaignText.Load();
        }

        public void StartChapter(string id)
        {
            var d = LoadLessons();
            if (d == null || d.Find(id) == null) return;
            OpenLesson(new CampaignLesson(d, id));
        }

        void OpenLesson(CampaignLesson l)
        {
            lesson = l;
            defs = l.Defs.Map;
            text = LessonText(l.Defs);
            game = l.Game;
            lessonStep = -1;
            ShowMap();
        }

        static CampaignText LessonText(CampaignLessonDefs d)
        {
            var all = CampaignText.Load();
            var t = new CampaignText();
            foreach (var kv in all.Factions) t.Factions[kv.Key] = kv.Value;
            foreach (var kv in all.Terrains) t.Terrains[kv.Key] = kv.Value;
            foreach (var kv in d.Names) t.Territories[kv.Key] = new CampaignTerritoryText { Name = kv.Value, Blurb = d.Blurbs[kv.Key] };
            foreach (var kv in d.Finds) t.Discoveries[kv.Key] = new CampaignDiscoveryText { Title = kv.Value, Text = d.FindTexts[kv.Key] };
            return t;
        }

        // ---------------- The map screen, less what no chapter has shown ----------------

        void HideUntaught()
        {
            Gate("campaign-leaders", "leaders"); Gate("campaign-supplies", "supplies"); Gate("campaign-end-turn", "end-turn");
            Gate("campaign-legend", "leaders"); Gate("campaign-news", "end-turn"); Gate("campaign-news-title", "end-turn");
            root.Q("campaign-journal")?.AddToClassList("hidden");
            var key = root.Q("campaign-key");
            if (key != null) key.style.bottom = Can("leaders") ? StyleKeyword.Null : new StyleLength(8f); // no owners' row under it: off Ropewalk's name
            RowGate("campaign-gold", "gold"); RowGate("campaign-food", "food"); RowGate("campaign-trail", "trail");
        }

        void Gate(string name, string what) { root.Q(name)?.EnableInClassList("hidden", !Can(what)); }
        void RowGate(string name, string what) { root.Q(name)?.parent.parent.EnableInClassList("hidden", !Can(what)); } // with its icon

        string LessonTip(int i)
        {
            if (game == null || i < 0 || i >= game.TerritoryCount) return "";
            int owner = game.Owner(i);
            string s = owner == game.Player ? "Yours" : owner < 0 ? "Nobody's yet" : Sentence("Held by " + F(owner));
            if (Can("income")) s += "\nIncome: +" + defs.Territories[i].Gold + " gold, +" + defs.Territories[i].Food + " food";
            return s;
        }

        // A special place, in words: what it pays and what it brings to a battle.
        string SpecialWords(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var sp = defs.Special(id);
            var parts = new List<string>();
            if (sp.Gold > 0) parts.Add("+" + sp.Gold + " gold");
            if (sp.Food > 0) parts.Add("+" + sp.Food + " food");
            if (lesson == null)
            {
                if (sp.StartGold > 0) parts.Add(sp.StartGold + " gold more in battle");
                if (sp.WavePercent > 0) parts.Add("first soldiers +" + sp.WavePercent + "%");
                if (!string.IsNullOrEmpty(sp.FreeBuilding)) parts.Add("a " + sp.FreeBuilding + " ready in battle");
            }
            return parts.Count == 0 ? "" : char.ToUpperInvariant(id[0]) + id.Substring(1) + ": " + string.Join(", ", parts);
        }

        // ---------------- After every move ----------------

        void AfterLessonMove()
        {
            lesson.Check();
            lessonQuiet = 0f;
            if (lesson.Game != game)
            {
                // The same turn again, as a fresh game: the map is built over it.
                game = lesson.Game;
                int keep = selectedTerritory;
                ShowMap();
                if (keep >= 0) SelectRegion(keep);
                return;
            }
            for (; discoveriesSeen < game.DiscoveredCount; discoveriesSeen++)
            {
                int t = game.Discoveries[discoveriesSeen];
                if (game.DiscoveredBy(t) == game.Player && lesson.Defs.Finds.ContainsKey(defs.Territories[t].Id)) discoveryQueue.Enqueue(t);
            }
            if (lesson.Shown) lessonRead = 0f;
            RefreshMap();
            NextCard();
            if (lesson.Shown && discoveryQueue.Count == 0 && CardShown != Card.None) CloseCard(); // what happened is on the map
            Speak();
        }

        /// <summary>The result was read (by itself after a moment, or pressed): the next step.</summary>
        public void NextLessonStep()
        {
            if (lesson == null || !lesson.Shown || discoveryQueue.Count > 0) return;
            lesson.Go();
            if (lesson.Done) { ShowLessonEnd(); return; }
            CloseCard();
            game = lesson.Game;
            eventCursor = 0; oldEvents = 0;
            discoveriesSeen = game.DiscoveredCount;
            RefreshMap();
            Speak();
        }

        // ---------------- Quill's line and the light ----------------

        void LessonLayer()
        {
            lessonLayer = null; lessonEnd = null; noteLayer = null; StoryNote = "";
            if (lesson == null) return;
            lessonLayer = MenuUi.Box("training-layer", root, "campaign-lesson");
            lessonLayer.pickingMode = PickingMode.Ignore;
            lessonGlow = MenuUi.Box("training-glow hidden", lessonLayer, "campaign-lesson-glow");
            lessonGlow.pickingMode = PickingMode.Ignore;
            lessonCard = MenuUi.Box("training-card training-card--campaign", lessonLayer, "campaign-lesson-card");
            Wood.Nail(lessonCard);
            var top = MenuUi.Box("training-card__top", lessonCard);
            MenuUi.Text(Quill, "training-card__speaker", top, "campaign-lesson-speaker");
            lessonCount = MenuUi.Text("", "training-card__count", top, "campaign-lesson-count");
            lessonLine = MenuUi.Text("", "training-card__line", lessonCard, "campaign-lesson-line");
            lessonGo = MenuUi.Button("campaign-lesson-go", "Go on", NextLessonStep, false, "menu-button--small hidden");
            lessonCard.Add(lessonGo);
            lessonLayer.schedule.Execute(LessonTick).Every(33);
            lessonQuiet = 0f;
            Speak();
        }

        void Speak()
        {
            if (lesson == null || lessonLine == null || lesson.Done) return;
            var s = lesson.Step;
            if (lesson.Index != lessonStep) { lessonStep = lesson.Index; lessonQuiet = 0f; lessonMarked = 0f; }
            bool hint = lessonQuiet > (s.Part == "alone" ? HintAfterAlone : HintAfter) && s.Hint.Length > 0;
            string say = lesson.Shown ? s.After : lesson.Wrong.Length > 0 ? lesson.Wrong : hint ? s.Hint : s.Line;
            if (say.Length == 0) say = s.Line;
            say = lesson.Fill(say);
            if (lessonLine.text != say) lessonLine.text = say;
            lessonCount.text = (lesson.Index + 1) + " of " + lesson.Chapter.Steps.Count;
            lessonCard.EnableInClassList("training-card--result", lesson.Shown);
            lessonGo.EnableInClassList("hidden", !lesson.Shown);
        }

        void LessonTick()
        {
            if (lesson == null || lessonLayer == null || lesson.Done) return;
            float dt = 0.033f;
            if (lesson.Shown)
            {
                lessonGlow.AddToClassList("hidden");
                if (discoveryQueue.Count > 0) return;
                lessonRead += dt;
                if (lessonRead >= ReadSeconds || lesson.Step.After.Length == 0) NextLessonStep();
                return;
            }
            lessonQuiet += dt;
            Speak();
            var target = LessonTarget();
            lessonGlow.EnableInClassList("hidden", target == null);
            if (target == null) return;
            lessonMarked += dt;
            Light(lessonLayer, lessonGlow, target, lessonMarked);
        }

        // The light round a part of the screen: it closes in when it comes and then breathes a little.
        static void Light(VisualElement layer, VisualElement glow, VisualElement target, float marked)
        {
            var round = target.worldBound;
            // A region is lit with its name, so the line never runs through the letters.
            var name = target.name != null && target.name.StartsWith("campaign-marker-") ? layer.panel.visualTree.Q("campaign-name-" + target.name.Substring("campaign-marker-".Length)) : null;
            if (name != null && Visible(name))
                round = Rect.MinMaxRect(Mathf.Min(round.xMin, name.worldBound.xMin), Mathf.Min(round.yMin, name.worldBound.yMin), Mathf.Max(round.xMax, name.worldBound.xMax), Mathf.Max(round.yMax, name.worldBound.yMax));
            var tl = layer.WorldToLocal(round.min);
            var br = layer.WorldToLocal(round.max);
            float pad = 4f + 26f * Mathf.Exp(-marked * 5f) + 1.5f * Mathf.Sin(Time.unscaledTime * 4f);
            glow.style.left = tl.x - pad; glow.style.top = tl.y - pad;
            glow.style.width = br.x - tl.x + 2f * pad; glow.style.height = br.y - tl.y + 2f * pad;
        }

        // The region first, until it is picked; then the first of the step's buttons that is on screen and can be pressed.
        VisualElement LessonTarget()
        {
            var s = lesson.Step;
            bool alone = s.Part == "alone" && lessonQuiet <= HintAfterAlone;
            if (alone) return null;
            int region = s.Region.Length > 0 ? defs.Territory(s.Region) : -1;
            var marker = region >= 0 ? root.Q("campaign-marker-" + s.Region) : null;
            foreach (var n in s.Point.Split('|'))
            {
                if (n.Length == 0) continue;
                // A button about the region means nothing while another one is picked.
                if (marker != null && CardShown == Card.None && selectedTerritory != region && (n == "campaign-attack" || n == "campaign-fortify" || n == "campaign-region-odds")) return marker;
                var e = root.Q(n);
                if (e == null || !e.enabledInHierarchy || !Visible(e)) continue;
                if (CardShown != Card.None && !modal.Contains(e)) continue;
                return e;
            }
            return CardShown == Card.None ? marker : null;
        }

        static bool Visible(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return e.worldBound.width >= 2f;
        }

        // ---------------- The end of a chapter ----------------

        void ShowLessonEnd()
        {
            TrainingProgress.SetDone(ProgressPrefix + lesson.Chapter.Id);
            PlayerPrefs.Save();
            CloseCard();
            RefreshMap();
            lessonGlow.AddToClassList("hidden");
            lessonCard.AddToClassList("hidden");
            lessonEnd = MenuUi.Box("training-done", lessonLayer, "campaign-lesson-done");
            Wood.Nail(lessonEnd);
            MenuUi.Text("Chapter done", "training-card__speaker", lessonEnd);
            MenuUi.Text(lesson.Chapter.Concept, "training-done__title", lessonEnd);
            MenuUi.Text(lesson.Chapter.Done, "training-card__line", lessonEnd);
            var row = MenuUi.Box("menu-row menu-row--end", lessonEnd);
            row.Add(MenuUi.Button("campaign-lesson-list", "All chapters", ShowChapters, false));
            int k = lesson.Defs.Chapters.IndexOf(lesson.Chapter);
            if (k + 1 < lesson.Defs.Chapters.Count)
            {
                var next = lesson.Defs.Chapters[k + 1];
                row.Add(MenuUi.Button("campaign-lesson-next", "Next: " + next.Concept, () => StartChapter(next.Id), true));
            }
            else row.Add(MenuUi.Button("campaign-lesson-next", "Start the race", ToTheRace, true));
        }
    }
}
