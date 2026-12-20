using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    // Playtest 4: a hero whose straight walk to its lane was blocked by its own town (a wall and a tower beside it)
    // stepped along the field to its goal, which led another way, then walked straight back: it swung between two
    // tiles for minutes. The fixture is the owner's own match, saved with hero 0 in that corner.
    public class HeroDetourTests
    {
        const string Fixture = "Assets/Game/Sim.Tests/Fixtures/hero-behind-own-wall.sav";

        [Test]
        public void AHeroBlockedOnItsStraightWalkGoesRoundInsteadOfSwingingInPlace()
        {
            var d = TestWorld.LoadDefs();
            d.factions = JsonUtility.FromJson<FactionRules>(File.ReadAllText("Assets/Game/Data/Resources/factions.json"));
            var save = SaveFile.Parse(File.ReadAllText(Fixture));
            var session = SaveFile.Load(save, d, out string error);
            Assert.IsNotNull(session, error + " " + save.LoadReason);
            var s = session.Match.State;
            var h = s.Heroes[0];
            var from = Hero(s, h).Pos;
            Assert.AreEqual(19, from.X / Geo.Tile, "the fixture's hero stands in the corner");
            long far = 0;
            for (int i = 0; i < 60 && Hero(s, h) != null; i++)
            {
                session.Step();
                var u = Hero(s, h);
                if (u == null) break;
                far = Math.Max(far, Math.Abs(u.Pos.X - from.X) + Math.Abs(u.Pos.Y - from.Y));
            }
            Assert.Greater(far, 3 * Geo.Tile, "in six seconds the hero is more than three tiles from where it stood");
        }

        static Unit Hero(MatchState s, HeroState h)
        {
            foreach (var u in s.Units) if (u.Id == h.UnitId) return u;
            return null;
        }
    }
}
