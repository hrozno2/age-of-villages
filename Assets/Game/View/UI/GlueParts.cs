using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Glue round: the storage limit on the resource bar (Badlands). A stock at its limit turns the full colour with a
    /// small "max" after it; each of food, wood and gold has a hover card with its amount, the limit and, when full,
    /// what to do. Nothing changes off Badlands (the limit is int.MaxValue there).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StorageMarks : IHudPart
    {
        static readonly Resource[] Kinds = { Resource.Food, Resource.Wood, Resource.Gold };
        static readonly string[] Words = { "food", "wood", "gold" };

        MatchRunner runner;
        readonly Label[] values = new Label[3], marks = new Label[3];
        readonly int[] shown = { -1, -1, -1 };

        /// <summary>Whether the resource shows full now (for tests).</summary>
        public static bool[] ShownFull { get; } = new bool[3];

        /// <summary>The part built last (for tests).</summary>
        public static StorageMarks Current { get; private set; }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            Current = this;
            for (int i = 0; i < 3; i++)
            {
                var old = root.Q("storage-max-" + Words[i]);
                if (old != null) old.RemoveFromHierarchy();
                values[i] = root.Q<Label>(Words[i] + "-value");
                marks[i] = null; shown[i] = -1; ShownFull[i] = false;
                if (values[i] == null) continue;
                values[i].RemoveFromClassList("stat__value--full");
                var row = values[i].parent;
                marks[i] = HudArt.Text("max", "stat__max hidden", null, "storage-max-" + Words[i]);
                row.Insert(row.IndexOf(values[i]) + 1, marks[i]);
                VisualElement stat = values[i];
                while (stat != null && !stat.ClassListContains("stat")) stat = stat.parent;
                int k = i;
                // Parts are made once and Build may run again on the same document: attach the card once.
                if (stat != null && !stat.ClassListContains("storage-carded")) { stat.AddToClassList("storage-carded"); HoverCard.Attach(stat, () => Card(k)); }
            }
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            int player = runner.HumanPlayer;
            for (int i = 0; i < 3; i++)
            {
                if (marks[i] == null) continue;
                bool full = EconSystem.Full(m.State, m.Defs, player, Kinds[i]);
                int now = full ? 1 : 0;
                if (now == shown[i]) continue;
                shown[i] = now;
                ShownFull[i] = full;
                marks[i].EnableInClassList("hidden", !full);
                values[i].EnableInClassList("stat__value--full", full);
            }
        }

        /// <summary>The stock's hover card: amount, limit and what a full store means.</summary>
        public CardInfo Card(int i)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return null;
            var s = m.State; var d = m.Defs;
            int player = runner.HumanPlayer;
            var p = s.Players[player];
            int stock = (i == 0 ? p.Food : i == 1 ? p.Wood : p.Gold) / 1000;
            int cap = EconSystem.StorageCap(s, d, player);
            var c = new CardInfo { Title = char.ToUpperInvariant(Words[i][0]) + Words[i].Substring(1) + " " + stock, Icon = "building" };
            if (cap == int.MaxValue) { c.Hint = "Your town's " + Words[i] + " in stock."; return c; }
            c.Title += " of " + cap;
            if (i == 0 && Stream.On(s)) c.Effects.Add("Your people eat " + PopulationSystem.FoodEatenPerMinute(p, d) / 1000 + " a minute. While there is food and room, more people come. A Homestead makes more.");
            c.Effects.Add("Your town keeps up to " + cap + " of each resource");
            if (Stream.On(s)) c.Hint = StreamColumn.Says(d);
            else if (EconSystem.Full(s, d, player, Kinds[i])) c.Blocked = StorageFullLine;
            else c.Hint = "Grow the Town Hall or build Depots to keep more.";
            return c;
        }

        public const string StorageFullLine = "Storage full: haulers wait. Spend it, grow the Town Hall or build Depots.";
    }

    /// <summary>
    /// Glue round: the town's helps that are running or cooling down (bounty posters, hired hands, provisions), as
    /// small chips among the resource strip's notice chips (Badlands); hidden when none is. Each chip's hover card says
    /// what it does and how long is left. The same words fill the Advanced stats board's Helps rows.
    /// </summary>
    public sealed class HelpChips : IHudPart
    {
        public const string RowName = "help-chips";

        MatchRunner runner;
        VisualElement row;
        readonly Label[] chips = new Label[3];
        readonly string[] shown = { null, null, null };
        int shownTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            // Among the resource strip's notice chips, ahead of the free-workers note; they shrink with the strip.
            var strip = root.Q("resource-strip");
            var notices = strip != null ? strip.Q(className: "notice-chips") : null;
            if (notices == null) return;
            row = HudArt.Box("help-chips hidden", null, RowName);
            notices.Insert(0, row);
            for (int i = 0; i < chips.Length; i++)
            {
                chips[i] = HudArt.Text("", "chip help-chip hidden", row, "help-chip-" + i);
                chips[i].pickingMode = PickingMode.Position;
                int k = i;
                HoverCard.Attach(chips[i], () => Card(k));
                shown[i] = null;
            }
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null || m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            bool any = false;
            for (int i = 0; i < chips.Length; i++)
            {
                string text = Chip(m.State, m.Defs, runner.HumanPlayer, i, out bool active);
                if (text != shown[i])
                {
                    shown[i] = text;
                    chips[i].text = text;
                    chips[i].EnableInClassList("hidden", text.Length == 0);
                }
                chips[i].EnableInClassList("help-chip--cooling", text.Length > 0 && !active);
                any |= text.Length > 0;
            }
            row.EnableInClassList("hidden", !any);
        }

        /// <summary>A help's chip: "Bounty 2:30" while it runs, "Bounty in 0:40" while it cools down, "Provisions" while
        /// on; "" when there is nothing to show (and always off Badlands). Short, as the strip is narrow at 1366.</summary>
        public static string Chip(MatchState s, GameDefs d, int player, int help, out bool active)
        {
            active = false;
            int left = Left(s, d, player, help, out bool running, out bool on);
            active = running || on;
            if (help == 2) return on ? "Provisions" : "";
            string word = help == 0 ? "Bounty " : "Hands ";
            if (running) return word + HudArt.Clock(HudArt.Seconds(left));
            return left > 0 ? word + "in " + HudArt.Clock(HudArt.Seconds(left)) : "";
        }

        // Ticks left of the help's run (running) or of its cooldown; for provisions only whether they are on.
        static int Left(MatchState s, GameDefs d, int player, int help, out bool running, out bool on)
        {
            running = on = false;
            var side = EconSystem.Active(s, d) ? EconSystem.Side(s, player) : null;
            if (side == null) return 0;
            if (help == 2) { on = side.Provisions; return 0; }
            int run = help == 0 ? side.BountyTicks : side.HireTicks, cool = help == 0 ? side.BountyCooldown : side.HireCooldown;
            running = run > 0;
            return running ? run : cool;
        }

        /// <summary>The Advanced stats board's words for a help: "running, 2:30 left", "ready in 0:40", "ready"; "on" or
        /// "off" for provisions.</summary>
        public static string StatsLine(MatchState s, GameDefs d, int player, int help)
        {
            int left = Left(s, d, player, help, out bool running, out bool on);
            if (help == 2) return on ? "on" : "off";
            if (running) return "running, " + HudArt.Clock(HudArt.Seconds(left)) + " left";
            return left > 0 ? "ready in " + HudArt.Clock(HudArt.Seconds(left)) : "ready";
        }

        CardInfo Card(int help)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.Defs.econ == null || m.Defs.econ.helps == null) return null;
            var r = m.Defs.econ.helps;
            var c = new CardInfo { Icon = "boon" };
            switch (help)
            {
                case 0:
                    c.Title = "Bounty posters";
                    c.Effects.Add("+" + r.bountyPercent + "% on the gold your heroes earn from kills and towers");
                    break;
                case 1:
                    c.Title = "Hired hands";
                    c.Effects.Add("+" + r.hireTokens + " extra " + Unit(m.Defs, r.hireUnit) + " tokens on your board while it lasts");
                    break;
                default:
                    c.Title = "Provisions";
                    c.Effects.Add("A hero leaving town takes " + r.provisionFood + " food and heals " + r.provisionRegenPercent + "% faster for " + HudArt.Seconds(r.provisionTicks) + " s");
                    break;
            }
            string line = StatsLine(m.State, m.Defs, runner.HumanPlayer, help);
            c.Hint = help == 2 ? (line == "on" ? "On. Turn it off at the town hall." : "Off. Turn it on at the town hall.")
                : line == "ready" ? "Ready: buy it at the town hall." : char.ToUpperInvariant(line[0]) + line.Substring(1) + ". Bought at the town hall.";
            return c;
        }

        static string Unit(GameDefs d, string id)
        {
            int u = DefIndex.Unit(d, id);
            return u >= 0 && !string.IsNullOrEmpty(d.units[u].name) ? d.units[u].name : id;
        }
    }
}
