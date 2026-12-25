using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>One line of the Town plan: its group, words, tick, hover card, and what a click opens.</summary>
    public sealed class PlanLine
    {
        public int Group;
        public string Text = "";
        public bool Done;
        /// <summary>A building def to reveal in the build menu (-1 none).</summary>
        public int Reveal = -1;
        /// <summary>An own building to select instead (0 none).</summary>
        public int Select;
        /// <summary>The hover card, built when first asked for (the panel re-reads the lines twice a second, and building
        /// every card each time was most of a late match's garbage).</summary>
        public CardInfo Card
        {
            get { if (card == null && Make != null) { card = Make(); Make = null; } return card; }
            set { card = value; Make = null; }
        }
        CardInfo card;
        internal System.Func<CardInfo> Make;
        /// <summary>Balance3: wood + gold the line's next building costs (0 when there is nothing to pay or it stands
        /// already), for sorting unfinished-and-cheapest first.</summary>
        public int Cost = int.MaxValue / 2;
    }

    /// <summary>
    /// Loop-town round, read-only: the Town plan as lines in four groups (the comp's town focus, each hero's likes and
    /// sidequest, the sets, the neighbour pairs), and the plan's words on the other cards (buildings, the hero tiles,
    /// the creep board, the placement ghost). Every number is the defs' own.
    /// </summary>
    public static class TownPlanLines
    {
        public const int Focus = 0, Heroes = 1, Sets = 2, Pairs = 3;
        public static readonly string[] GroupNames = { "Town focus", "Heroes", "Sets", "Neighbours" };
        /// <summary>The banner of a sidequest done (a MatchEvents kind of its own, after the shared ones).</summary>
        public const MatchEventKind QuestEvent = (MatchEventKind)100;

        public static List<PlanLine> Lines(MatchState s, GameDefs d, int player)
        {
            var lines = new List<PlanLine>();
            if (!TownPlan.Counts(s, d)) return lines;
            FocusLines(s, d, player, lines);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var e = h == null ? null : TownPlan.Entry(d, h.Def);
                var ph = TownPlan.Of(s, h);
                if (e == null || ph == null) continue;
                string hero = HudArt.ShortName(d.heroes[h.Def].name);
                // One line for the hero's likes: ticked when the town has them all; a click goes to the first missing.
                if (e.likes != null && e.likes.Count > 0)
                {
                    int have = 0;
                    var names = new List<string>();
                    var line = new PlanLine { Group = Heroes };
                    for (int k = 0; k < e.likes.Count && k < ph.Likes.Length; k++)
                    {
                        names.Add(Short(d, e.likes[k].id));
                        if (ph.Likes[k]) have++;
                        else if (line.Reveal < 0 && line.Select == 0) Target(s, d, player, e.likes[k].id, line);
                    }
                    line.Done = have == e.likes.Count;
                    line.Text = hero + " likes " + string.Join(", ", names) + " (" + have + "/" + e.likes.Count + ")";
                    var he = h; var ee = e; var pph = ph;
                    line.Make = () => LikesCard(s, d, he, ee, pph);
                    lines.Add(line);
                }
                if (e.quest != null)
                {
                    int met = TownPlan.PartsMet(s, d, h, out int total);
                    var q = new PlanLine { Group = Heroes, Done = ph.Done, Text = hero + "'s sidequest: " + e.quest.name + (ph.Done ? "" : " (" + Progress(s, d, h, e.quest) + ")") };
                    if (!ph.Done && e.quest.parts != null)
                        foreach (var part in e.quest.parts)
                            if (!TownPlan.PartMet(s, d, player, part)) { PartTarget(s, d, player, part, q); break; }
                    var qh = h;
                    q.Make = () => QuestCard(s, d, qh);
                    lines.Add(q);
                }
            }
            var side = TownPlan.Side(s, player);
            for (int k = 0; d.plan.sets != null && k < d.plan.sets.Count && side != null && k < side.Sets.Length; k++)
            {
                var set = d.plan.sets[k];
                int have = 0, missing = -1;
                foreach (var id in set.ids) { if (Owns(s, player, DefIndex.Building(d, id))) have++; else if (missing < 0) missing = DefIndex.Building(d, id); }
                var line = new PlanLine { Group = Sets, Done = side.Sets[k], Text = set.name + " " + have + "/" + set.ids.Count + ": " + TownPlan.Text(set.bonus), Reveal = missing };
                // What the set still costs to finish.
                line.Cost = 0;
                foreach (var id in set.ids) { int bd = DefIndex.Building(d, id); if (bd >= 0 && !Owns(s, player, bd)) line.Cost += d.buildings[bd].costWood + d.buildings[bd].costGold; }
                line.Make = () =>
                {
                    var c = new CardInfo { Title = set.name, Icon = "set" };
                    c.Effects.Add("All built: " + TownPlan.Text(set.bonus) + (TownPlan.HeroKind(TownPlan.Kind(set.bonus.kind)) ? " for every hero" : ""));
                    foreach (var id in set.ids) c.Needs.Add((Owns(s, player, DefIndex.Building(d, id)) ? "[x] " : "[ ] ") + Name(d, id));
                    c.Hint = "Lost again while any of them is down.";
                    return c;
                };
                lines.Add(line);
            }
            for (int k = 0; d.plan.pairs != null && k < d.plan.pairs.Count && side != null && k < side.Pairs.Length; k++)
            {
                var pair = d.plan.pairs[k];
                var line = new PlanLine { Group = Pairs, Done = side.Pairs[k], Text = pair.name };
                if (!line.Done && pair.a != null && pair.a.Count > 0) Target(s, d, player, pair.a[0], line);
                line.Make = () =>
                {
                    var c = new CardInfo { Title = pair.name, Icon = "pair", Hint = "The placement ghost names the pair it would make." };
                    c.Effects.Add(Capital(pair.text));
                    if (pair.bonus == null || string.IsNullOrEmpty(pair.bonus.kind)) c.Needs.Add("Works through the buildings' own bonus");
                    return c;
                };
                lines.Add(line);
            }
            Sort(lines);
            return lines;
        }

        // Balance3: inside each group, the lines still to do first, cheapest first (then as listed); done lines last.
        static void Sort(List<PlanLine> lines)
        {
            var order = new List<int>();
            for (int i = 0; i < lines.Count; i++) order.Add(i);
            var copy = new List<PlanLine>(lines);
            order.Sort((a, b) =>
            {
                var x = copy[a]; var y = copy[b];
                if (x.Group != y.Group) return x.Group.CompareTo(y.Group);
                if (x.Done != y.Done) return x.Done ? 1 : -1;
                if (!x.Done && x.Cost != y.Cost) return x.Cost.CompareTo(y.Cost);
                return a.CompareTo(b);
            });
            lines.Clear();
            foreach (int i in order) lines.Add(copy[i]);
        }

        /// <summary>Balance3: a group's one summary line, "Heroes 3 of 10".</summary>
        public static string GroupSummary(List<PlanLine> lines, int group, out int done, out int total)
        {
            done = total = 0;
            foreach (var l in lines) if (l.Group == group) { total++; if (l.Done) done++; }
            return GroupNames[group] + " " + done + " of " + total;
        }

        // The comp's best town focus, part by part (none for a match without comps).
        static void FocusLines(MatchState s, GameDefs d, int player, List<PlanLine> lines)
        {
            var comp = TeamComps.CompOf(s, d, player);
            if (comp == null || d.comps == null) return;
            int best = TeamComps.FocusIndex(d, comp.best);
            if (best < 0) return;
            var focus = d.comps.focuses[best];
            for (int i = 0; i < focus.parts.Count; i++)
            {
                var part = focus.parts[i];
                var line = new PlanLine { Group = Focus, Done = TeamComps.PartMet(s, d, player, best, i), Text = part.text };
                if (part.kind == "Building" && part.ids != null && part.ids.Count > 0) Target(s, d, player, part.ids[0], line);
                line.Make = () =>
                {
                    var c = new CardInfo { Title = focus.name + " town", Icon = "plan" };
                    foreach (var b in focus.bonuses) c.Effects.Add(b.text);
                    c.Needs.Add(part.text);
                    c.Hint = comp.name + "'s best town focus";
                    return c;
                };
                lines.Add(line);
            }
        }

        /// <summary>"3 of 14": lines done of all.</summary>
        public static string Summary(List<PlanLine> lines)
        {
            int done = 0;
            foreach (var l in lines) if (l.Done) done++;
            return "Town plan " + done + " of " + lines.Count;
        }

        static string Progress(MatchState s, GameDefs d, HeroState h, PlanQuest q)
        {
            var parts = new List<string>();
            foreach (var part in q.parts)
            {
                TownPlan.Progress(s, d, h.Owner, part, out int have, out int need);
                parts.Add((have > need ? need : have) + "/" + need);
            }
            var ph = TownPlan.Of(s, h);
            if (q.holdTicks > 0 && ph != null) parts.Add(HudArt.Clock(HudArt.Seconds(ph.Held)) + " of " + HudArt.Clock(HudArt.Seconds(q.holdTicks)));
            return string.Join(", ", parts);
        }

        static bool Owns(MatchState s, int player, int def)
        {
            if (def < 0) return false;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Def == def && b.Complete && b.Hp > 0) return true;
            return false;
        }

        static string Name(GameDefs d, string id) { return TownPlan.LikeName(d, id); }

        static string Capital(string t) { return string.IsNullOrEmpty(t) ? "" : char.ToUpperInvariant(t[0]) + t.Substring(1); }

        // Click target for a building id (or a boon: the Meeting House): select the own one, else reveal it to build.
        static void Target(MatchState s, GameDefs d, int player, string id, PlanLine line)
        {
            int def = TownPlan.IsBoon(id) ? SupportSystem.HouseDef(d) : DefIndex.Building(d, id);
            if (def < 0) return;
            foreach (var b in s.Buildings)
                if (b.Owner == player && b.Def == def && b.Hp > 0) { line.Select = b.Id; line.Cost = 0; return; }
            line.Reveal = def;
            line.Cost = d.buildings[def].costWood + d.buildings[def].costGold;
        }

        static void PartTarget(MatchState s, GameDefs d, int player, PlanPart part, PlanLine line)
        {
            switch (part.kind)
            {
                case "Building": if (part.ids != null && part.ids.Count > 0) Target(s, d, player, part.ids[0], line); break;
                case "HouseLevel": Target(s, d, player, d.support != null && d.support.house != null ? d.support.house.id : "", line); break;
                case "Tokens":
                    for (int i = 0; i < d.buildings.Count; i++)
                        if (d.buildings[i].unlocksUnit == part.id) { Target(s, d, player, d.buildings[i].id, line); break; }
                    break;
            }
        }

        // ---------------- Cards ----------------

        static CardInfo LikesCard(MatchState s, GameDefs d, HeroState h, PlanHero e, PlanHeroState ph)
        {
            var c = new CardInfo { Title = d.heroes[h.Def].name + " likes", Icon = "like" };
            for (int k = 0; k < e.likes.Count && k < ph.Likes.Length; k++)
                c.Effects.Add((ph.Likes[k] ? "[x] " : "[ ] ") + TownPlan.LikeName(d, e.likes[k].id) + ": " + TownPlan.Text(e.likes[k].kind, e.likes[k].percent));
            // Balance3: the hero's creep wish lives here and on the creep board (its chat says it once a match).
            var units = TownPlan.LikedUnits(d, h.Def);
            var names = new List<string>();
            foreach (int u in units) names.Add(d.units[u].name + "s");
            if (names.Count > 0) c.WantedBy.Add("Fights best with " + string.Join(" and ", names) + " in its trail (its face is on their creep board stack)");
            c.Hint = "Each gives its bonus while the town has it; boons are picked at the Meeting House.";
            return c;
        }

        // A like's short name: the building's, or the boon's alone.
        static string Short(GameDefs d, string id)
        {
            return TownPlan.IsBoon(id) ? SupportSystem.BoonInfo(d, System.Array.IndexOf(SupportSystem.Ids, id)).name : TownPlan.LikeName(d, id);
        }

        /// <summary>The sidequest's card: what it asks, how far the town is, and the reward.</summary>
        public static CardInfo QuestCard(MatchState s, GameDefs d, HeroState h)
        {
            var e = h == null ? null : TownPlan.Entry(d, h.Def);
            if (e == null || e.quest == null || !TownPlan.Counts(s, d)) return null; // the core game has no sidequests
            var q = e.quest;
            var ph = TownPlan.Of(s, h);
            var c = new CardInfo { Title = d.heroes[h.Def].name + ": " + q.name, Icon = "quest" };
            c.Effects.Add("Reward, for good: " + TownPlan.Text(q.reward));
            foreach (var part in q.parts)
            {
                TownPlan.Progress(s, d, h.Owner, part, out int have, out int need);
                c.Needs.Add((have >= need ? "[x] " : "[ ] ") + part.text + " (" + (have > need ? need : have) + "/" + need + ")");
            }
            if (q.holdTicks > 0) c.Needs.Add("Held for " + CardInfo.Time(q.holdTicks) + " in all" + (ph != null ? " (" + CardInfo.Time(ph.Held) + " so far)" : ""));
            if (ph != null && ph.Done) c.Hint = "Done";
            return c;
        }

        /// <summary>The hero card's need row when nothing is more urgent: the open sidequest and its progress.</summary>
        public static bool QuestRow(MatchState s, GameDefs d, HeroState h, out string text)
        {
            text = "";
            var e = h == null ? null : TownPlan.Entry(d, h.Def);
            var ph = TownPlan.Of(s, h);
            if (e == null || e.quest == null || ph == null || ph.Done || !TownPlan.Counts(s, d)) return false;
            text = "Sidequest: " + e.quest.name + " " + Progress(s, d, h, e.quest);
            return true;
        }

        /// <summary>The hero tile's card: what the hero likes, its sidequest, the creeps it likes and how they walk with it.</summary>
        public static CardInfo HeroCard(MatchRunner runner, int slot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !TownPlan.Counts(m.State, m.Defs)) return null;
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, runner.HumanPlayer, slot);
            var e = h == null ? null : TownPlan.Entry(d, h.Def);
            var ph = TownPlan.Of(s, h);
            if (e == null || ph == null) return null;
            var c = new CardInfo { Title = d.heroes[h.Def].name, Icon = "like" };
            for (int k = 0; e.likes != null && k < e.likes.Count && k < ph.Likes.Length; k++)
                c.Effects.Add((ph.Likes[k] ? "[x] " : "[ ] ") + "Likes " + TownPlan.LikeName(d, e.likes[k].id) + ": " + TownPlan.Text(e.likes[k].kind, e.likes[k].percent));
            if (e.quest != null)
                c.Needs.Add((ph.Done ? "[x] " : "[ ] ") + "Sidequest " + e.quest.name + ": " + e.quest.text + "; reward " + TownPlan.Text(e.quest.reward));
            var units = TownPlan.LikedUnits(d, h.Def);
            var names = new List<string>();
            foreach (int u in units) names.Add(d.units[u].name + "s");
            var style = TownPlan.Style(d, h.Def);
            if (names.Count > 0) c.WantedBy.Add("Fights best with " + string.Join(" and ", names) + " in its trail");
            if (style != null) c.Hint = style.name + ": " + style.text;
            return c;
        }

        /// <summary>The building card's plan words: who likes it and the sets it is in (nothing off the plan).</summary>
        public static void AddTo(CardInfo c, MatchState s, GameDefs d, int player, int def)
        {
            if (c == null || !TownPlan.Counts(s, d) || def < 0 || def >= d.buildings.Count) return;
            string id = d.buildings[def].id;
            var likers = new List<string>();
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, player, slot);
                var e = h == null ? null : TownPlan.Entry(d, h.Def);
                if (e == null || e.likes == null) continue;
                foreach (var like in e.likes)
                    if (like.id == id) likers.Add(HudArt.ShortName(d.heroes[h.Def].name) + " " + TownPlan.Text(like.kind, like.percent));
            }
            if (likers.Count > 0) c.WantedBy.Add("Liked by " + string.Join(", ", likers));
            if (d.plan.sets != null)
                foreach (var set in d.plan.sets)
                    if (set.ids != null && set.ids.Contains(id)) c.Effects.Add("Part of " + set.name + " (" + TownPlan.Text(set.bonus) + ")");
        }

        /// <summary>The placement ghost's note for the new neighbour pairs this spot would make ("" for none).</summary>
        public static string PairNote(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!TownPlan.Counts(s, d) || d.plan.pairs == null) return "";
            var words = new List<string>();
            for (int k = 0; k < d.plan.pairs.Count; k++)
            {
                var pair = d.plan.pairs[k];
                if (pair.bonus == null || string.IsNullOrEmpty(pair.bonus.kind)) continue; // the old pairs show as the modifiers' labels
                if (TownPlan.WouldPair(s, d, player, k, def, origin)) words.Add(pair.name + ": " + TownPlan.Text(pair.bonus));
            }
            return string.Join("  ·  ", words);
        }

        /// <summary>The creep board: on a unit's stack, the portraits of the own heroes whose bond likes that unit.</summary>
        public static void AddLikers(VisualElement stack, MatchRunner runner, GameDefs d, int unit)
        {
            var m = runner != null ? runner.Match : null;
            if (stack == null || m == null || !TownPlan.Counts(m.State, d)) return;
            var row = HudArt.Box("stack__likers", stack, "stack-likers-" + d.units[unit].id);
            row.pickingMode = PickingMode.Ignore;
            var s = m.State;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, runner.HumanPlayer, slot);
                if (h == null || !TownPlan.LikedUnits(d, h.Def).Contains(unit)) continue;
                var face = HudArt.Icon(HudArt.Portrait(d, h.Def), "stack__liker");
                face.tooltip = d.heroes[h.Def].name + " fights best with these";
                row.Add(face);
            }
        }
    }
}
