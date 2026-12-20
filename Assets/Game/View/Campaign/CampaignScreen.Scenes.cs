using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The spoken scenes over the map: which moment plays which scene, one after another, each once a campaign.
    // They start by themselves unless Cinematics is Off; the journal can play any of them again.
    public sealed partial class CampaignScreen
    {
        readonly Queue<string> sceneQueue = new Queue<string>();
        readonly HashSet<string> scenesShown = new HashSet<string>();
        CampaignScenePlayer scenePlayer;
        int oldEvents; // events already in the list when the map opened: their scenes were played before

        /// <summary>The scene playing now, or null.</summary>
        public string ScenePlaying { get { return scenePlayer != null ? scenePlayer.SceneId : null; } }
        public CampaignScenePlayer ScenePlayer { get { return scenePlayer; } }

        string Nation { get { return defs.Factions[game.Player].Id; } }

        // A story moment came up: its scene plays over whatever card waits beneath it.
        void Scene(string id)
        {
            if (!CampaignSceneScript.Load().Has(id) || !scenesShown.Add(id) || !Cine.CineSettings.Auto) return;
            sceneQueue.Enqueue(id);
            if (scenePlayer == null) NextScene();
        }

        /// <summary>Plays a scene now, whatever the Cinematics setting says (the journal's Watch buttons).</summary>
        public bool WatchScene(string id)
        {
            if (game == null || root == null || scenePlayer != null || !CampaignSceneScript.Load().Has(id)) return false;
            sceneQueue.Enqueue(id);
            NextScene();
            return scenePlayer != null;
        }

        void NextScene()
        {
            if (scenePlayer != null) { scenePlayer.Close(); scenePlayer = null; }
            if (game == null || root == null || sceneQueue.Count == 0) { sceneQueue.Clear(); return; }
            var script = CampaignSceneScript.Load();
            string id = sceneQueue.Dequeue();
            scenePlayer = new CampaignScenePlayer(script.Scenes[id], script.Lines(id, Nation), NextScene);
            root.Add(scenePlayer);
        }

        void StopScenes()
        {
            sceneQueue.Clear();
            scenesShown.Clear();
            if (scenePlayer != null) { scenePlayer.Close(); scenePlayer = null; }
        }

        void SceneFor(CampaignEvent e, int index)
        {
            if (index < oldEvents || e.Kind != EventKind.Unity || e.Faction < 0 || e.Faction >= defs.Factions.Count) return;
            if (e.Amount == (int)UnityState.Sworn) Scene("sworn." + defs.Factions[e.Faction].Id);
            else if (e.Amount == (int)UnityState.Taken) Scene("taken." + defs.Factions[e.Faction].Id);
        }

        void SceneFor(Card which)
        {
            if (which == Card.Discovery && discoveryQueue.Count > 0) Scene("find." + defs.Territories[discoveryQueue.Peek()].Id);
            else if (which == Card.Story && storyQueue.Count > 0) Scene("story." + BeatKey(storyQueue.Peek()));
            else if (which == Card.Battle && game.State.Pending != null && game.State.Pending.Final) Scene("final");
            else if (which == Card.End && game.Story) Scene("end." + EndingKey(game.Ending));
        }

        // A small Watch button on a journal entry that has a scene.
        void WatchButton(VisualElement entry, string id)
        {
            if (!CampaignSceneScript.Load().Has(id)) return;
            var row = MenuUi.Box("menu-row campaign-leader__buttons", entry);
            row.Add(FrontendUi.Button("campaign-watch-" + id.Replace('.', '-'), "Watch the scene", () => WatchScene(id), false));
        }
    }
}
