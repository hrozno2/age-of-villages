using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a living hero is doing and where it heads, decided once a tick by HeroSystem after regeneration. Modes, in
    /// this order: Retreat (hp below the stance's heroRetreatPercent, or already retreating and below
    /// heroReadyPercent); Defend (focus Guard, or a living enemy unit in the own build zone while the hero stands in
    /// it); Fight (combat gave it a target last tick); otherwise Lane. A dead hero is left alone: its mode stays Dead
    /// until it respawns. MovementSystem walks the hero toward its Goal and CombatSystem picks its targets by mode,
    /// stance and focus.
    /// </summary>
    public static class HeroAi
    {
        public static void Decide(MatchState s, GameDefs d, HeroState h)
        {
            var hero = HeroSystem.HeroUnit(s, h.Owner);
            if (hero == null) return;
            h.Mode = ModeOf(s, d, h, hero);
            h.Goal = GoalFor(s, d, h);
        }

        /// <summary>
        /// The target id the hero heads for (see <see cref="Targets"/>): home while retreating, defending or on focus
        /// Guard; for Push and Hunt the enemy town; for Take points the point its town does not own nearest its hall
        /// centre (ties to the lowest id), else the enemy town.
        /// </summary>
        public static int GoalFor(MatchState s, GameDefs d, HeroState h)
        {
            if (h.Mode == HeroMode.Retreat || h.Mode == HeroMode.Defend || h.Focus == HeroFocus.Guard) return Targets.Home(s);
            if (h.Focus == HeroFocus.Points)
            {
                int point = NearestOpenPoint(s, d, h.Owner);
                if (point >= 0) return point;
            }
            return Targets.EnemyTown(s);
        }

        /// <summary>
        /// The indexes into s.Buildings of the standing, complete enemy towers (watchtowers and lane towers) that have
        /// none of the player's own creeps (heroes do not count) within towerRange of their footprint: the towers a
        /// Steady or Careful hero neither fights under nor walks into. A list reused by every call, in building order.
        /// </summary>
        internal static List<int> UnguardedTowers(MatchState s, GameDefs d, int player)
        {
            if (s.HeroAvoid == null) s.HeroAvoid = new List<int>();
            var into = s.HeroAvoid;
            into.Clear();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (b.Owner == player || def.towerDamage <= 0 || !b.Complete || b.Hp <= 0) continue;
                bool covered = false;
                for (int k = 0; k < s.Units.Count && !covered; k++)
                {
                    var c = s.Units[k];
                    covered = c.Owner == player && !c.IsHero && c.Hp > 0 && InTowerRange(d, b, c.Pos);
                }
                if (!covered) into.Add(i);
            }
            return into;
        }

        /// <summary>Whether the point is within towerRange of one of the listed towers' footprints.</summary>
        internal static bool UnderTower(MatchState s, GameDefs d, List<int> towers, Vec2i p)
        {
            for (int i = 0; i < towers.Count; i++)
                if (InTowerRange(d, s.Buildings[towers[i]], p)) return true;
            return false;
        }

        static bool InTowerRange(GameDefs d, Building tower, Vec2i p)
        {
            long range = d.buildings[tower.Def].towerRange;
            return Geo.DistSq(MovementSystem.NearestPoint(d, tower, p), p) <= range * range;
        }

        static HeroMode ModeOf(MatchState s, GameDefs d, HeroState h, Unit hero)
        {
            long hp = (long)hero.Hp * 100;
            if (hp < (long)RetreatPercent(d, h.Stance) * hero.MaxHp
                || (h.Mode == HeroMode.Retreat && hp < (long)d.rules.heroReadyPercent * hero.MaxHp))
                return HeroMode.Retreat;
            if (h.Focus == HeroFocus.Guard) return HeroMode.Defend;
            if (Defence.InZone(s, d, h.Owner, hero.Pos) && Defence.EnemyInZone(s, d, h.Owner, out _)) return HeroMode.Defend;
            return hero.TargetEntityId != 0 ? HeroMode.Fight : HeroMode.Lane;
        }

        // heroRetreatPercent[stance] (Bold, Steady, Careful); 0, never retreating, when the rules leave it out.
        static int RetreatPercent(GameDefs d, HeroStance stance)
        {
            var table = d.rules.heroRetreatPercent;
            int i = (int)stance;
            return table != null && i < table.Count ? table[i] : 0;
        }

        // Index of the capture point the player does not own nearest the centre of its hall, or -1 when it owns all.
        static int NearestOpenPoint(MatchState s, GameDefs d, int player)
        {
            var hall = Defence.HallCentre(s, d, player);
            int best = -1;
            long bestDist = 0;
            for (int i = 0; i < s.Points.Length; i++)
            {
                var p = s.Points[i];
                if (p.Owner == player) continue;
                long dist = Geo.DistSq(hall, Geo.TileCenter(p.Pos));
                if (best >= 0 && (dist > bestDist || (dist == bestDist && p.Id > s.Points[best].Id))) continue;
                best = i; bestDist = dist;
            }
            return best;
        }
    }
}
