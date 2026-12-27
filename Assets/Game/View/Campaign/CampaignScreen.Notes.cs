using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The race's own three things, which the training leaves out: the first time the story brings in the Dread, the
    // oaths and the Banner, Quill says one line about it with a light on the place, once for this player.
    public sealed partial class CampaignScreen
    {
        const float NoteSeconds = 9f;

        VisualElement noteLayer, noteGlow;
        string noteTarget;
        float noteLeft, noteMarked;

        /// <summary>The line on screen about something new in the story, or empty (tests read it).</summary>
        public string StoryNote { get; private set; } = "";

        // After the story's own cards are read: the next thing not yet pointed out, one at a time.
        void StoryNotes()
        {
            if (lesson != null || game == null || !game.Story || !game.ElderEntered || CardShown != Card.None || noteLayer != null) return;
            if (Note("dread", "campaign-dread-row", "The Dread climbs every turn. The higher it stands, the harder the Pact fights.")) return;
            if (Note("oaths", "campaign-banner", "Leaders will swear an oath now. Here is each one's price.")) return;
            if (game.BannerFlying) Note("banner", "campaign-banner-state", "All under one Banner. Now the Black Spire can be taken.");
            else if (game.LastMarch) Note("march", "campaign-dread-row", "The Dread is full. The road to the Black Spire lies open to you.");
        }

        bool Note(string id, string target, string line)
        {
            string key = "story." + id;
            if (TrainingProgress.Done(key) || root.Q(target) == null) return false;
            TrainingProgress.SetDone(key);
            StoryNote = line;
            noteTarget = target;
            noteLeft = NoteSeconds; noteMarked = 0f;
            noteLayer = MenuUi.Box("training-layer", root, "campaign-note");
            noteLayer.pickingMode = PickingMode.Ignore;
            noteGlow = MenuUi.Box("training-glow", noteLayer, "campaign-note-glow");
            noteGlow.pickingMode = PickingMode.Ignore;
            var card = MenuUi.Box("training-card training-card--campaign", noteLayer, "campaign-note-card");
            Wood.Nail(card);
            MenuUi.Text(Quill, "training-card__speaker", card);
            MenuUi.Text(line, "training-card__line", card, "campaign-note-line");
            card.Add(MenuUi.Button("campaign-note-go", "Go on", EndNote, false, "menu-button--small"));
            noteLayer.schedule.Execute(NoteTick).Every(33);
            return true;
        }

        void NoteTick()
        {
            if (noteLayer == null) return;
            noteLeft -= 0.033f; noteMarked += 0.033f;
            var e = root.Q(noteTarget);
            if (noteLeft <= 0f || e == null || CardShown != Card.None) { EndNote(); return; }
            var tl = noteLayer.WorldToLocal(e.worldBound.min);
            var br = noteLayer.WorldToLocal(e.worldBound.max);
            float pad = 4f + 26f * Mathf.Exp(-noteMarked * 5f) + 1.5f * Mathf.Sin(Time.unscaledTime * 4f);
            noteGlow.style.left = tl.x - pad; noteGlow.style.top = tl.y - pad;
            noteGlow.style.width = br.x - tl.x + 2f * pad; noteGlow.style.height = br.y - tl.y + 2f * pad;
        }

        void EndNote()
        {
            if (noteLayer != null) noteLayer.RemoveFromHierarchy();
            noteLayer = null;
            StoryNote = "";
            StoryNotes();
        }
    }
}
