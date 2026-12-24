using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Races round: one race's text and its single trait. Every number is a percent added; 0 changes nothing.</summary>
    [Serializable]
    public sealed class RaceDef
    {
        public string id, name, blurb, traitName, traitText;
        /// <summary>The view offers this race only once the campaign has unlocked it; the rules do not look at it.</summary>
        public bool locked;
        /// <summary>What the setup says on the race's card while it is locked.</summary>
        public string lockedText;
        /// <summary>The core game: one line in the message list at the start, on what this people does.</summary>
        public string tip;
        /// <summary>Percent added to the max health of the town's buildings.</summary>
        public int buildingHpPercent;
        /// <summary>Percent added to the health of the fighters the town sends out in waves.</summary>
        public int fighterHpPercent;
        /// <summary>Percent added to the experience the town's heroes earn.</summary>
        public int heroXpPercent;
        /// <summary>Gold the town gets when one of its wave fighters falls (see <see cref="Bargains"/>).</summary>
        public int fallenGold;
        /// <summary>Names the view may give this race's heroes.</summary>
        public List<string> heroNames;
    }

    /// <summary>Races round: the "races" block of defs.json. A missing block means everyone is human, as before.</summary>
    [Serializable]
    public sealed class RaceRules
    {
        public List<RaceDef> races;
    }

    /// <summary>
    /// Races round (Vitroseau). Each player may play a race (MatchSetup.Races); a player with none, or with a race whose
    /// trait numbers are all 0 (Humans), plays exactly as before, and a match where nobody has a trait adds nothing to
    /// the checksum. A race is a look, names and one trait; the trait acts through three hooks: building max health
    /// (TownTech.MaxHp), wave fighters' health (WaveSystem) and heroes' experience (HeroRewards.AddXp).
    /// </summary>
    public static class RaceSystem
    {
        /// <summary>Called at the end of CreateState: records each player's race.</summary>
        public static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            s.Races = new int[0];
            if (setup == null || setup.Races == null || d.races == null || d.races.races == null) return;
            var of = new int[s.Players.Length];
            bool any = false, core = (HouseRules.Read(d, setup.HouseRules) & HouseRule.Stream) != 0; // the core game's peoples are more than a trait (StreamRaces)
            for (int p = 0; p < of.Length; p++)
            {
                of[p] = p < setup.Races.Length ? Index(d, setup.Races[p]) : -1;
                any |= of[p] >= 0 && (core ? setup.Races[p] != StreamRaces.Human : HasTrait(d.races.races[of[p]]));
            }
            if (any) s.Races = of;
        }

        /// <summary>The index of the race with this id, or -1.</summary>
        public static int Index(GameDefs d, string id)
        {
            if (id == null || d.races == null || d.races.races == null) return -1;
            for (int i = 0; i < d.races.races.Count; i++) if (d.races.races[i] != null && d.races.races[i].id == id) return i;
            return -1;
        }

        static bool HasTrait(RaceDef r) { return r != null && (r.buildingHpPercent != 0 || r.fighterHpPercent != 0 || r.heroXpPercent != 0 || r.fallenGold != 0); }

        /// <summary>The player's race when it changes anything, or null.</summary>
        public static RaceDef Def(MatchState s, GameDefs d, int player)
        {
            if (s.Races == null || player < 0 || player >= s.Races.Length || d.races == null) return null;
            int i = s.Races[player];
            return i < 0 ? null : d.races.races[i];
        }

        // The race whose trait counts: none in the core game, where a people is its mechanic and its builds.
        static RaceDef Trait(MatchState s, GameDefs d, int player) { return Stream.On(s) ? null : Def(s, d, player); }

        /// <summary>The percent the owner's race adds to the building's max health.</summary>
        public static int BuildingHpPercent(MatchState s, GameDefs d, Building b)
        {
            var r = Trait(s, d, b.Owner);
            return r == null ? 0 : r.buildingHpPercent;
        }

        /// <summary>A wave fighter just fielded: its health with its race's change in it.</summary>
        public static void Spawned(MatchState s, GameDefs d, Unit u)
        {
            var r = Trait(s, d, u.Owner);
            if (r == null || r.fighterHpPercent == 0) return;
            u.PlainMaxHp = Math.Max(1, Scale(u.PlainMaxHp, r.fighterHpPercent));
            u.MaxHp = Math.Max(1, Scale(u.MaxHp, r.fighterHpPercent));
            u.Hp = u.MaxHp;
        }

        /// <summary>The experience a hero earns with its race's change in it.</summary>
        public static int Xp(MatchState s, GameDefs d, HeroState h, int xp)
        {
            var r = Trait(s, d, h.Owner);
            return r == null || r.heroXpPercent == 0 ? xp : Scale(xp, r.heroXpPercent);
        }

        static int Scale(int value, int percent)
        {
            long v = (long)value * (100 + percent) / 100;
            return v < 0 ? 0 : (int)v;
        }

        /// <summary>Who plays which race; nothing when no player has a trait.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            if (s.Races == null || s.Races.Length == 0) return;
            h.Add(s.Races.Length);
            for (int i = 0; i < s.Races.Length; i++) h.Add(s.Races[i]);
        }
    }
}
