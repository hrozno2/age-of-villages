using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// Plays one chapter of the campaign's training: runs each step's actions on a real campaign game, and after every
    /// move of the player's looks whether the step's result has happened. A step that went wrong (a lost battle, or its
    /// own "fail") gives the same turn again. Rules only: the screen shows what this decided.
    /// </summary>
    public sealed class CampaignLesson
    {
        public static readonly string[] Results =
        {
            "owner", "turns", "gold", "food", "held", "fort", "traded", "refused", "pact", "war", "relation", "helped", "beaten", "lost", "stood", "found", "gone",
        };

        public static readonly string[] Actions =
        {
            "own", "fort", "give", "set", "purse", "peace", "war", "pact", "seed", "rng", "fresh", "awake", "asleep",
        };

        public readonly CampaignLessonDefs Defs;
        public readonly ChapterDef Chapter;
        /// <summary>The campaign game of the step. Another object after a scene was taken back.</summary>
        public CampaignGame Game { get; private set; }
        public int Index { get; private set; }
        public bool Done { get; private set; }
        /// <summary>How often a scene was given again.</summary>
        public int Repeats { get; private set; }
        /// <summary>The step's result has happened and waits to be read (see <see cref="Go"/>).</summary>
        public bool Shown { get; private set; }
        /// <summary>The line about the turn given again, until the player's next move; empty otherwise.</summary>
        public string Wrong { get; private set; }
        /// <summary>The mission of training.json a fought battle of this chapter is (the small one lane field).</summary>
        public const string Field = "harbour";

        string start; // the step's first moment, to give it again
        int startTurn, savedTurn;
        // What happened in this step, by what the results ask.
        readonly HashSet<string> did = new HashSet<string>();
        int seen;

        public CampaignLesson(CampaignLessonDefs defs, string chapter)
        {
            Defs = defs;
            Chapter = defs.Find(chapter) ?? throw new ArgumentException("no training chapter '" + chapter + "'");
            Wrong = "";
            Game = CampaignGame.New(defs.Map, 1, defs.Player);
            Game.Lesson = true;
            Game.Asleep = true;
            Game.State.Events.Clear();
            foreach (var a in Chapter.Setup) Do(TrainingTerm.Parse(a));
            Begin(0);
        }

        public LessonStep Step { get { return Done ? null : Chapter.Steps[Index]; } }

        /// <summary>Whether the chapter has shown this yet ("end-turn", "leaders", "buy:StartGold").</summary>
        public bool Unlocked(string what)
        {
            bool on = Array.IndexOf(Chapter.Unlock, what) >= 0;
            for (int i = 0; i <= Index && i < Chapter.Steps.Count; i++)
            {
                if (Array.IndexOf(Chapter.Steps[i].Unlock, what) >= 0) on = true;
                if (Array.IndexOf(Chapter.Steps[i].Close, what) >= 0) on = false;
            }
            return on;
        }

        /// <summary>A line with its numbers filled in from the game: {gold} and {food} come in each turn, {ride} the price
        /// of an attack, {fort} of a fort level, {liking NATION}.</summary>
        public string Fill(string line)
        {
            if (line.IndexOf('{') < 0) return line;
            Game.Income(Game.Player, out int gold, out int food);
            line = line.Replace("{gold}", gold.ToString()).Replace("{food}", food.ToString())
                .Replace("{ride}", Game.AttackFoodCost(Game.Player).ToString()).Replace("{fort}", Game.Rules.FortifyGold.ToString())
                .Replace("{help}", Game.Rules.AllyHelpGold.ToString());
            for (int f = 0; f < Game.FactionCount; f++) line = line.Replace("{liking " + Defs.Map.Factions[f].Id + "}", Game.Relation(Game.Player, f).ToString());
            return line;
        }

        void Begin(int index)
        {
            Index = index;
            Shown = false;
            if (index >= Chapter.Steps.Count) { Index = Chapter.Steps.Count - 1; Done = true; return; }
            foreach (var a in Chapter.Steps[index].Start) Do(TrainingTerm.Parse(a));
            Game.State.Events.Clear();
            start = Game.Save();
            startTurn = savedTurn = Game.State.Turn;
            did.Clear();
            seen = 0;
        }

        // The step's first moment again, as a fresh game over the same numbers.
        void Again()
        {
            var old = Game;
            Game = CampaignGame.Load(Defs.Map, start);
            Game.Lesson = true; Game.Asleep = old.Asleep; Game.LessonSeed = old.LessonSeed;
            Game.State.Events.Clear();
            Repeats++;
            // A long step leaves the dice to the campaign: the turn is the same, its luck is not.
            if (Step.EachTurn) Game.State.Rng = unchecked(Game.State.Rng * 1664525u + (uint)Repeats * 1013904223u) | 1u;
            did.Clear();
            seen = 0;
            Wrong = Step.Wrong.Length > 0 ? Step.Wrong : "Thrown back. Here is the same turn again.";
        }

        /// <summary>Call after every move of the player's. True when the step's result has happened (read <see cref="Step"/>'s
        /// After line, then <see cref="Go"/>).</summary>
        public bool Check()
        {
            if (Done || Shown) return Shown;
            var events = Game.State.Events;
            if (seen > events.Count) seen = 0;
            if (seen < events.Count) Wrong = "";
            for (; seen < events.Count; seen++) Note(events[seen]);
            if (Game.State.Phase == CampaignPhase.Battle) return false;
            var step = Step;
            if (step.EachTurn && Game.State.Turn != savedTurn && Game.Alive(Game.Player) && !(step.Fail.Length > 0 && All(step.Fail))) { start = Game.Save(); savedTurn = Game.State.Turn; did.Clear(); }
            if (All(step.Until)) { Shown = true; return true; }
            bool wantsLoss = Array.Exists(step.Until, t => t.Word == "beaten");
            if ((step.Fail.Length > 0 && All(step.Fail)) || (!wantsLoss && did.Contains("beaten")) || !Game.Alive(Game.Player)) Again();
            return false;
        }

        /// <summary>The result was read: on to the next step.</summary>
        public void Go() { if (Shown) Begin(Index + 1); }

        /// <summary>Ends the player's turn: what the step has marching comes, then the land pays.</summary>
        public void EndTurn()
        {
            if (Done || Shown || Game.State.Phase != CampaignPhase.PlayerTurn) return;
            Game.EndTurn();
            seen = 0; // the round starts the event list afresh
            if (Game.State.Phase != CampaignPhase.PlayerTurn) return;
            foreach (var text in Step.Raids)
            {
                var r = TrainingTerm.Parse(text);
                int t = Defs.Map.Territory(r.Text(0));
                if (Game.Owner(t) != Game.Player) continue;
                did.Add((Game.Raid(Defs.Map.Faction(r.Word), t, r.Int(1)) ? "lost " : "stood ") + r.Text(0));
            }
        }

        void Note(CampaignEvent e)
        {
            int p = Game.Player;
            string place = e.Territory >= 0 ? Defs.Map.Territories[e.Territory].Id : "";
            switch (e.Kind)
            {
                case EventKind.Defended:
                    if (e.Other == p) { did.Add("beaten"); did.Add("beaten " + place); }
                    if (e.Faction == p) did.Add("stood " + place);
                    break;
                case EventKind.Captured: if (e.Other == p) did.Add("lost " + place); break;
                case EventKind.TradeAccepted: did.Add("traded " + Id(e.Faction == p ? e.Other : e.Faction)); break;
                case EventKind.TradeRefused: case EventKind.PactRefused: did.Add("refused " + Id(e.Other)); break;
                case EventKind.HelpRefused: did.Add("refused " + Id(e.Faction)); break;
                case EventKind.HelpGiven: did.Add("helped " + Id(e.Faction)); break;
                case EventKind.Discovered: if (e.Faction == p) did.Add("found " + place); break;
            }
        }

        string Id(int f) { return f < 0 ? "" : Defs.Map.Factions[f].Id; }

        bool All(TrainingTerm[] terms)
        {
            foreach (var t in terms) if (!Holds(t)) return false;
            return true;
        }

        bool Holds(TrainingTerm x)
        {
            int p = Game.Player, f = Defs.Map.Faction(x.Text(0)), t = Defs.Map.Territory(x.Text(0));
            switch (x.Word)
            {
                case "owner": return x.Args.Length < 2 ? Game.Owner(t) == p : Game.Owner(t) == Defs.Map.Faction(x.Text(1));
                case "turns": return Game.State.Turn - startTurn >= x.Int(0, 1);
                case "gold": return Game.Gold(p) >= x.Int(0);
                case "food": return Game.Food(p) >= x.Int(0);
                case "held": return Game.Held(p) >= x.Int(0);
                case "fort": return Game.FortLevel(t) >= x.Int(1, 1);
                case "pact": return Game.StanceOf(p, f) == Stance.Pact;
                case "war": return Game.StanceOf(p, f) == Stance.War;
                case "relation": return Game.Relation(p, f) >= x.Int(1);
                case "gone": return Game.Held(f) == 0;
                default: return did.Contains(x.Args.Length == 0 ? x.Word : x.Word + " " + x.Text(0));
            }
        }

        void Do(TrainingTerm x)
        {
            int f = Defs.Map.Faction(x.Text(0)), t = Defs.Map.Territory(x.Text(0)), p = Game.Player;
            var mine = Game.State.Factions[p];
            switch (x.Word)
            {
                case "own": Game.SetLand(t, x.Args.Length < 2 ? p : Defs.Map.Faction(x.Text(1)), 0); Game.State.Factions[Math.Max(0, Game.Owner(t))].Alive = true; break;
                case "fort": Game.State.Fort[t] = x.Int(1); break;
                case "give": mine.Gold = Math.Max(mine.Gold, x.Int(0)); mine.Food = Math.Max(mine.Food, x.Int(1)); break;
                case "set": mine.Gold = x.Int(0); mine.Food = x.Int(1); break;
                case "purse": Game.State.Factions[f].Gold = x.Int(1); Game.State.Factions[f].Food = x.Int(2); break;
                case "peace": Game.SetBond(f, Stance.Peace, x.Int(1)); break;
                case "war": Game.SetBond(f, Stance.War, x.Int(1, -30)); break;
                case "pact": Game.SetBond(f, Stance.Pact, x.Int(1, 30)); break;
                case "seed": Game.LessonSeed = x.Int(0); break;
                case "rng": Game.State.Rng = (uint)x.Int(0, 1); break;
                case "fresh": Game.Freshen(); break;
                case "awake": Game.Asleep = false; break;
                case "asleep": Game.Asleep = true; break;
            }
        }
    }
}
