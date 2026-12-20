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
            bool house = b != null && b.Def == SupportSystem.HouseDef(d);
            var well = b != null ? WellSystem.Of(s, d, b.Def) : null;
            bool show = b != null && (SupportSystem.IsSupport(d, b.Def) || house || well != null);
            section.EnableInClassList("hidden", !show);
            if (!show || s.Tick < shownTick + 5 && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            var def = d.buildings[b.Def];
            if (house)
            {
                // Meeting House round: its boons, and what each does now.
                int max = d.tech != null ? d.tech.maxLevel : 3;
                var picks = SupportSystem.Picks(s, b.Owner);
                focus.text = picks.Count + " of " + max + " boons picked";
                perk.text = HouseText(s, d, b);
                return;
            }
            if (well != null)
            {
                int level = TownTech.Level(s, b);
                bool idle = def.workers > 0 && b.Workers < 1;
                focus.text = !b.Complete ? "Not built yet" : idle ? "Idle: needs a worker" : b.Cooldown > 0 ? "Ready in " + (b.Cooldown + 9) / 10 + " s" : "Ready for the next hero";
                perk.text = "A hero who needs it walks up and gets " + WellSystem.Describe(well, level)
                    + (d.tech != null && level < d.tech.maxLevel ? "\nLevel " + (level + 1) + ": " + WellSystem.Describe(well, level + 1) : "");
                return;
            }
            focus.text = def.focus + " focus";
            perk.text = Text(s, d, b);
        }

        /// <summary>The Meeting House's lines: each taken boon and what it does now, or what to do next.</summary>
        public static string HouseText(MatchState s, GameDefs d, Building b)
        {
            if (!b.Complete) return "Works once built and staffed; then pick its first boon.";
            var lines = new System.Collections.Generic.List<string>();
            foreach (int k in SupportSystem.Picks(s, b.Owner))
            {
                int level = SupportSystem.BoonLevel(s, d, b.Owner, k);
                var info = SupportSystem.BoonInfo(d, k);
                lines.Add(level > 0 ? info.name + ": " + BoonActions.Effect(d, k, level, SupportSystem.Depth(s, d, b.Owner, SupportSystem.Ids[k]))
                    : info.name + ": off");
            }
            if (SupportSystem.Unspent(s, d, b.Owner) > 0) lines.Add("A boon pick is open: choose one above.");
            else if (lines.Count == 0) lines.Add("No boons yet.");
            if (b.Workers < 1) lines.Add("Idle: needs a worker.");
            return string.Join("\n", lines);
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
                case SupportSystem.Telegraph: return (s.Support.OpenCalls ? "Quicker team calls" : "Unlocks team calls") + "; shows the Thunderbird's timer";
                case SupportSystem.Bank:
                    return "Heroes' purses earn " + Perk(r.bankPurseInterestPercent) + "% a minute for the Hero Shop; "
                        + Perk(r.bankCampPurse) + " gold per camp to heroes in the jungle" + bonus;
                default: return "";
            }
        }
    }
}
