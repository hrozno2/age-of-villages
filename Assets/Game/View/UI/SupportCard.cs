using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Support round: on the info card of a support building, its focus and what it does for the heroes now (at its
    /// level, with the bonus from other buildings of its focus), or why it does nothing.
    /// </summary>
    public sealed class SupportCard : IHudPart
    {
        const string SectionName = "support-section";
        MatchRunner runner;
        PlacementController placement;
        VisualElement section;
        Label focus, perk;
        int shownTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var card = root.Q("info-card");
            if (card == null) return;
            var old = card.Q(SectionName); // HUD v2: inside the card's scrolling body
            if (old != null) old.RemoveFromHierarchy();
            section = new VisualElement { name = SectionName };
            section.AddToClassList("info-card__section");
            section.AddToClassList("hidden");
            focus = new Label { name = "support-focus" };
            focus.AddToClassList("caption");
            focus.AddToClassList("info-card__caption");
            perk = new Label { name = "support-perk" };
            perk.AddToClassList("support-perk");
            section.Add(focus); section.Add(perk);
            // Above the Buy section and the workers row, under the modifiers line.
            var mods = card.Q("info-modifiers");
            if (mods != null && mods.parent != null) mods.parent.Insert(mods.parent.IndexOf(mods) + 1, section);
            else card.Add(section);
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || section == null) return;
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            int id = placement != null ? placement.SelectedBuildingId : 0;
            var s = m.State;
            var d = m.Defs;
            Building b = null;
            if (id != 0) foreach (var x in s.Buildings) if (x.Id == id) { b = x; break; }
            bool show = b != null && SupportSystem.IsSupport(d, b.Def);
            section.EnableInClassList("hidden", !show);
            if (!show || s.Tick < shownTick + 5 && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            var def = d.buildings[b.Def];
            focus.text = def.focus.ToUpperInvariant() + " FOCUS";
            perk.text = Text(s, d, b);
        }

        /// <summary>One line: what the building does for the owner's heroes now.</summary>
        public static string Text(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            var r = SupportSystem.Rules(d);
            if (!b.Complete) return "Works once built and staffed.";
            if (b.Workers < 1) return "Idle: needs a worker.";
            int depth = SupportSystem.Depth(s, d, b.Owner, def.id);
            string bonus = depth > 100 ? " (+" + (depth - 100) + "% from its focus)" : "";
            int Perk(System.Collections.Generic.List<int> list) { return SupportSystem.Perk(s, d, b.Owner, def.id, list); }
            switch (def.id)
            {
                case SupportSystem.DocsOffice:
                    return "Dead heroes respawn " + Perk(r.docRespawnSpeedPercent) + "% faster; +" + Perk(r.docFieldRegenPercentPerMinute)
                        + "% hp/min in the field" + bonus;
                case SupportSystem.Chapel:
                    return "Heroes in town regain " + Perk(r.chapelGritPerMinute) + " grit/min, +" + Perk(r.chapelRegenPercent)
                        + "% grit regen everywhere; pool "
                        + SupportSystem.GritMax(s, d, s.Heroes[s.TeamSize * b.Owner]) / 1000 + bonus;
                case SupportSystem.TrainingYard:
                    return "Heroes behind the best gain " + Perk(r.trainingBehindXpPerMinute) + " xp/min, the rest "
                        + Perk(r.trainingAllXpPerMinute) + bonus;
                case SupportSystem.Stagecoach:
                    return "Heroes leave town " + Perk(r.stagecoachSpeedPercent) + "% faster for " + r.stagecoachGallopTicks / 10 + " s" + bonus;
                case SupportSystem.Telegraph: return "Unlocks team calls; shows the Thunderbird's timer";
                case SupportSystem.Bank:
                    return "Heroes' purses earn " + Perk(r.bankPurseInterestPercent) + "% a minute for the Hero Shop; "
                        + Perk(r.bankCampPurse) + " gold per camp to heroes in the jungle" + bonus;
                default: return "";
            }
        }
    }
}
