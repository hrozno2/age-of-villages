using System;

namespace AgeOfVillages.Sim
{
    /// <summary>The restless dead: a fallen soldier of either side lies still for a moment and gets up once more, with a part of its health.</summary>
    public static class BattleDead
    {
        /// <summary>Whether this soldier fell once already.</summary>
        public static bool Risen(MatchState s, Unit u) { return s.Mission != null && s.Mission.Twist.Risen.Contains(u.Id); }

        internal static void UnitDied(MatchState s, GameDefs d, Unit dead)
        {
            if (!BattleTwists.Has(s, BattleTwist.Dead) || s.Mission.Twist.Risen.Remove(dead.Id)) return;
            var stand = StreamLastStand.Side(s, dead.Owner);
            if (StreamLastStand.Ghost(s, dead) || (stand != null && stand.Buff && StreamRaces.Is(s, d, dead.Owner, StreamRaces.Hag))) return; // the Hag Covens' own ghosts
            s.Mission.Twist.Fallen.Add(new Fallen
            {
                Owner = dead.Owner, Lane = dead.Lane, Def = dead.Def, At = dead.Pos, MaxHp = dead.MaxHp, Damage = dead.Damage, Cooldown = dead.CooldownTicks,
                Due = s.Tick + BattleTwists.Rules(d).deadTicks,
            });
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var t = s.Mission.Twist;
            for (int i = 0; i < t.Fallen.Count; i++)
            {
                var f = t.Fallen[i];
                if (s.Tick < f.Due) continue;
                var u = new Unit
                {
                    Id = s.NextEntityId++, Owner = f.Owner, Def = f.Def, Slot = -1, Lane = f.Lane, Pos = f.At, MaxHp = f.MaxHp, PlainMaxHp = f.MaxHp,
                    Damage = f.Damage, PlainDamage = f.Damage, CooldownTicks = f.Cooldown, Hp = Math.Max(1, f.MaxHp * BattleTwists.Rules(d).deadPercent / 100),
                };
                s.Units.Add(u);
                t.Risen.Add(u.Id);
                t.Fallen.RemoveAt(i--);
            }
        }

        /// <summary>The risen do not take the places of the town's living soldiers.</summary>
        internal static void Count(MatchState s, int[] alive)
        {
            if (s.Mission == null || s.Mission.Twist.Risen.Count == 0) return;
            foreach (var u in s.Units) if (u.Hp > 0 && u.Owner >= 0 && u.Owner < alive.Length && Risen(s, u)) alive[u.Owner]--;
        }
    }
}
