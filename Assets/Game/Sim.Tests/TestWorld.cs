using System.IO;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    public static class TestWorld
    {
        const string DefsPath = "Assets/Game/Data/Resources/defs.json";

        /// <summary>Reads the shipped defs.json. Returns a fresh copy each call, so tests may mutate it.</summary>
        public static GameDefs LoadDefs()
        {
            return JsonUtility.FromJson<GameDefs>(File.ReadAllText(DefsPath));
        }

        /// <summary>A new match on the duel map with the shipped defs.</summary>
        public static Match NewMatch(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.CreateDuel(seed), Seed = seed }, LoadDefs());
        }

        public static void Run(Match m, int ticks)
        {
            for (int i = 0; i < ticks; i++) m.Tick();
        }

        /// <summary>Test-only: adds whole units of each resource straight to the player's stock.</summary>
        public static void Give(Match m, int player, int food, int wood, int gold)
        {
            var p = m.State.Players[player];
            p.Food += food * 1000;
            p.Wood += wood * 1000;
            p.Gold += gold * 1000;
        }

        /// <summary>Test-only: adds a finished building at (x, y), bypassing cost, placement rules and the builder.</summary>
        public static Building CompleteBuilding(Match m, int player, string id, int x, int y)
        {
            var s = m.State;
            int defIndex = DefIndex.Building(m.Defs, id);
            if (defIndex < 0) throw new System.ArgumentException("unknown building id '" + id + "'");
            var def = m.Defs.buildings[defIndex];
            var b = new Building
            {
                Id = s.NextEntityId++,
                Owner = player,
                Def = defIndex,
                Origin = new TilePos(x, y),
                Hp = def.hp,
                BuildProgress = def.buildTicks,
                Complete = true,
            };
            s.Buildings.Add(b);
            s.Occupancy.Set(b, def);
            return b;
        }
    }
}
