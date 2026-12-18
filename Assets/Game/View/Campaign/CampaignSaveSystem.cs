using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using AgeOfVillages.Sim.Campaign;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 9: saving system.
    /// Writes game state on End Turn to Application.persistentDataPath.
    /// Offers Continue on the campaign start screen when save exists.
    /// Victory and defeat cards when game.Over.
    /// </summary>
    public static class CampaignSaveSystem
    {
        const string SaveDir = "Save";
        const string SaveFile = "campaign_save.json";

        static string SavePath =>
            Path.Combine(Application.persistentDataPath, SaveDir, SaveFile);

        public static bool HasSave => File.Exists(SavePath);

        public static void Save(CampaignGame game)
        {
            try
            {
                var dir = Path.GetDirectoryName(SavePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var text = game.Save();
                File.WriteAllText(SavePath, text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign save failed: " + e.Message);
            }
        }

        public static CampaignGame Load(CampaignDefs defs)
        {
            try
            {
                if (!File.Exists(SavePath)) return null;
                var text = File.ReadAllText(SavePath);
                return CampaignGame.Load(defs, text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign load failed: " + e.Message);
                return null;
            }
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Campaign delete save failed: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Victory card shown when game.Over and player won.
    /// </summary>
    public sealed class CampaignVictoryCard : VisualElement
    {
        readonly Action onPlayAgain;
        readonly VisualElement root;
        Label turnLabel;

        public CampaignVictoryCard(string factionName, int turn, Action onPlayAgain)
        {
            this.onPlayAgain = onPlayAgain;
            Build(factionName, turn);
        }

        void Build(string factionName, int turn)
        {
            root = this;
            root.AddToClassList("campaign-victory-card");
            root.style.display = DisplayStyle.Flex;

            var inner = new VisualElement { name = "victory-inner" };
            inner.AddToClassList("menu-card fe-sheet fe-leather fe-campaign");
            root.Add(inner);

            inner.Add(new Label("VICTORY") { name = "victory-title" });
            inner.Add(new Label(factionName + " has conquered the realm!"));

            turnLabel = MenuUi.Text("in " + turn + " turns", "fe-body", inner);

            var playAgainBtn = FrontendUi.Button("campaign-play-again", "Play again", () =>
            {
                MenuSounds.Press();
                onPlayAgain();
            }, false);
            inner.Add(playAgainBtn);

            FrontendArt.Skin(inner);
        }
    }

    /// <summary>
    /// Defeat card shown when game.Over and player lost.
    /// </summary>
    public sealed class CampaignDefeatCard : VisualElement
    {
        readonly Action onPlayAgain;
        readonly VisualElement root;
        Label turnLabel;

        public CampaignDefeatCard(int turn, Action onPlayAgain)
        {
            this.onPlayAgain = onPlayAgain;
            Build(turn);
        }

        void Build(int turn)
        {
            root = this;
            root.AddToClassList("campaign-defeat-card");
            root.style.display = DisplayStyle.Flex;

            var inner = new VisualElement { name = "defeat-inner" };
            inner.AddToClassList("menu-card fe-sheet fe-leather fe-campaign");
            root.Add(inner);

            inner.Add(new Label("DEFEAT") { name = "defeat-title" });
            inner.Add(new Label("Your faction has fallen."));

            turnLabel = MenuUi.Text("After " + turn + " turns", "fe-body", inner);

            var playAgainBtn = FrontendUi.Button("campaign-play-again-defeat", "Play again", () =>
            {
                MenuSounds.Press();
                onPlayAgain();
            }, false);
            inner.Add(playAgainBtn);

            FrontendArt.Skin(inner);
        }
    }
}
