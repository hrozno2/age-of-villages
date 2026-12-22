using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    // The tutorial's list of lessons: each can be played, played again or left out, in any order.
    public sealed partial class MainMenu
    {
        /// <summary>The list of lessons (the title's Tutorial, and where a lesson goes back to).</summary>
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
            foot.Add(FrontendUi.Button("menu-lessons-back", "Back", () => { MenuSounds.Back(); ShowTitle(); }, next == null, null, true));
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

        /// <summary>The title's Tutorial: one ordinary core-game match on Badlands against the easiest town, with the deputy's tips.</summary>
        public void StartGuided()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            const int seed = 1;
            var info = LoadingScreen.ForMatch(this, MapLayout.Badlands, seed, "", "", "Against an easy town.  Saddling the posse...");
            info.Heading = "Tutorial";
            info.Objective = "Win a real match. The deputy explains one thing at a time, when it comes up; skip the tips whenever you like.";
            Leave(() => MatchLaunch.StartGuided(seed), info);
        }

        /// <summary>Starts the first lesson not done yet, or the first (the old lessons: off the menu, still playable from code).</summary>
        public void StartTutorial()
        {
            var m = TrainingProgress.FirstOpen(defs);
            var all = TrainingProgress.Missions(defs);
            if (m == null) foreach (var a in all) if (!a.soon) { m = a; break; }
            if (m != null) StartLesson(m.id);
        }
    }
}
