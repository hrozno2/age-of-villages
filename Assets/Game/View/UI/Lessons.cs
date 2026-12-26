using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One thing to try in a lesson: what counts (kind, what, amount: <see cref="Lessons.Have"/>) and its words. For the guide
    /// (<see cref="LessonGuide"/>): the buttons to light (the first on screen of a|b|c), the buildings its spot is near, and the town's "front" or "back".</summary>
    [Serializable]
    public class LessonGoal { public string kind, what, title, text, point, near, side; public int amount; }

    /// <summary>Goals that belong together, in any order. Any: of a list of buildings one is enough. Choice: when it is done, the player picks to go on with the list or alone.</summary>
    [Serializable]
    public class LessonChapter { public string title, line; public bool any, choice; public List<LessonGoal> goals; }

    /// <summary>A lesson: an ordinary core-game match of one people and faction, with chapters of goals.</summary>
    [Serializable]
    public class Lesson { public string id, name, race, faction, idea, learn, weak; public List<LessonChapter> chapters; }

    /// <summary>The tutorial and the advanced lessons (defs.json houseRules.stream.lessons), and when a goal is met. Reads the match only.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Lessons
    {
        /// <summary>The tutorial itself; the others are the advanced lessons.</summary>
        public const string First = "first";
        const string WonKey = "lesson.won.";

        // The rules' own reader leaves these out.
        [Serializable] class File { public Rules houseRules; }
        [Serializable] class Rules { public Part stream; }
        [Serializable] class Part { public List<Lesson> lessons; }
        static List<Lesson> all;

        public static List<Lesson> All
        {
            get
            {
                if (all != null) return all;
                var asset = Resources.Load<TextAsset>(DefsLoader.ResourceName);
                return all = JsonUtility.FromJson<File>(asset.text).houseRules.stream.lessons;
            }
        }

        public static Lesson Find(string id) { return All.Find(l => l.id == id); }

        public static bool Won(string id) { return PlayerPrefs.GetInt(WonKey + id, 0) == 1; }
        public static void SetWon(string id) { PlayerPrefs.SetInt(WonKey + id, 1); }

        /// <summary>How much of the goal the match has now; it is met at <see cref="Need"/>. Kinds that only the player's hand can meet give 0 here.</summary>
        public static int Have(MatchState s, GameDefs d, int me, LessonGoal g)
        {
            switch (g.kind)
            {
                case "own": return Owned(s, d, me, g.what);
                case "site": return Sites(s, d, me, g.what);
                case "posts": return Posts(s, d, me, 1, null);
                case "level": return Posts(s, d, me, 2, null);
                case "kinds": var kinds = new HashSet<int>(); Posts(s, d, me, 1, kinds); return kinds.Count;
                case "link": return Links(s, d, me, g.what);
                case "hall": return TownTech.HallTier(s, me);
                case "item": int items = 0; foreach (var h in s.Heroes) if (h.Owner == me) items += h.Items.Count; return items;
                case "towers": int fallen = 0; for (int l = 0; l < Lanes.Count(s.Map); l++) fallen += Stream.FallenTowers(s, d, me, l); return fallen;
                case "roar": return me < s.Peoples.Ruckus.Roars.Length ? s.Peoples.Ruckus.Roars[me] : 0;
                case "gallery": case "bargain": return me < s.HouseRules.Deep.Sides.Length ? s.HouseRules.Deep.Sides[me].Uses : 0;
                case "perk": return BuildBoard.BranchOf(s, me, 0) >= 0 ? 1 : 0;
                case "priority": return s.Buildings.Exists(b => b.Owner == me && b.Priority) ? 1 : 0;
                case "wall": return FortSystem.WallLevel(s, me);
                case "sparks": return Linked(s, d, me);
                case "noon": return LaneSystem.HighNoonSteps(s, d) > 0 ? 1 : 0;
                case "march": return LaneSystem.DeathMarch(s, d) ? 1 : 0;
                case "win": return Sides.Won(s, me) ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>The number that meets the goal; a list of buildings needs each of them, or one where the chapter says any.</summary>
        public static int Need(LessonGoal g, bool any)
        {
            return g.kind == "own" && !any && g.what.Contains(",") ? g.what.Split(',').Length : g.amount;
        }

        // Of one building: how many of them. Of a list: how many different ones.
        static int Owned(MatchState s, GameDefs d, int me, string what)
        {
            var ids = what.Split(',');
            int n = 0;
            foreach (var id in ids)
            {
                int mine = 0;
                foreach (var b in s.Buildings) if (b.Owner == me && b.Hp > 0 && b.Complete && d.buildings[b.Def].id == id) mine++;
                n += ids.Length == 1 ? mine : Math.Min(1, mine);
            }
            return n;
        }

        // Camps of this kind on different fields or veins.
        static int Sites(MatchState s, GameDefs d, int me, string what)
        {
            var points = new HashSet<int>();
            foreach (var b in s.Buildings) if (b.Owner == me && b.Hp > 0 && b.Complete && d.buildings[b.Def].id == what) points.Add(Gathering.PointOf(s, d, b));
            return points.Count;
        }

        static int Posts(MatchState s, GameDefs d, int me, int level, HashSet<int> kinds)
        {
            int n = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || b.Hp <= 0 || !b.Complete || TownTech.Level(s, b) < level || string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit)) continue;
                n++;
                if (kinds != null) kinds.Add(b.Def);
            }
            return n;
        }

        static int Links(MatchState s, GameDefs d, int me, string effect)
        {
            int n = 0;
            foreach (var l in StreamNeighbours.Links(s, d))
                if (l.Works && StreamNeighbours.Pairs(d)[l.Pair].effect == effect && s.Buildings.Exists(b => b.Id == l.A && b.Owner == me)) n++;
            return n;
        }

        static int Linked(MatchState s, GameDefs d, int me)
        {
            int n = 0;
            foreach (var a in s.Buildings) if (a.Owner == me && s.Buildings.Exists(b => StreamAncients.Linked(s, d, a, b))) n++;
            return n;
        }
    }
}
