using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The score at the top centre (Hud.uxml "score-header"), in words: "Towers 7 : 7", the match clock, "Heroes beaten
    /// 1 : 0", yours first and in your colour; a hover on each explains it. The High noon line (<see cref="EndingClock"/>'s
    /// label), the great monster's timer and the old game's gold lead are read from here by the clock's hover card
    /// (<see cref="MatchScreen"/>). Heroes beaten are the other side's hero deaths seen by <see cref="MatchEvents"/>; the
    /// gold lead compares the purses heroes can still spend.
    /// </summary>
    public sealed class ScoreHeader : IHudPart
    {
        MatchRunner runner;
        VisualElement header;
        Label clock, boss, allyKills, enemyKills, allyTowers, enemyTowers, lead;
        int shownSeconds = -1, shownSpeed = 1, shownBoss = int.MinValue, shownLead = int.MinValue;
        int shownAk = -1, shownEk = -1, shownAt = -1, shownEt = -1;
        int leadTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            header = root.Q("score-header");
            header.Clear();
            header.UnregisterCallback<ClickEvent>(Statistics);
            header.RegisterCallback<ClickEvent>(Statistics);
            Pair("Towers", "towers", out allyTowers, out enemyTowers, () => Card("Towers",
                "Yours still standing: " + MatchEvents.Current.TowersStanding(runner.HumanPlayer), "Theirs still standing: " + MatchEvents.Current.TowersStanding(Them()),
                "Towers guard the trails to the Town Hall. Break theirs, keep yours."));
            var centre = HudArt.Box("score-centre", header, "score-centre");
            clock = HudArt.Text("0:00", "score-clock num", centre, "score-clock"); // "num": Theme.uss, numbers that matter
            var timers = HudArt.Box("score-timers", centre, "score-timers");
            var bossRow = HudArt.Box("score-boss", timers, "score-boss");
            boss = HudArt.Text("", "score-boss__time", bossRow, "score-boss-time");
            lead = HudArt.Text("", "score-note", timers, "score-lead");
            Pair("Heroes beaten", "kills", out allyKills, out enemyKills, () => Card("Heroes beaten",
                "Theirs you beat: " + MatchEvents.Current.Kills(runner.HumanPlayer), "Yours they beat: " + MatchEvents.Current.Kills(Them()),
                "A beaten hero comes back at home after a while. Hold " + GameKeys.Score.Name + " for every hero, click for the statistics."));
            shownSeconds = shownBoss = shownLead = leadTick = int.MinValue;
            shownAk = shownEk = shownAt = shownEt = -1;
        }

        // The mouse's way to the scoreboard's second page.
        static void Statistics(ClickEvent e) { if (AdvancedStats.Current != null) AdvancedStats.Current.SetOpen(!AdvancedStats.IsOpen); }

        int Them() { return Sides.Rival(runner.Match.State, runner.HumanPlayer); }

        // A word and two numbers, yours first.
        void Pair(string word, string id, out Label ally, out Label enemy, System.Func<CardInfo> card)
        {
            var box = HudArt.Box("score-pair", header, "score-" + id);
            box.pickingMode = PickingMode.Position;
            HudArt.Text(word, "score-pair__word", box);
            ally = HudArt.Text("0", "score-pair__value score-pair__value--ally", box, "score-" + id + "-ally");
            HudArt.Text(":", "score-pair__value", box);
            enemy = HudArt.Text("0", "score-pair__value score-pair__value--enemy", box, "score-" + id + "-enemy");
            HoverCard.Attach(box, () => MatchEvents.Current != null && runner.Match != null ? card() : null);
        }

        static CardInfo Card(string title, string ours, string theirs, string hint)
        {
            var c = PanelKit.Words(title, "stat-tower", ours, theirs);
            c.Hint = hint;
            return c;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || header == null) return;
            var s = m.State;
            int me = runner.HumanPlayer, them = Sides.Rival(s, me);
            int seconds = s.Tick / 10;
            int speed = runner.Speed;
            if (seconds != shownSeconds || speed != shownSpeed) { clock.text = HudArt.Clock(seconds) + (speed > 1 ? " " + speed + "x" : ""); shownSeconds = seconds; shownSpeed = speed; }

            var ev = MatchEvents.Current;
            if (ev != null)
            {
                Set(allyKills, ev.Kills(me), ref shownAk);
                Set(enemyKills, ev.Kills(them), ref shownEk);
                Set(allyTowers, ev.TowersStanding(me), ref shownAt);
                Set(enemyTowers, ev.TowersStanding(them), ref shownEt);
            }

            bool core = AgeOfVillages.Sim.Stream.On(s); // heroes carry no gold to compare
            // Loss-feedback round: only gold a hero can still spend counts (its slots are not full, its list not done).
            int mine = 0, theirs = 0;
            for (int i = 0; i < s.Heroes.Length && s.Tick != leadTick && !core; i++)
            {
                var h = s.Heroes[i];
                if (ShopSystem.NextWanted(s, m.Defs, h, false) < 0) continue;
                if (h.Owner != me && HudArt.Friend(h.Owner, me)) continue; // the final battle: your posse against the city's
                if (h.Owner == me) mine += h.Purse / 1000;
                else theirs += h.Purse / 1000;
            }
            int diff = s.Tick == leadTick ? shownLead : mine - theirs;
            leadTick = s.Tick;
            if (diff != shownLead)
            {
                lead.text = diff == 0 ? "even gold" : (diff > 0 ? "+" : "−") + Kilo(Mathf.Abs(diff)) + " gold";
                shownLead = diff;
            }

            int bossLeft = BossSeconds(m);
            if (bossLeft != shownBoss)
            {
                boss.parent.EnableInClassList("hidden", bossLeft == int.MinValue);
                boss.text = bossLeft == -1 ? "up" : HudArt.Clock(bossLeft);
                shownBoss = bossLeft;
            }
        }

        // The Thunderbird: seconds until it rises, -1 while it is up, int.MinValue on a map without it.
        static int BossSeconds(Match m)
        {
            var s = m.State;
            int camp = MatchEvents.BossCamp(s, m.Defs);
            if (camp < 0) return int.MinValue;
            var c = s.Lane.Camps[camp];
            return c.Up ? -1 : HudArt.Seconds(c.RespawnTicks);
        }

        static string Kilo(int gold)
        {
            return gold >= 1000 ? (gold / 1000f).ToString("0.0") + "k" : gold.ToString();
        }

        static void Set(Label l, int v, ref int shown)
        {
            if (v == shown) return;
            l.text = v.ToString();
            shown = v;
        }
    }
}
