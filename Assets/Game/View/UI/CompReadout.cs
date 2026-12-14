using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The comp read-out at the top of the team column (Hud.uxml "comp-readout"). Comps and town focuses are not on
    /// this branch yet, so it shows one line, "YOUR TEAM · POSSE" and the roles of the five, and keeps the named slot
    /// "comp-slot" for the team-comps branch (comp name, peak, town-focus meter, Wants, the enemy comp). It shrinks to
    /// that one line anyway when the builder is collapsed or the Hero Shop is open.
    /// </summary>
    public sealed class CompReadout : IHudPart
    {
        MatchRunner runner;
        VisualElement box;
        Label line;
        Match boundTo;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            box = root.Q("comp-readout");
            var old = box.Q("comp-line");
            if (old != null) old.RemoveFromHierarchy();
            var head = HudArt.Box("comp-readout__head", null, "comp-line");
            box.Insert(0, head);
            HudArt.Text("YOUR TEAM · POSSE", "caption comp-readout__caption", head);
            line = HudArt.Text("", "comp-readout__roles", head, "comp-roles");
            if (box.Q("comp-slot") == null) HudArt.Box("comp-slot", box, "comp-slot");
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || box == null || boundTo == m) return;
            boundTo = m;
            var s = m.State;
            string roles = "";
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, runner.HumanPlayer, slot);
                if (h == null || m.Defs.heroes == null || h.Def < 0 || h.Def >= m.Defs.heroes.Count) continue;
                roles += (roles.Length > 0 ? " · " : "") + m.Defs.heroes[h.Def].role;
            }
            line.text = roles;
            box.EnableInClassList("hidden", s.TeamSize <= 1);
        }
    }
}
