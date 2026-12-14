using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The heroes' chat (morale round): the last few lines from both teams (the enemy's requests to its own town are
    /// left out), the human team's morale, and Praise / Flame buttons for the whole team. Top right, clear of the
    /// other panels; hidden when the match has no morale. The HUD redesign will take it over.
    /// </summary>
    public sealed class ChatStrip : IHudPart
    {
        const string StripName = "chat-strip";
        const int Shown = 7;

        MatchRunner runner;
        VisualElement strip, list;
        Label morale;
        Match boundTo;
        int shownCount = -1, shownMorale = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            var old = root.Q(StripName);
            if (old != null) old.RemoveFromHierarchy();
            strip = new VisualElement { name = StripName, pickingMode = PickingMode.Ignore };
            strip.AddToClassList("chat-strip");
            strip.AddToClassList("panel-wood");

            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("chat-strip__head");
            morale = new Label { name = "chat-morale", pickingMode = PickingMode.Ignore };
            morale.AddToClassList("caption");
            morale.AddToClassList("chat-strip__morale");
            head.Add(morale);
            head.Add(CheerButton("chat-praise", "Praise", true));
            head.Add(CheerButton("chat-flame", "Flame", false));
            strip.Add(head);

            list = new VisualElement { name = "chat-lines", pickingMode = PickingMode.Ignore };
            strip.Add(list);
            root.Add(strip);
            boundTo = null;
            shownCount = -1;
            shownMorale = int.MinValue;
            Refresh();
        }

        Button CheerButton(string name, string text, bool praise)
        {
            var b = new Button(() =>
            {
                if (runner != null && runner.Match != null)
                    runner.Enqueue(new Cheer { Player = runner.HumanPlayer, Hero = -1, Praise = praise });
            }) { name = name, text = text };
            b.AddToClassList("chat-strip__button");
            return b;
        }

        public void Refresh()
        {
            if (strip == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            bool on = MoraleSystem.Active(s);
            strip.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            if (boundTo != m) { boundTo = m; shownCount = -1; shownMorale = int.MinValue; }

            int team = MoraleSystem.TeamMorale(s, runner.HumanPlayer);
            if (team != shownMorale)
            {
                shownMorale = team;
                morale.text = "TEAM MORALE " + (team > 0 ? "+" : "") + team;
                morale.EnableInClassList("chat-strip__morale--low", team < -20);
                morale.EnableInClassList("chat-strip__morale--high", team > 20);
            }

            var chat = s.Morale.Chat;
            if (chat.Count == shownCount) return;
            shownCount = chat.Count;
            list.Clear();
            int added = 0;
            var lines = new ChatEntry[Shown];
            for (int i = chat.Count - 1; i >= 0 && added < Shown; i--)
            {
                var e = chat[i];
                if (e.Player != runner.HumanPlayer && TownBusiness(e.Event)) continue;
                lines[added++] = e;
            }
            for (int k = added - 1; k >= 0; k--)
            {
                var e = lines[k];
                var h = Teams.At(s, e.Player, e.Hero);
                var label = new Label(ScriptedChatVoice.HeroName(m.Defs, h) + ": " + ScriptedChatVoice.Instance.Text(s, m.Defs, e))
                    { pickingMode = PickingMode.Ignore };
                label.AddToClassList("chat-line");
                label.AddToClassList(e.Player == runner.HumanPlayer ? "chat-line--own" : "chat-line--enemy");
                if (Request(e.Event)) label.AddToClassList("chat-line--ask");
                list.Add(label);
            }
        }

        static bool Request(ChatEvent e)
        {
            return e == ChatEvent.AskItem || e == ChatEvent.AskBuilding || e == ChatEvent.AskTier || e == ChatEvent.AskBond
                || e == ChatEvent.LaneCall || e == ChatEvent.Complain;
        }

        // What a hero says to its own town; the other side's is not the player's business.
        static bool TownBusiness(ChatEvent e) { return Request(e) || e == ChatEvent.Thanks || e == ChatEvent.WentWithout; }
    }
}
