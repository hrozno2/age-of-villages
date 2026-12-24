using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The campaign's recordings: which moment finds which audiolog (each once while the map is open), and the journal's
    // buttons that play them again. The cards over the map tell the same moments in writing, so nothing waits for a voice.
    public sealed partial class CampaignScreen
    {
        readonly HashSet<string> logsFound = new HashSet<string>();
        int oldEvents; // events already in the list when the map opened: their recordings were found before

        void FindLog(string id) { if (lesson == null && logsFound.Add(id)) AudiologPlayer.Ensure().Find(id); }

        void LogFor(CampaignEvent e, int index)
        {
            if (index < oldEvents || e.Kind != EventKind.Unity || e.Faction < 0 || e.Faction >= defs.Factions.Count) return;
            if (e.Amount == (int)UnityState.Sworn) FindLog("sworn." + defs.Factions[e.Faction].Id);
            else if (e.Amount == (int)UnityState.Taken) FindLog("taken." + defs.Factions[e.Faction].Id);
        }

        void LogFor(Card which)
        {
            if (which == Card.Discovery && discoveryQueue.Count > 0) FindLog("find." + defs.Territories[discoveryQueue.Peek()].Id);
            else if (which == Card.Story && storyQueue.Count > 0) FindLog("story." + BeatKey(storyQueue.Peek()));
            else if (which == Card.Battle && game.State.Pending != null && game.State.Pending.Final) FindLog("final");
            else if (which == Card.End && game.Story) FindLog("end." + EndingKey(game.Ending));
        }

        // A small button on a journal entry that has a recording: to hear it, or to read it while it has no voice.
        void ListenButton(VisualElement entry, string id)
        {
            var logs = Audiologs.Load();
            var log = logs.Get(id);
            if (log == null) return;
            var row = MenuUi.Box("menu-row campaign-leader__buttons", entry);
            row.Add(FrontendUi.Button("campaign-listen-" + id.Replace('.', '-'), logs.HasVoice(log) ? "Play the recording" : "Read the recording", () => AudiologPlayer.Ensure().Play(id), false));
        }
    }
}
