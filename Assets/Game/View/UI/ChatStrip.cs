using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The heroes' chat (morale round), in HUD v2: each new line from either team (the enemy's requests to its own
    /// town are left out) goes to the telegraph-tape feed as a hero-speech tape (<see cref="MatchEventKind.Chat"/>);
    /// the human team's morale and the Praise / Flame buttons for the whole team are a row under the roster tiles
    /// ("chat-strip" in "roster-mount"). Hidden when the match has no morale, and in the core game, which has none
    /// (owner: "cut morale altogether"); its heroes' lines still go to the feed.
    /// </summary>
    public sealed class ChatStrip : IHudPart
    {
        const string StripName = "chat-strip";

        MatchRunner runner;
        VisualElement strip;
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

            morale = new Label { name = "chat-morale", pickingMode = PickingMode.Ignore };
            morale.AddToClassList("caption");
            morale.AddToClassList("chat-strip__morale");
            strip.Add(morale);
            strip.Add(CheerButton("chat-praise", "Praise", true));
            strip.Add(CheerButton("chat-flame", "Flame", false));
            // Under the roster tiles (RosterStrip builds before this part, so this lands after its strip).
            var mount = root.Q("roster-mount") ?? root;
            mount.Add(strip);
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
            }) { name = name, text = text, focusable = false };
            b.AddToClassList("chat-strip__button");
            return b;
        }

        public void Refresh()
        {
            if (strip == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            strip.style.display = MoraleSystem.Moody(s) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!MoraleSystem.Active(s)) return;
            // A new match (or a rebuilt HUD) starts from the lines said so far: only new lines go to the feed.
            if (boundTo != m) { boundTo = m; shownCount = s.Morale.Chat.Count; shownMorale = int.MinValue; lastChat[0] = lastChat[1] = int.MinValue / 2; }

            int team = MoraleSystem.TeamMorale(s, runner.HumanPlayer);
            if (team != shownMorale)
            {
                shownMorale = team;
                morale.text = "Team morale " + (team > 0 ? "+" : "") + team;
                morale.EnableInClassList("chat-strip__morale--low", team < -20);
                morale.EnableInClassList("chat-strip__morale--high", team > 20);
            }

            var chat = s.Morale.Chat;
            if (shownCount > chat.Count) shownCount = chat.Count;
            var ev = MatchEvents.Current;
            for (; shownCount < chat.Count; shownCount++)
            {
                var e = chat[shownCount];
                if (e.Player != runner.HumanPlayer && (Stream.On(s) || TownBusiness(e.Event))) continue; // the core game: only your own talk
                // Fog of war: what they call to each other about the fight would tell where they are.
                if (FogOfWar.On && !HudArt.Friend(e.Player, runner.HumanPlayer) && !Urgent(e.Event)) continue;
                if (ev == null) continue;
                // Hero-first round: the hero cards carry the needs now, so chatter is cut to one line per side every
                // hud.chatGapSeconds; deaths, kills, towers, the boss and the player's own praise or flame always show.
                // Allied towns (the final battle) share one such line, deaths and kills too: three towns talk at once.
                bool ally = e.Player != runner.HumanPlayer && HudArt.Friend(e.Player, runner.HumanPlayer);
                if (ally || !(Urgent(e.Event) || (e.Player == runner.HumanPlayer && Request(e.Event))))
                {
                    int side = e.Player == runner.HumanPlayer ? 0 : ally ? 2 : 1;
                    int gap = (m.Defs.hud != null && m.Defs.hud.chatGapSeconds > 0 ? m.Defs.hud.chatGapSeconds : 40) * 10;
                    if (s.Tick < lastChat[side] + gap && s.Tick >= lastChat[side]) continue;
                    lastChat[side] = s.Tick;
                }
                var h = Teams.At(s, e.Player, e.Hero);
                ev.Post(new MatchEvent
                {
                    Kind = MatchEventKind.Chat, Side = e.Player, HeroDef = h != null ? h.Def : -1,
                    Text = MatchEvents.Whose(m.Defs, h != null ? h.Def : -1, e.Player, runner.HumanPlayer) + ": " + ScriptedChatVoice.Instance.Text(s, m.Defs, e),
                    Sub = Request(e.Event) ? "ask" : "",
                    Ask = e.Player == runner.HumanPlayer && Request(e.Event) && e.Event != ChatEvent.LaneCall,
                    AskTier = e.Event == ChatEvent.AskTier,
                    AskItem = e.Item, AskBuilding = e.Building, AskUnit = e.Unit,
                });
            }
        }

        readonly int[] lastChat = { int.MinValue / 2, int.MinValue / 2, int.MinValue / 2 };

        static bool Urgent(ChatEvent e)
        {
            return e == ChatEvent.Died || e == ChatEvent.MateDied || e == ChatEvent.Kill || e == ChatEvent.TowerTaken
                || e == ChatEvent.TowerLost || e == ChatEvent.BossTaken || e == ChatEvent.BossLost || e == ChatEvent.Praised
                || e == ChatEvent.Flamed;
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
