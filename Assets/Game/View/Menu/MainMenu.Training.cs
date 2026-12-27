using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The tutorial's list of lessons: each can be played, played again or left out, in any order.
    public sealed partial class MainMenu
    {
        /// <summary>The list of the old game's lessons: no menu leads here; it goes with that game.</summary>
        public void ShowLessons()
        {
            Showing = Screen.Lessons;
            var card = OpenCenter("fe-sheet fe-load fe-lessons", "menu-lessons");
            FrontendArt.Trim(card);
            Head(card, "The tutorial", "One thing at a time. A few minutes each, in any order.");
            var list = MenuUi.Box("fe-load__list", card);
            var next = TrainingProgress.FirstOpen(defs);
            foreach (var m in TrainingProgress.Missions(defs))
            {
                string id = m.id;
                if (m.soon)
                {
                    var later = FrontendUi.Button("lesson-" + id, m.number + ".  " + m.concept + ": coming soon", () => { }, false, "menu-button--slot fe-slot");
                    later.SetEnabled(false);
                    list.Add(later);
                    continue;
                }
                bool done = TrainingProgress.Done(id);
                list.Add(FrontendUi.Button("lesson-" + id, m.number + ".  " + m.concept + (done ? ", done: play it again" : ""),
                    () => StartLesson(id), next != null && next.id == id, "menu-button--slot fe-slot"));
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("menu-lessons-back", "Back", ShowTitle, next == null));
            FrontendArt.Skin(card);
        }

        public void StartLesson(string id)
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var m = TrainingDefs.Find(defs, id);
            if (m == null || m.soon) return;
            Leave(() => MatchLaunch.StartMission(id), new LoadingScreen.Info
            {
                Heading = "Lesson " + m.number, Title = m.concept, Line = m.name, Objective = "Watch, do one thing, and see what it changes.",
                Tip = "You can leave a lesson at any time and pick it again from the list.",
            });
        }

        /// <summary>The title's Tutorial: the first match, and under it the advanced lessons, one for each people.</summary>
        public void ShowTutorials()
        {
            if (defs == null) return;
            Showing = Screen.Lessons;
            var card = OpenCenter("fe-sheet fe-campaign campaign-pick", "menu-tutorials");
            FrontendArt.Trim(card);
            Head(card, "Tutorial", "Every lesson is a real match, with a list of things to try.");
            var first = Lessons.Find(Lessons.First);
            var top = FrontendUi.Card("lesson-" + first.id, "fe-race sk-people ls-first", () => StartLesson(first));
            MenuUi.Text(first.name, "ls-name", top);
            MenuUi.Text(first.learn + (Lessons.Won(first.id) ? "  You have won it." : ""), "ls-text", top);
            card.Add(top);
            if (CampaignScreens.Factory != null)
            {
                var tour = FrontendUi.Card("lesson-campaign", "fe-race sk-people ls-first", () => { ShowCampaign(); (Campaign as CampaignScreen)?.ShowTourOnly(); });
                MenuUi.Text("The campaign", "ls-name", tour);
                MenuUi.Text("A guided tour of the campaign's map: nations, deals, battles, relics and the way to the Black Spire. You can leave it at any time.", "ls-text", tour);
                card.Add(tour);
            }
            MenuUi.Text("Advanced: one way to win for each people", "fe-key-label sk-raceline", card);
            var grid = MenuUi.Box("ls-grid", card);
            foreach (var l in Lessons.All)
            {
                if (l == first) continue;
                var lesson = l;
                var b = FrontendUi.Card("lesson-" + l.id, "fe-race sk-people ls-card", () => StartLesson(lesson));
                var head = MenuUi.Box("ls-head", b);
                var emblem = new StyleEmblem("sk-faction__emblem");
                emblem.Set(FactionCards.Find(defs, l.race, l.faction));
                head.Add(emblem);
                var names = MenuUi.Box("sk-faction__names", head);
                MenuUi.Text(l.name, "ls-name", names);
                MenuUi.Text(RaceUnlocks.Name(l.race) + ", " + FactionName(l.faction) + (Lessons.Won(l.id) ? "  (won)" : ""), "ls-who", names);
                MenuUi.Text(l.idea, "ls-idea", b);
                MenuUi.Text(l.learn, "ls-text", b);
                MenuUi.Text("What beats it: " + l.weak, "ls-weak", b);
                foreach (var e in b.Query<VisualElement>().ToList()) if (e != b) e.pickingMode = PickingMode.Ignore;
                grid.Add(b);
            }
            var foot = MenuUi.Box("menu-row menu-row--end campaign-own__foot", card);
            foot.Add(FrontendUi.Button("menu-lessons-back", "Back", ShowTitle, false));
            FrontendArt.Skin(card);
        }

        /// <summary>The first match straight away (the offer before the first Skirmish).</summary>
        public void StartGuided() { StartLesson(Lessons.Find(Lessons.First)); }

        void StartLesson(Lesson l)
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            const int seed = 1;
            bool first = l.id == Lessons.First;
            var info = LoadingScreen.ForMatch(this, MapLayout.Badlands, seed, "", "", l.idea);
            info.Heading = first ? "Tutorial" : "Advanced lesson";
            info.Title = l.name;
            info.Objective = l.learn;
            Leave(() => MatchLaunch.StartLesson(l, seed), info);
        }

        /// <summary>The testing map: pick a people, one of its factions and a map (<see cref="TestMatch"/>); the enemy does nothing there.</summary>
        public void ShowTesting()
        {
            if (defs == null) return;
            Showing = Screen.Testing;
            TestMatch.Load(defs);
            var card = OpenCenter("fe-sheet fe-campaign campaign-pick", "menu-testing-card");
            FrontendArt.Trim(card);
            Head(card, "Testing map", "A skirmish by the same rules, but the enemy does nothing.");
            MenuUi.Text("Your people", "fe-key-label", card);
            var people = MenuUi.Box("fe-rivals sk-rivals", card, "testing-people");
            foreach (var r in defs.races.races) people.Add(PeopleChip("testing-race-" + r.id, r, r.id == TestMatch.Race, () => { TestMatch.PickRace(defs, r.id); ShowTesting(); }));
            MenuUi.Text("Your faction", "fe-key-label sk-raceline", card);
            var factions = MenuUi.Box("sk-posters", card, "testing-factions");
            foreach (var b in FactionCards.Of(defs, TestMatch.Race)) factions.Add(FactionCards.Card("testing-faction-" + b.id, defs, b, b.id == TestMatch.Faction, () => { TestMatch.Faction = b.id; ShowTesting(); }));
            MenuUi.Text("The map", "fe-key-label sk-raceline", card);
            var maps = MenuUi.Box("fe-rivals sk-rivals", card, "testing-maps");
            foreach (var l in Layouts())
            {
                var chip = FrontendUi.Card("testing-map-" + l, "fe-rival", () => { TestMatch.Map = l; ShowTesting(); });
                chip.EnableInClassList("fe-rival--on", l == TestMatch.Map);
                MenuUi.Text(TitleOf(l), "fe-rival__name", chip);
                maps.Add(chip);
            }
            MenuUi.Text("The rules", "fe-key-label sk-raceline", card);
            var rules = MenuUi.Box("fe-rivals sk-rivals", card, "testing-rules");
            foreach (bool helpers in new[] { false, true })
            {
                var chip = FrontendUi.Card(helpers ? "testing-rules-helpers" : "testing-rules-real", "fe-rival", () => { TestMatch.Helpers = helpers; ShowTesting(); });
                chip.EnableInClassList("fe-rival--on", helpers == TestMatch.Helpers);
                MenuUi.Text(helpers ? "Endless resources, fast building, everything open" : "Same as a skirmish", "fe-rival__name", chip);
                rules.Add(chip);
            }
            var foot = MenuUi.Box("menu-row menu-row--end campaign-own__foot", card);
            foot.Add(FrontendUi.Button("testing-back", "Back", ShowTitle, false));
            foot.Add(FrontendUi.Button("testing-start", "Start", StartTesting, true));
            FrontendArt.Skin(card);
        }

        void StartTesting()
        {
            var info = LoadingScreen.ForMatch(this, TestMatch.Map, TestMatch.Seed, "", "", "You play " + FactionName(TestMatch.Faction) + ". The enemy does nothing here.");
            info.Heading = "Testing map";
            info.Objective = "Try things out in peace. F8 changes the people, faction or map.";
            Leave(TestMatch.Start, info);
        }
    }
}
