using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Glue round: the hint line's moments, Badlands only. One line at a time, shown for hud.playHintShowSeconds, each
    /// kind with its own cooldown and a quiet gap after every line: the enemy called Group up or the Thunderbird; the
    /// Thunderbird is up (or rises soon) and enough of your heroes are fit to take it (the bot's own test,
    /// support.botBossHeroes at 60% health); no team call made by hud.callReminderMinute while fights are lost (once a
    /// match); the town's focus is not the comp's best. It reads the state and never changes it; the HUD keeps one and
    /// feeds it each refresh. Plain ASCII.
    /// </summary>
    public sealed class PlayHints
    {
        public const int EnemyCall = 0, Boss = 1, Reminder = 2, Focus = 3, Kinds = 4;
        /// <summary>The call buttons the line is about, as bits: 1 Push here, 2 Fall back, 4 Take the boss.</summary>
        public const int PushBit = 1, BackBit = 2, BossBit = 4;
        public const string Buttons = "buttons by the minimap";
        /// <summary>The hint line holds one line of about this many characters at 1366 wide.</summary>
        public const int MaxChars = 90;

        /// <summary>Player-facing lane names, by lane index (the view's lane words read these too).</summary>
        public static readonly string[] LaneNames = { "North trail", "Main street", "South trail" };

        readonly int[] ready = new int[Kinds];
        int until = -1, quietUntil, lastTick = -1, theirCalls = -1, theirCallTick = int.MinValue, theirCallKind, theirCallLane;
        MatchState seen;

        /// <summary>The line showing now ("" for none), its kind (-1 for none) and the call buttons it points at.</summary>
        public string Line { get; private set; } = "";
        public int Kind { get; private set; } = -1;
        public int Nudge { get; private set; }

        /// <summary>While true no new line starts (the tutorial's own steps are showing).</summary>
        public bool Paused;

        public void Reset()
        {
            Array.Clear(ready, 0, ready.Length);
            until = -1; quietUntil = 0; lastTick = -1; theirCalls = -1; theirCallTick = int.MinValue;
            seen = null;
            Clear();
        }

        void Clear() { Line = ""; Kind = -1; Nudge = 0; }

        /// <summary>Advances to the state's tick and returns the line to show now.</summary>
        public string Update(MatchState s, GameDefs d, int player)
        {
            if (s != seen || s.Tick < lastTick) { Reset(); seen = s; }
            lastTick = s.Tick;
            if (s.Map == null || s.Map.Layout != MapLayout.Badlands || player < 0 || player > 1 || s.Players.Length != 2) { Clear(); return Line; }
            WatchTheirCalls(s, player);
            if (Kind >= 0 && s.Tick < until) return Line;
            if (Kind >= 0) { Clear(); quietUntil = s.Tick + Seconds(d, d.hud != null ? d.hud.playHintGapSeconds : 0, 10); }
            if (Paused || s.Tick < quietUntil) return Line;
            for (int k = 0; k < Kinds; k++)
            {
                if (s.Tick < ready[k]) continue;
                string text = Text(s, d, player, k, out int nudge);
                if (string.IsNullOrEmpty(text)) continue;
                Line = text; Kind = k; Nudge = nudge;
                until = s.Tick + Seconds(d, d.hud != null ? d.hud.playHintShowSeconds : 0, 15);
                ready[k] = k == Reminder ? int.MaxValue : s.Tick + Cooldown(d, k);
                break;
            }
            return Line;
        }

        /// <summary>The first line that fits the hint line, else the last (shortest).</summary>
        static string Fit(params string[] lines)
        {
            foreach (var l in lines) if (l.Length <= MaxChars) return l;
            return lines[lines.Length - 1];
        }

        static int Seconds(GameDefs d, int seconds, int fallback) { return (seconds > 0 ? seconds : fallback) * 10; }

        static int Cooldown(GameDefs d, int kind)
        {
            var h = d.hud;
            switch (kind)
            {
                case EnemyCall: return Seconds(d, h != null ? h.enemyCallHintCooldownSeconds : 0, 45);
                case Boss: return Seconds(d, h != null ? h.bossHintCooldownSeconds : 0, 120);
                default: return Seconds(d, h != null ? h.focusHintCooldownSeconds : 0, 180);
            }
        }

        // Notes each new call the enemy makes (its count goes up), with its kind and lane.
        void WatchTheirCalls(MatchState s, int player)
        {
            var them = SupportSystem.Side(s, Sides.Rival(s, player));
            if (them == null) return;
            if (theirCalls >= 0 && them.CallsIssued > theirCalls && them.Call > 0)
            {
                theirCallTick = s.Tick;
                theirCallKind = them.Call - 1;
                theirCallLane = them.CallLane;
            }
            theirCalls = them.CallsIssued;
        }

        string Text(MatchState s, GameDefs d, int player, int kind, out int nudge)
        {
            nudge = 0;
            switch (kind)
            {
                case EnemyCall: return TheirCall(s, d, player, ref nudge);
                case Boss: return BossUp(s, d, player, ref nudge);
                case Reminder: return NoCalls(s, d, player, ref nudge);
                default: return OffFocus(s, d, player);
            }
        }

        static bool CanCall(MatchState s, GameDefs d, int player) { return SupportSystem.Has(s, d, player, SupportSystem.Telegraph); }

        /// <summary>"the Telegraph Desk boon at the Meeting House" (or the old Telegraph Office where there is no house).</summary>
        static string Telegraph(MatchState s, GameDefs d)
        {
            int k = Array.IndexOf(SupportSystem.Ids, SupportSystem.Telegraph);
            if (SupportSystem.HouseOn(s, d))
            {
                var boon = SupportSystem.BoonInfo(d, k);
                return "the " + (boon != null && !string.IsNullOrEmpty(boon.name) ? boon.name : "Telegraph") + " boon (Meeting House)";
            }
            int def = DefIndex.Building(d, SupportSystem.Telegraph);
            return "a staffed " + (def >= 0 ? d.buildings[def].name : "Telegraph Office");
        }

        string TheirCall(MatchState s, GameDefs d, int player, ref int nudge)
        {
            int window = Seconds(d, d.hud != null ? d.hud.enemyCallHintSeconds : 0, 10);
            if (theirCallTick == int.MinValue || s.Tick - theirCallTick > window) return "";
            string what;
            if (theirCallKind == (int)TeamCallKind.GroupUp)
            {
                string lane = theirCallLane >= 0 && theirCallLane < LaneNames.Length && theirCallLane < s.Map.Lanes.Length ? LaneNames[theirCallLane] : "a lane";
                what = "They are grouping on the " + lane;
                nudge = PushBit | BackBit;
                if (CanCall(s, d, player)) return Fit(what + ": call Push here or Fall back (" + Buttons + ")", what + ": call Push here or Fall back");
            }
            else if (theirCallKind == (int)TeamCallKind.Thunderbird)
            {
                what = "They go for the Thunderbird";
                nudge = BossBit | BackBit;
                if (CanCall(s, d, player)) return Fit(what + ": call Take the boss or Fall back (" + Buttons + ")", what + ": call Take the boss or Fall back");
            }
            else return "";
            return Fit(what + ": calls need " + Telegraph(s, d), what + ": take " + Telegraph(s, d));
        }

        string BossUp(MatchState s, GameDefs d, int player, ref int nudge)
        {
            if (TeamCalls.Running(s, player, out var running) && running == TeamCallKind.Thunderbird) return "";
            var camps = s.Lane != null ? s.Lane.Camps : null;
            int camp = -1;
            if (camps != null && d.lane != null && d.lane.campKinds != null)
                for (int c = 0; c < camps.Length; c++)
                    if (camps[c].Kind >= 0 && camps[c].Kind < d.lane.campKinds.Count && d.lane.campKinds[camps[c].Kind].boss) { camp = c; break; }
            if (camp < 0) return "";
            bool up = camps[camp].Up;
            int soon = Seconds(d, d.hud != null ? d.hud.bossHintSoonSeconds : 0, 30);
            if (!up && camps[camp].RespawnTicks > soon) return "";
            var r = SupportSystem.Rules(d);
            int need = r.botBossHeroes > 0 ? r.botBossHeroes : 4, fit = 0, first = Teams.First(s, player);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var u = HeroSystem.HeroUnit(s, s.Heroes[first + slot]);
                if (u != null && (long)u.Hp * 100 >= (long)u.MaxHp * 60) fit++;
            }
            if (fit < need) return "";
            nudge = BossBit;
            string what = up ? "The Thunderbird is up" : "The Thunderbird rises soon";
            if (!CanCall(s, d, player)) return Fit(what + ": take " + Telegraph(s, d) + " to call your heroes", what + ": take " + Telegraph(s, d));
            if (up && TeamCalls.Check(s, d, player, TeamCallKind.Thunderbird, 0) == CallResult.Cooldown) return "";
            return up
                ? Fit(what + " and your heroes are fit: call Take the boss (" + Buttons + ")", what + ": call Take the boss (" + Buttons + ")")
                : Fit(what + ": get ready to call Take the boss (" + Buttons + ")", what + ": get ready to call Take the boss");
        }

        static string NoCalls(MatchState s, GameDefs d, int player, ref int nudge)
        {
            int minute = d.hud != null && d.hud.callReminderMinute > 0 ? d.hud.callReminderMinute : 8;
            if (s.Tick < minute * 600) return "";
            var mine = SupportSystem.Side(s, player);
            if (mine == null || mine.CallsIssued > 0) return "";
            int ours = 0, theirs = 0;
            foreach (var h in s.Heroes) { if (h.Owner == player) ours += KillCredit.Deaths(s, h); else theirs += KillCredit.Deaths(s, h); }
            int behind = d.hud != null && d.hud.callReminderDeathsBehind > 0 ? d.hud.callReminderDeathsBehind : 3;
            bool losing = ours - theirs >= behind || (s.Lane != null && player < s.Lane.BossKills.Length && s.Lane.BossKills[Sides.Rival(s, player)] > 0);
            if (!losing) return "";
            nudge = PushBit | BackBit | BossBit;
            if (!CanCall(s, d, player)) return Fit("Your heroes group up only when called: take " + Telegraph(s, d), "Heroes group up only when called: take " + Telegraph(s, d));
            return Fit("No team calls yet: your heroes group up only when you call (" + Buttons + ")", "No team calls yet: your heroes group up only when you call");
        }

        static string OffFocus(MatchState s, GameDefs d, int player)
        {
            int minute = d.hud != null && d.hud.focusHintMinute > 0 ? d.hud.focusHintMinute : 6;
            if (s.Tick < minute * 600) return "";
            var comp = TeamComps.CompOf(s, d, player);
            var focus = TeamComps.FocusOf(s, d, player);
            if (comp == null || focus == null || string.IsNullOrEmpty(comp.best) || focus.id == comp.best) return "";
            int best = TeamComps.FocusIndex(d, comp.best);
            if (best < 0) return "";
            var bf = d.comps.focuses[best];
            string want = comp.name + " want a " + bf.name + " town";
            string yours = focus.id == comp.worst ? ", yours is " + focus.name + " (their worst)" : ", yours is " + focus.name;
            for (int k = 0; k < bf.parts.Count; k++)
                if (!TeamComps.PartMet(s, d, player, best, k) && !string.IsNullOrEmpty(bf.parts[k].text))
                {
                    string next = ". Next: " + bf.parts[k].text;
                    return Fit(want + yours + next + " (Town plan, P)", want + yours + next, want + next + " (Town plan, P)", want + next);
                }
            return want + yours;
        }
    }
}
