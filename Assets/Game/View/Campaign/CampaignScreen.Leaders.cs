using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The leaders' faces, and what they think of the player, on the campaign's cards. The pictures lie in
    /// Resources/leaders by the ids of campaign-text.json's "leaders"; CampaignLeadersTest takes them again.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        /// <summary>A leader's picture in a brass frame; nothing where there is none.</summary>
        static void Face(string leader, VisualElement parent, string cls)
        {
            var picture = Resources.Load<Texture2D>("leaders/" + leader);
            if (picture == null) return;
            var face = MenuUi.Box(cls, parent, "campaign-face-" + leader);
            face.pickingMode = PickingMode.Ignore;
            face.style.backgroundImage = picture;
        }

        /// <summary>A row with a leader's face on the left; what is returned takes the words beside it.</summary>
        static VisualElement Beside(string leader, VisualElement parent)
        {
            var row = MenuUi.Box("campaign-speaker", parent);
            Face(leader, row, "campaign-face");
            return MenuUi.Box("campaign-speaker__words", row);
        }

        /// <summary>The nations under the Banner, face by face, before the last battle.</summary>
        static void Faces(List<string> leaders, VisualElement parent)
        {
            var row = MenuUi.Box("campaign-speaker", parent, "campaign-battle-faces");
            foreach (var id in leaders) Face(id, row, "campaign-face campaign-face--small");
        }

        /// <summary>What a leader says to the player's face: glad of a pact, bitter over a broken one, at war, or a greeting.</summary>
        string Says(int f)
        {
            var stance = game.StanceOf(game.Player, f);
            var memory = game.MemoryOf(f, game.Player);
            string kind = stance == Stance.Pact ? CampaignEvents.Pact : memory.Betrayals + memory.Broken > 0 ? CampaignEvents.Betray
                : stance == Stance.War ? CampaignEvents.War : CampaignEvents.Greet;
            // Another line each turn, and one that is no taller than the face beside it.
            string line = "";
            for (int k = 0; k < 8; k++)
            {
                line = text.Quote(defs.Factions[f].Id, kind, game.State.Turn + f * 3 + k);
                if (line.Length <= 80) break;
            }
            return line.Length > 0 ? "\"" + line + "\"" : "";
        }
    }
}
