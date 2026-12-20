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
            var card = OpenCenter("fe-sheet fe-leather fe-load fe-lessons", "menu-lessons");
            FrontendArt.Trim(card);
            Head(card, "THE TUTORIAL", "One thing at a time. A few minutes each, in any order.");
            var list = MenuUi.Box("fe-load__list", card);
            var next = TrainingProgress.FirstOpen(defs);
            foreach (var m in TrainingProgress.Missions(defs))
            {
                string id = m.id;
                bool done = TrainingProgress.Done(id);
                list.Add(FrontendUi.Button("lesson-" + id, m.number + ".  " + m.concept + (done ? "   -   done, play it again" : ""),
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
            if (m == null) return;
            Leave(() => MatchLaunch.StartMission(id), new LoadingScreen.Info
            {
                Heading = "LESSON " + m.number, Title = m.concept, Line = m.name, Objective = "Watch, do one thing, and see what it changes.",
                Tip = "You can leave a lesson at any time and pick it again from the list.",
            });
        }

        /// <summary>Starts the first lesson not done yet, or the first.</summary>
        public void StartTutorial()
        {
            var m = TrainingProgress.FirstOpen(defs);
            var all = TrainingProgress.Missions(defs);
            if (m == null && all.Count > 0) m = all[0];
            if (m != null) StartLesson(m.id);
        }
    }
}
