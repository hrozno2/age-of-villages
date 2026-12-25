using System.Collections.Generic;
using System.Globalization;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What the end screen tells between its title and its buttons: what decided the match, the moments that turned it, who
    /// did well, the two towns side by side, what won it and what to do differently next time. The picks are the sim's
    /// (<see cref="MatchRecap"/>), the words are here, the look is EndPage.uss. Filled once, when the match ends.
    /// </summary>
    public static class EndPage
    {
        const int Level = 0, Kills = 1, Deaths = 2, Helps = 3, ToHeroes = 4, ToBuildings = 5, ItemSlots = 6;
        static readonly string[] Columns = { "Level", "Kills", "Deaths", "Helps", "Damage to heroes", "Damage to buildings" };

        /// <summary>One sentence: what decided the match, and when.</summary>
        public static string Headline(MatchState s, GameDefs d, int me)
        {
            string at = Clock(s.Tick), took = " The battle took " + at + ".";
            bool draw = s.Winner == Winner.Draw, won = Sides.Won(s, me);
            string goal = CampaignGoal.EndLine(s, me);
            if (goal != null) return goal + took;
            if (s.Players.Length > 2)
                return (draw ? "Nobody is left standing at the Spire."
                    : won ? "The city has fallen. Four towns stand in the ruins, and the lanterns are out."
                    : s.Lane.Sundown ? "Sundown: the city has outlasted the siege." : "The last of the four towns has fallen.") + took;
            int them = Sides.Rival(s, me);
            if (s.Lane.Sundown) return Sundown(s, d, me, them, at);
            if (draw) return "Both towns fell at the same moment, at " + at + ".";
            if (s.Players[won ? them : me].Resigned) return (won ? "They" : "You") + " gave up at " + at + ".";
            return (won ? "Their" : "Your") + " Town Hall fell at " + at + ".";
        }

        // As VictorySystem decides it: the trail towers standing, and only with as many the health left.
        static string Sundown(MatchState s, GameDefs d, int me, int them, string at)
        {
            int ours = LaneSystem.Towers(s, d, me), theirs = LaneSystem.Towers(s, d, them);
            if (ours != theirs) return "Sundown: at " + at + " you had " + Count(ours, "trail tower", "trail towers") + " standing, they had " + Number(theirs) + ".";
            return "Sundown: at " + at + " both towns had " + Count(ours, "trail tower", "trail towers") + " standing. Health left with the Town Hall: you "
                + Number(LaneSystem.StructureHealth(s, me, d)) + ", they " + Number(LaneSystem.StructureHealth(s, them, d)) + ".";
        }

        public static void Show(VisualElement page, MatchState s, GameDefs d, int me)
        {
            page.Clear();
            Line(page, s, d, me);
            var body = HudArt.Box("end-body", page);
            Heroes(HudArt.Box("end-box end-heroes", body), s, d, me);
            var side = HudArt.Box("end-side", body);
            var towns = HudArt.Box("end-box end-towns", side, "end-summary-table");
            if (s.Players.Length > 2) FiveTowns(towns, s, d, me); else TwoTowns(towns, s, d, me);
            var next = HudArt.Box("end-box end-next", side, "end-next");
            var good = MatchRecap.WhatWonIt(s, d, me);
            if (good.Count > 0) HudArt.Text("What won it", "end-head end-good", next);
            foreach (var t in good) HudArt.Text(Words(s, d, me, t), "end-won", next);
            HudArt.Text("Next time", good.Count > 0 ? "end-head end-head--next" : "end-head", next);
            foreach (var t in MatchRecap.Tips(s, d, me)) HudArt.Text(Words(s, d, me, t), "end-tip", next);
        }

        // ---- The line of time: round and orange where it went our way, square and blue where it went theirs ----

        static void Line(VisualElement page, MatchState s, GameDefs d, int me)
        {
            var points = MatchRecap.TurningPoints(s, d, me);
            if (points.Count == 0) return;
            var line = HudArt.Box("end-line", page, "end-line");
            HudArt.Box("end-line__rail", line);
            foreach (var p in points)
            {
                var at = HudArt.Box("end-line__point", line);
                HudArt.Box("end-line__mark " + (p.Good ? "end-line__mark--us" : "end-line__mark--them"), at);
                HudArt.Text(Clock(p.At.Tick), "end-line__time " + (p.Good ? "end-us" : "end-them"), at);
                HudArt.Text(Words(s, d, me, p), "end-line__words", at);
            }
        }

        // Two short lines each, so the marks look alike.
        static string Words(MatchState s, GameDefs d, int me, TurningPoint p)
        {
            bool two = s.Players.Length == 2;
            if (p.Fight) return "Big fight: " + (two ? "you" : "the towns") + " lost\n" + Count(p.Ours, "hero", "heroes") + ", " + (two ? "they" : "the city") + " lost " + p.Theirs;
            var m = p.At;
            string who = m.Side == me ? "You" : two ? "They" : SiegeHud.Name(s, d, m.Side, me);
            if (m.Kind == MomentKind.HallGrown) return who + " reached\nTown Hall level " + m.What;
            string tower = "an " + (m.What > 1 ? "inner" : "outer") + " tower";
            return two ? who + " lost " + tower + "\non the " + StreamActions.LaneName(m.Lane) : who + " lost\n" + tower;
        }

        // ---- The heroes, ours on top; the best of each side stand out ----

        static void Heroes(VisualElement table, MatchState s, GameDefs d, int me)
        {
            var head = HudArt.Box("end-row end-row--head", table);
            HudArt.Text("", "end-hero", head);
            for (int c = 0; c < Columns.Length; c++) HudArt.Text(Columns[c], Cell(c), head);
            HudArt.Text("Items", "end-items", head);

            Team(table, s, d, me, true);
            Team(table, s, d, Sides.Rival(s, me), false);
        }

        static void Team(VisualElement table, MatchState s, GameDefs d, int side, bool ours)
        {
            HudArt.Text(ours ? "Your heroes" : "Their heroes", "end-head " + (ours ? "end-us" : "end-them"), table);
            var best = new int[Columns.Length];
            foreach (var h in s.Heroes) for (int c = 0; c < best.Length; c++) if (h.Owner == side) best[c] = Mathf.Max(best[c], Value(s, h, c));
            foreach (var h in s.Heroes)
            {
                if (h.Owner != side) continue;
                var row = HudArt.Box("end-row", table, "end-hero-" + h.Index);
                var who = HudArt.Box("end-hero", row);
                var face = new HeroPortrait(ours, "portrait--small");
                face.Show(d, h, true);
                who.Add(face.Root);
                HudArt.Text(HudArt.ShortName(MatchEvents.HeroName(d, h.Def)), "end-hero__name", who);
                for (int c = 0; c < Columns.Length; c++)
                {
                    int n = Value(s, h, c);
                    HudArt.Text(n < 0 ? "–" : Number(n), Cell(c) + (n <= 0 ? " end-zero" : n == best[c] && c != Level && c != Deaths ? " end-best" : ""), row);
                }
                Items(HudArt.Box("end-items", row), d, h);
            }
        }

        static string Cell(int column) { return column < ToHeroes ? "end-num" : "end-num end-num--wide"; }

        // -1: not counted, in a match loaded from an older save.
        static int Value(MatchState s, HeroState h, int column)
        {
            switch (column)
            {
                case Level: return h.Level;
                case Kills: return KillCredit.Kills(s, h);
                case Deaths: return KillCredit.Deaths(s, h);
                case Helps: return KillCredit.Assists(s, h);
                default: return !MatchRecap.Whole(s) ? -1 : (column == ToHeroes ? s.Stats.ToHeroes : s.Stats.ToBuildings)[h.Index];
            }
        }

        static void Items(VisualElement box, GameDefs d, HeroState h)
        {
            var slots = new VisualElement[ItemSlots];
            var shown = new int[ItemSlots];
            for (int i = 0; i < ItemSlots; i++) { slots[i] = HudArt.Box("item-slot item-slot--small", box); shown[i] = -2; }
            ItemSlotsView.Show(d, h, slots, shown);
            for (int i = 0; i < ItemSlots; i++)
            {
                if (shown[i] < 0) continue;
                var it = d.shop.items[shown[i]];
                slots[i].pickingMode = PickingMode.Position;
                HoverCard.Attach(slots[i], () => PanelKit.Words(it.Label, CoreShop.Glyph(it), ShopPanel.EffectLines(it).ToArray()));
            }
        }

        // ---- The towns ----

        static void TwoTowns(VisualElement table, MatchState s, GameDefs d, int me)
        {
            int them = Sides.Rival(s, me);
            var head = Row(table, "", "You", "Them", "end-row end-row--head");
            head[1].AddToClassList("end-us"); head[2].AddToClassList("end-them");
            Row(table, "Play style", PlayStyle(s, d, me), PlayStyle(s, d, them));
            Compare(table, "Town Hall level", TownTech.HallTier(s, me), TownTech.HallTier(s, them));
            Compare(table, "People in town", s.Players[me].Population, s.Players[them].Population);
            Compare(table, "Towers taken", MatchRecap.TowersTaken(s, d, me), MatchRecap.TowersTaken(s, d, them));
            if (!MatchRecap.Whole(s)) return; // an older save did not count these
            SideStats a = MatchStats.Of(s, me), b = MatchStats.Of(s, them);
            Compare(table, "Gold earned", a.GoldEarned / 1000, b.GoldEarned / 1000);
            Compare(table, "Soldiers sent", a.SoldiersSent, b.SoldiersSent);
            Row(table, "Soldiers lost", Number(MatchRecap.SoldiersLost(s, me)), Number(MatchRecap.SoldiersLost(s, them)));
        }

        // The final battle: how each of the five towns stood at the end and what its heroes did, the city last.
        static void FiveTowns(VisualElement table, MatchState s, GameDefs d, int me)
        {
            Row(table, "", "Town Hall", "Kills / deaths", "end-row end-row--head");
            for (int i = 0; i < s.Players.Length; i++)
            {
                int p = i == s.Players.Length - 1 ? BlackSpire.City : BlackSpire.Corner(i), kills = 0, deaths = 0;
                foreach (var h in s.Heroes) if (h.Owner == p) { kills += KillCredit.Kills(s, h); deaths += KillCredit.Deaths(s, h); }
                string hall = s.Seats.OutAt[p] >= 0 ? "fell at " + Clock(s.Seats.OutAt[p]) : SiegeHud.HallPercent(s, d, p) + "% standing";
                Row(table, SiegeHud.Name(s, d, p, me), hall, kills + " / " + deaths);
            }
        }

        static string PlayStyle(MatchState s, GameDefs d, int player)
        {
            int build = BuildBoard.BuildOf(s, player);
            return build < 0 || !BuildBoard.On(s, d) ? "None" : BuildBoard.Rules(d).builds[build].name;
        }

        static void Compare(VisualElement table, string name, int mine, int theirs)
        {
            var row = Row(table, name, Number(mine), Number(theirs));
            if (mine != theirs) row[mine > theirs ? 1 : 2].AddToClassList("end-best");
        }

        static VisualElement Row(VisualElement table, string name, string mine, string theirs, string cls = "end-row")
        {
            var row = HudArt.Box(cls, table);
            HudArt.Text(name, "end-name", row);
            HudArt.Text(mine, "end-value", row);
            HudArt.Text(theirs, "end-value", row);
            return row;
        }

        // ---- What won it, and next time ----

        static string Words(MatchState s, GameDefs d, int me, Tip t)
        {
            string mine = Clock(t.Mine), theirs = Clock(t.Theirs);
            switch (t.Kind)
            {
                case TipKind.ArmyAway: return "Your town fell while " + Number(t.Mine) + " of your " + Number(t.Theirs) + " soldiers were on the enemy's side of the map. When enemies reach your town, use the trail buttons at the bottom right: send all new soldiers down the trail they come on.";
                case TipKind.PlayStyle: return "You never picked a play style. Once six buildings stand, click the glowing Play Style button and take one of the three: it decides your soldiers and your heroes' gear.";
                case TipKind.EmptyTrail: return "At " + mine + " your tower on the " + StreamActions.LaneName(t.Lane) + " fell while none of your soldiers were there. Send some with the trail buttons at the bottom right.";
                case TipKind.NoItems:
                    return t.Theirs == 0 ? "Your heroes had no gear at the end, theirs did. Keep some gold for the Hero Shop: it makes gear by itself."
                        : "Your heroes had no gear. The Hero Shop opens when a town has " + t.Theirs + " people, and yours had " + t.Mine + "." + (t.Theirs > s.Players[me].PopulationCap ? " Build Houses early." : "");
                case TipKind.LateSoldiers: return (t.Mine < 0 ? "You never had a soldier on the trails" : "Your first soldiers marched at " + mine) + "; theirs marched at " + theirs + ". Build a " + SoldierBuilding(d) + " first.";
                case TipKind.IdleGold: return "For " + mine + " you had " + Number(d.summary.idleGold) + " gold or more lying around; they did for " + theirs + ". Press B and level up all your buildings with one click.";
                case TipKind.SmallHall: return "Your Town Hall stayed at level 1; theirs reached level " + t.Theirs + ". Upgrade it as soon as you can: it opens new buildings and one more play style choice.";
                case TipKind.FullStores: return "Your stores were full for " + mine + ", theirs for " + theirs + ". Full stores make your people wait. Spend sooner: level up, build more.";
                case TipKind.FewSoldiers: return "They sent " + Count(t.Theirs, "soldier", "soldiers") + ", you sent " + Number(t.Mine) + ". Build more soldier buildings, and build them sooner.";
                case TipKind.HeroesFell: return "Your heroes fell " + Count(t.Mine, "time", "times") + ", theirs " + t.Theirs + ". They fight on their own: send soldiers down their trails and get them gear.";
                case TipKind.TowersFell: return "They took " + Count(t.Mine, "tower", "towers") + ", you took " + Number(t.Theirs) + ". Soldiers beside a tower help it stand: send more down the trail that needs them.";
                case TipKind.GaveUp: return "You gave up with every tower still standing. Nothing was lost yet: fight on a little longer.";
                case TipKind.CameBack: return "You were " + t.Theirs + " towers behind at " + mine + " and still won.";
                case TipKind.MoreTowers: return "You took " + Count(t.Mine, "tower", "towers") + ", they took " + Number(t.Theirs) + ".";
                case TipKind.HeroesStood: return "Their heroes fell " + Count(t.Mine, "time", "times") + ", yours " + Number(t.Theirs) + ".";
                case TipKind.MoreGear: return "Your heroes had more gear: " + Count(t.Mine, "item", "items") + ", theirs had " + Number(t.Theirs) + ".";
                case TipKind.MoreGold: return "You earned more gold: " + Number(t.Mine) + ", they earned " + Number(t.Theirs) + ".";
                case TipKind.MoreSoldiers: return "You sent more soldiers: " + Number(t.Mine) + ", they sent " + Number(t.Theirs) + ".";
                default: return "No big mistake this time. Try another of the three play styles.";
            }
        }

        static string SoldierBuilding(GameDefs d)
        {
            int def = DefIndex.Building(d, d.hud.promptSoldierBuilding);
            return def < 0 ? "soldier building" : d.buildings[def].name;
        }

        static string Count(int n, string one, string many) { return Number(n) + " " + (n == 1 ? one : many); }

        static string Number(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        static string Clock(int ticks) { return HudArt.Clock(ticks / 10); }
    }
}
