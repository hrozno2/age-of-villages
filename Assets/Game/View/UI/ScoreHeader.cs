using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The score header at the top centre (Hud.uxml "score-header"): your emblem, name and gold lead, towers standing
    /// and kills; the match clock with the High noon line (<see cref="EndingClock"/>'s label, mounted in
    /// "score-centre") and the Thunderbird timer under it; then the enemy's side mirrored. Kills are the other side's
    /// hero deaths seen by <see cref="MatchEvents"/>; the gold lead compares the purses heroes can still spend (a hero with
    /// full slots or nothing left to buy has gold that no longer counts).
    /// </summary>
    public sealed class ScoreHeader : IHudPart
    {
        MatchRunner runner;
        VisualElement header;
        Label clock, boss, allyKills, enemyKills, allyTowers, enemyTowers, lead, enemyNote;
        int shownSeconds = -1, shownSpeed = 1, shownBoss = int.MinValue, shownLead = int.MinValue;
        int shownAk = -1, shownEk = -1, shownAt = -1, shownEt = -1;
        int leadTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            header = root.Q("score-header");
            header.Clear();
            var ally = Side(header, true, out allyKills, out allyTowers, out lead);
            var centre = HudArt.Box("score-centre", header, "score-centre");
            clock = HudArt.Text("0:00", "score-clock num", centre, "score-clock"); // "num": Theme.uss, numbers that matter
            var timers = HudArt.Box("score-timers", centre, "score-timers");
            var bossRow = HudArt.Box("score-boss", timers, "score-boss");
            bossRow.Add(HudArt.Icon("icon-i-boss", "score-boss__icon"));
            boss = HudArt.Text("", "score-boss__time", bossRow, "score-boss-time");
            var enemy = Side(header, false, out enemyKills, out enemyTowers, out enemyNote);
            enemyNote.text = "";
            shownSeconds = shownBoss = shownLead = leadTick = int.MinValue;
            shownAk = shownEk = shownAt = shownEt = -1;
        }

        static VisualElement Side(VisualElement header, bool ally, out Label kills, out Label towers, out Label note)
        {
            var side = HudArt.Box("score-side " + (ally ? "score-side--ally" : "score-side--enemy"), header);
            var emblem = HudArt.Box("score-emblem", side);
            emblem.Add(HudArt.Icon(ally ? "icon-g-guard" : "icon-ab-ambush", "score-emblem__icon"));
            var names = HudArt.Box("score-names", side);
            HudArt.Text(ally ? "POSSE" : "AMBUSH", "score-name", names);
            note = HudArt.Text("", "score-note", names, ally ? "score-lead" : null);
            var t = HudArt.Box("score-count score-towers", side);
            t.Add(HudArt.Icon("icon-i-tower", "score-count__icon"));
            towers = HudArt.Text("0", "score-count__value", t, ally ? "score-towers-ally" : "score-towers-enemy");
            var k = HudArt.Box("score-count", side);
            k.Add(HudArt.Icon("icon-i-death", "score-count__icon"));
            kills = HudArt.Text("0", "score-kills", k, ally ? "score-kills-ally" : "score-kills-enemy");
            return side;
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
            lead.style.display = core ? DisplayStyle.None : StyleKeyword.Null;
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
                lead.EnableInClassList("behind", diff < 0);
                shownLead = diff;
            }

            int bossLeft = BossSeconds(m);
            if (bossLeft != shownBoss)
            {
                boss.parent.EnableInClassList("hidden", bossLeft == int.MinValue);
                boss.text = bossLeft == -1 ? "up" : HudArt.Clock(bossLeft);
                boss.parent.EnableInClassList("score-boss--up", bossLeft == -1);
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
