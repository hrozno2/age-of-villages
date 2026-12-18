using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Slice 2: faction pick for the campaign. Four cards, one per roadmap faction (compact, saints, kin, dominion),
    /// names and blurbs from campaign-text.json. Picking one calls back with the faction id; Back returns to the
    /// campaign screen (which will then show the map).
    /// </summary>
    public sealed class CampaignFactionPick : ICampaignScreen
    {
        VisualElement card;
        Action back;

        /// <summary>Set by the campaign map view after a faction is picked. Null until then.</summary>
        public static string SelectedFaction;

        // The four roadmap faction ids in their fixed order.
        static readonly string[] FactionIds = { "compact", "saints", "kin", "dominion" };

        public void Show(VisualElement host, Action back)
        {
            this.back = back;
            SelectedFaction = null;

            card = MenuUi.Box("menu-card fe-sheet fe-leather fe-campaign", host, "campaign-faction-pick");
            FrontendArt.Trim(card);

            var head = MenuUi.Box("fe-head", card);
            var headWords = MenuUi.Box("fe-head__words", head);
            MenuUi.Text("CHOOSE YOUR FACTION", "fe-heading", headWords);

            var body = MenuUi.Box("fe-campaign__body", card);
            var grid = MenuUi.Box("campaign-faction-grid", body);

            // Load faction names and blurbs from campaign-text.json.
            var textAsset = Resources.Load<TextAsset>("campaign-text");
            var factionsData = new Dictionary<string, (string name, string blurb)>();
            if (textAsset != null)
            {
                try
                {
                    var root = JsonUtility.FromJson<CampaignTextRoot>(textAsset.text);
                    if (root.factions != null)
                    {
                        foreach (var kv in root.factions)
                            factionsData[kv.id] = (kv.name, kv.blurb);
                    }
                }
                catch (Exception e) { Debug.LogWarning("campaign-text.json: " + e.Message); }
            }

            foreach (var id in FactionIds)
            {
                var card = CreateFactionCard(id, factionsData.ContainsKey(id) ? factionsData[id].name : id,
                    factionsData.ContainsKey(id) ? factionsData[id].blurb : "");
                grid.Add(card);
            }

            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("faction-back", "Back", () => { MenuSounds.Back(); back(); }, false));

            FrontendArt.Skin(card);
        }

        VisualElement CreateFactionCard(string id, string name, string blurb)
        {
            var c = MenuUi.Box("campaign-faction-card", null, "faction-" + id);
            c.AddToClassList("fe-paper");

            // Faction emblem.
            var emblem = new FactionEmblem(id);
            emblem.style.width = 64f;
            emblem.style.height = 64f;
            emblem.style.marginBottom = 8f;
            c.Add(emblem);

            // Name.
            var nameBox = MenuUi.Box("campaign-faction-name", c);
            MenuUi.Text(name, "fe-heading fe-heading--small", nameBox, "faction-name");

            // Blurb.
            if (!string.IsNullOrEmpty(blurb))
            {
                var blurbLabel = MenuUi.Text(blurb, "fe-body fe-body--small", c, "faction-blurb");
                blurbLabel.style.maxWidth = 280f;
            }

            // Click handler.
            c.RegisterCallback<PointerDownEvent>(evt =>
            {
                MenuSounds.Press();
                SelectedFaction = id;
                back();
            });

            return c;
        }

        public void Hide() { if (card != null) card.RemoveFromHierarchy(); card = null; }

        /// <summary>Minimal JSON model for campaign-text.json factions section.</summary>
        [Serializable]
        sealed class CampaignTextRoot
        {
            public CampaignFactionText[] factions;
        }

        [Serializable]
        sealed class CampaignFactionText
        {
            public string id, name, blurb;
        }
    }
}
