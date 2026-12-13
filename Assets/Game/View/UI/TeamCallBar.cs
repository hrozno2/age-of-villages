using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Support round: the team calls, a small row of buttons at the top right (Group up on the selected hero's lane,
    /// Back off, Take the Thunderbird), each with its cooldown; under it the Thunderbird's timer once the town has a
    /// Telegraph Office. Shown on maps with a team of heroes.
    /// </summary>
    public sealed class TeamCallBar : IHudPart
    {
        const string PanelName = "team-calls";
        static readonly string[] Titles = { "Group up", "Back off", "Thunderbird" };

        MatchRunner runner;
        HeroPanel heroPanel;
        VisualElement panel;
        readonly Button[] buttons = new Button[TeamCalls.Kinds];
        readonly Label[] timers = new Label[TeamCalls.Kinds];
        Label status;
        int shownTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            var old = root.Q(PanelName);
            if (old != null) old.RemoveFromHierarchy();
            panel = new VisualElement { name = PanelName };
            panel.AddToClassList("team-calls");
            panel.AddToClassList("panel-wood");
            var caption = new Label("TEAM CALLS");
            caption.AddToClassList("caption");
            panel.Add(caption);
            var row = new VisualElement();
            row.AddToClassList("team-calls__row");
            for (int k = 0; k < TeamCalls.Kinds; k++)
            {
                var kind = (TeamCallKind)k;
                var b = new Button(() => Call(kind)) { name = "team-call-" + k, focusable = false, text = "" };
                b.ClearClassList();
                b.AddToClassList("team-call");
                var title = new Label(Titles[k]) { pickingMode = PickingMode.Ignore };
                title.AddToClassList("team-call__name");
                timers[k] = new Label { pickingMode = PickingMode.Ignore };
                timers[k].AddToClassList("team-call__timer");
                b.Add(title); b.Add(timers[k]);
                row.Add(b);
                buttons[k] = b;
            }
            panel.Add(row);
            status = new Label { name = "team-calls-status", pickingMode = PickingMode.Ignore };
            status.AddToClassList("team-calls__status");
            panel.Add(status);
            panel.AddToClassList("hidden");
            root.Add(panel);
            shownTick = int.MinValue;
        }

        int SelectedLane(MatchState s)
        {
            if (heroPanel == null) heroPanel = Object.FindAnyObjectByType<HeroPanel>();
            var h = Teams.At(s, runner.HumanPlayer, heroPanel != null ? heroPanel.Slot : 0);
            return h != null ? h.Lane : 0;
        }

        void Call(TeamCallKind kind)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            runner.Enqueue(new TeamCall { Player = runner.HumanPlayer, Call = kind, Lane = SelectedLane(m.State) });
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || panel == null) return;
            var s = m.State;
            var d = m.Defs;
            bool shown = s.TeamSize > 1 && s.Map.Lanes.Length > 1;
            panel.EnableInClassList("hidden", !shown);
            if (!shown || s.Tick == shownTick) return;
            shownTick = s.Tick;
            int player = runner.HumanPlayer;
            var side = SupportSystem.Side(s, player);
            if (side == null) return;
            bool running = TeamCalls.Running(s, player, out var now);
            int lane = SelectedLane(s);
            for (int k = 0; k < TeamCalls.Kinds; k++)
            {
                var kind = (TeamCallKind)k;
                var result = TeamCalls.Check(s, d, player, kind, lane);
                buttons[k].SetEnabled(result == CallResult.Ok);
                buttons[k].EnableInClassList("running", running && now == kind);
                int wait = System.Math.Max(side.Cooldown[k], side.Shared);
                timers[k].text = running && now == kind ? "now, " + Seconds(side.CallTicks)
                    : wait > 0 ? Seconds(wait)
                    : kind == TeamCallKind.GroupUp ? HeroNames.Lane(s.Map, lane, false)
                    : result == CallResult.NoBoss ? "no bird" : "ready";
            }
            if (SupportSystem.Active(s, d, player, SupportSystem.Telegraph) == null)
                status.text = "Needs a staffed Telegraph Office";
            else
            {
                int boss = TeamCalls.BossCamp(s, d);
                status.text = boss >= 0 ? "Thunderbird is up" : "Thunderbird in " + Seconds(BossWait(s, d));
                if (running) status.text += "  •  " + side.LastAnswered + " answered";
            }
        }

        // Ticks until the Thunderbird's camp is up again, or 0.
        static int BossWait(MatchState s, GameDefs d)
        {
            var camps = s.Lane.Camps;
            for (int c = 0; c < camps.Length; c++)
                if (d.lane.campKinds[camps[c].Kind].boss && !camps[c].Up) return camps[c].RespawnTicks;
            return 0;
        }

        static string Seconds(int ticks)
        {
            int sec = (ticks + 9) / 10;
            return sec >= 60 ? (sec / 60) + ":" + (sec % 60).ToString("00") : sec + "s";
        }
    }
}
