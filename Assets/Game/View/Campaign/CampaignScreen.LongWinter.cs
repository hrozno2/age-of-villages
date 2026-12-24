using System;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The Long Winter: its door on the campaign page, and its own page, five battles in a row told in letters.
    public sealed partial class CampaignScreen
    {
        void WinterRow(VisualElement card)
        {
            var story = LongWinterProgress.Story;
            if (story == null) return;
            var row = MenuUi.Box("campaign-continue-row campaign-winter-row", card, "campaign-long-winter-row");
            bool open = CampaignUnlocks.LongWinter;
            if (open) row.Add(FrontendUi.Button("campaign-winter-open", "The Long Winter", ShowWinter, false, "campaign-continue"));
            MenuUi.Text(open ? "Five battles from the Elder Pact's side of this war. " + WonCount(story)
                : "The Long Winter: five battles from the Elder Pact's side of this war. Win The Race for Kade, with any ending, to open it.",
                open ? "fe-body campaign-continue-text" : "fe-sub", row, "campaign-long-winter");
        }

        static string WonCount(LongWinter story) { return LongWinterProgress.Won + " of " + story.Battles.Count + " won."; }

        /// <summary>The five battles: the won ones with their letters, the next one with its briefing, the rest closed.</summary>
        public void ShowWinter()
        {
            var story = LongWinterProgress.Story;
            if (story == null || !CampaignUnlocks.LongWinter) { ShowPick(); return; }
            string last = LongWinterProgress.Last;
            LongWinterProgress.Last = null;
            int won = LongWinterProgress.Won, fought = last != null ? story.IndexOf(last) : -1;
            Showing = View.Winter;
            root.Clear();
            var card = MenuUi.Box("menu-card fe-sheet fe-campaign campaign-winter", root, "campaign-winter");
            FrontendArt.Trim(card);
            Head(card, "The Long Winter", "The same war from the other side. " + WonCount(story));
            WinterDifficulty(card);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "winter-list" };
            scroll.AddToClassList("campaign-journal");
            card.Add(scroll);
            var list = scroll.contentContainer;
            VisualElement at = Entry(list, "winter-opening", "A letter from Mother Wrack", story.Opening);
            for (int k = 0; k < story.Battles.Count; k++)
            {
                var entry = WinterBattle(list, story.Battles[k], k, won, k == fought);
                if (won > 0 && k == (fought >= 0 ? fought : won - 1)) at = entry;
            }
            if (won == story.Battles.Count)
            {
                var end = Entry(list, "winter-ending", "The end of the winter", story.Ending);
                if (fought < 0 || fought == won - 1) at = end;
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("winter-back", "Back", () => { MenuSounds.Back(); ShowPick(); }, false, null, true));
            FrontendArt.Skin(card);
            // The newest letter first in view, once the list knows its heights.
            EventCallback<GeometryChangedEvent> show = null;
            show = e => { list.UnregisterCallback(show); scroll.scrollOffset = new UnityEngine.Vector2(0f, at.layout.y); };
            list.RegisterCallback(show);
        }

        void WinterDifficulty(VisualElement card)
        {
            var row = MenuUi.Box("menu-row", card, "winter-difficulty");
            foreach (var d in defs.Difficulties)
            {
                string id = d.Id;
                row.Add(FrontendUi.Button("winter-difficulty-" + id, text.Difficulty(id).Name, () => { LongWinterProgress.Difficulty = id; ShowWinter(); }, id == LongWinterProgress.Difficulty));
            }
            MenuUi.Text("Easy: weaker enemies, and the clock on your side. Hard: the other way round.", "fe-sub", row, "winter-difficulty-text");
        }

        static VisualElement Entry(VisualElement list, string name, string title, string words)
        {
            var entry = MenuUi.Box("campaign-leader", list, name);
            MenuUi.Text(title, "campaign-leader__name", entry);
            if (words.Length > 0) MenuUi.Text(words, "fe-body", entry, name + "-text");
            return entry;
        }

        VisualElement WinterBattle(VisualElement list, LongWinterBattle w, int k, int won, bool fought)
        {
            string id = w.Battle.Territory, title = (k + 1) + ". " + w.Title;
            if (k < won)
            {
                var done = Entry(list, id, title + ". Won", w.After);
                MenuUi.Box("menu-row", done).Add(FrontendUi.Button(id + "-fight", "Fight it again", () => FightWinter(k), false, "campaign-small"));
                return done;
            }
            if (k > won) return Entry(list, id, title, "Closed until the battle before it is won.");
            var entry = Entry(list, id, title, fought ? "Still to be won. Nothing is lost but the day." : "");
            var b = LongWinterProgress.Setup(k);
            b.TryLayout(out var layout);
            MenuUi.Text("You lead the " + People(w.People) + " against " + text.FactionName(w.Against) + " (" + People(w.EnemyPeople) + "). " + FrontendText.Title(layout, MenuText.Load()) + ", " + WeatherName(w.Weather).ToLowerInvariant() + ".", "fe-sub", entry, id + "-who");
            MenuUi.Text(w.Voice + ": \"" + w.Briefing + "\"", "fe-body", entry, id + "-briefing");
            MenuUi.Text("Goal: " + CampaignGoal.Goal(b), "fe-faction__bonus", entry, id + "-goal");
            MenuUi.Text("Here: " + w.Twist, "fe-body", entry, id + "-twist");
            if (k > 0) MenuUi.Text("You bring: " + Bonus(b.PlayerBonus), "fe-body", entry, id + "-yours");
            MenuUi.Text("Winning gives: " + w.GiftText, "fe-body", entry, id + "-gift");
            var buttons = MenuUi.Box("menu-row", entry);
            string save = LongWinterProgress.SaveOf(id);
            if (save != null) buttons.Add(FrontendUi.Button(id + "-ride", "Ride on", () => MatchLaunch.StartLoad(save), true));
            buttons.Add(FrontendUi.Button(id + "-fight", save != null ? "Start it over" : "Fight it", () => FightWinter(k), save == null));
            return entry;
        }

        string People(string id)
        {
            var r = RaceUnlocks.Find(MatchDefs(), id.Length > 0 ? id : "human");
            return r != null ? r.name : id;
        }

        /// <summary>Fights battle k of The Long Winter as a match.</summary>
        public void FightWinter(int k)
        {
            var b = LongWinterProgress.Setup(k);
            if (FightHook != null) { FightHook(b); return; }
            CampaignBattle.Start(b);
        }
    }
}
