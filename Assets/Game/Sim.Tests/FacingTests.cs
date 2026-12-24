using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Playtest: "sometimes heroes walk backwards". The rule the figures turn by (Facing) and what a real match asks of it.
    public class FacingTests
    {
        [Test]
        public void AWalkingFigureFacesItsWalkWhateverItFights()
        {
            // Walking east with the thing it last shot at to the north, to the south-west, dead ahead and behind.
            Assert.AreEqual(FacingLook.Move, Facing.Choose(200, 0, true, 0, 1500));
            Assert.AreEqual(FacingLook.Move, Facing.Choose(200, 0, true, -900, -900));
            Assert.AreEqual(FacingLook.Move, Facing.Choose(200, 0, true, 3000, 0));
            Assert.AreEqual(FacingLook.Move, Facing.Choose(200, 0, true, -3000, 0));
            Assert.AreEqual(FacingLook.Move, Facing.Choose(200, 0, false, 0, 0));
            // The slowest walker in a sandstorm (110 a tick, 70% kept) still counts as walking, on a diagonal too.
            Assert.AreEqual(FacingLook.Move, Facing.Choose(77, 0, true, 0, 1500));
            Assert.AreEqual(FacingLook.Move, Facing.Choose(-55, 55, true, 0, 1500));
        }

        [Test]
        public void AStandingFighterFacesItsTargetAndAShoveDoesNotTurnIt()
        {
            Assert.AreEqual(FacingLook.Target, Facing.Choose(0, 0, true, 800, -300));
            // Pushed back from the enemy by its own creeps (MovementSystem's separation, 40 a pair): it keeps aiming.
            Assert.AreEqual(FacingLook.Target, Facing.Choose(-40, 0, true, 800, 0));
            Assert.AreEqual(FacingLook.Target, Facing.Choose(28, -28, true, 800, 0));
            // The target on top of it gives no direction.
            Assert.AreEqual(FacingLook.Hold, Facing.Choose(0, 0, true, 6, -6));
        }

        [Test]
        public void AnIdleFigureKeepsItsHeadingWhenShovedOrMovedByARecall()
        {
            Assert.AreEqual(FacingLook.Hold, Facing.Choose(0, 0, false, 800, 0));
            Assert.AreEqual(FacingLook.Hold, Facing.Choose(40, 0, false, 0, 0));
            Assert.AreEqual(FacingLook.Hold, Facing.Choose(30000, -12000, false, 0, 0), "a recall is not a walk");
            Assert.AreEqual(FacingLook.Target, Facing.Choose(30000, -12000, true, 500, 0));
        }

        sealed class Seen { public Vec2i At; public int Cooldown; public int FightUntil = int.MinValue; public Vec2i Shot; public bool HasShot; }

        // A Badlands match played by the bots, the heroes watched the way UnitViews watches them (a shot is the
        // cooldown restarting; a fight lasts 16 ticks past a shot and while a target is held with the next blow
        // near). The rule before this fix faced the last shot point unless the walk led straight away from it: this
        // counts how often that put a walking hero more than 60 degrees off its walk, and checks the new rule never does.
        [Test]
        public void InARealMatchWalkingHeroesNeverFaceAwayFromTheirWalk()
        {
            var defs = TestWorld.LoadDefs();
            var session = new MatchSession(MapLayout.Badlands, 3, 5, 0, defs, oldGame: true) { BotPlaysHuman = true };
            var seen = new Dictionary<int, Seen>();
            int walking = 0, oldRuleSideways = 0, shoved = 0;
            for (int i = 0; i < 3000; i++)
            {
                session.Step();
                var s = session.Match.State;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var u = s.Units[k];
                    if (!u.IsHero || u.Hp <= 0) continue;
                    if (!seen.TryGetValue(u.Id, out var v)) { seen[u.Id] = new Seen { At = u.Pos, Cooldown = u.Cooldown }; continue; }
                    long stepX = u.Pos.X - v.At.X, stepY = u.Pos.Y - v.At.Y;
                    v.At = u.Pos;
                    if (u.Cooldown > v.Cooldown && TargetPoint(s, defs, u, out var shot)) { v.Shot = shot; v.HasShot = true; v.FightUntil = s.Tick + 16; }
                    v.Cooldown = u.Cooldown;
                    if (u.TargetEntityId != 0 && u.Cooldown < 5) v.FightUntil = Math.Max(v.FightUntil, s.Tick + 6);
                    bool fighting = s.Tick < v.FightUntil;
                    long toX = (v.HasShot ? v.Shot.X : 0) - u.Pos.X, toY = (v.HasShot ? v.Shot.Y : 0) - u.Pos.Y;
                    long step = stepX * stepX + stepY * stepY;
                    var look = Facing.Choose(stepX, stepY, fighting && v.HasShot, toX, toY);
                    if (step > 0 && step < (long)Facing.StrideMilli * Facing.StrideMilli)
                    {
                        shoved++;
                        Assert.AreNotEqual(FacingLook.Move, look, "a shove turns nobody");
                    }
                    if (step < (long)Facing.StrideMilli * Facing.StrideMilli || step > (long)Facing.JumpMilli * Facing.JumpMilli) continue;
                    walking++;
                    Assert.AreEqual(FacingLook.Move, look, "tick " + s.Tick + ": a walking hero faces its walk");
                    // The old rule: fighting, it faced the shot point (the map's corner before its first shot) unless
                    // the walk led away from it.
                    if (fighting && stepX * toX + stepY * toY >= 0 && toX * toX + toY * toY > 100)
                    {
                        double off = Math.Abs(Math.IEEERemainder(Math.Atan2(toX, toY) - Math.Atan2(stepX, stepY), 2 * Math.PI)) * 180 / Math.PI;
                        if (off > 60) oldRuleSideways++;
                    }
                }
            }
            Assert.Greater(walking, 5000, "the heroes walked");
            Assert.Greater(shoved, 0, "and were shoved while standing");
            Assert.Greater(oldRuleSideways, 20, "the old rule had walking heroes facing more than 60 degrees off their walk");
        }

        static bool TargetPoint(MatchState s, GameDefs d, Unit u, out Vec2i at)
        {
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Id == u.TargetEntityId) { at = s.Units[i].Pos; return true; }
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == u.TargetEntityId) { at = MovementSystem.NearestPoint(d, s.Buildings[i], u.Pos); return true; }
            at = default;
            return false;
        }
    }
}
