namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How the hero AI answers the objectives (called from HeroAi on maps with lanes, after its own scorer). A hero is
    /// steered only when it is doing something calm (in lane, rotating, grouping, in the jungle): fights, retreats,
    /// recalls, heals and defending stay as the scorer chose, and a side whose town is under attack goes home first.
    /// <list type="bullet">
    /// <item>A round being warned or fought: the side's sent heroes (see ObjectiveRounds.PickHeroes) walk to it, spread
    /// round the spot, while their hp is at least contest.minHpPercent. At the wells a hero takes the well its side
    /// does not hold (each hero's first pick alternates between them).</item>
    /// <item>A merchant or a gold strike: the side's nearest hero within contest.eventSeekTiles that is not sent to a
    /// round goes for it.</item>
    /// </list>
    /// </summary>
    public static class ObjectiveAi
    {
        static readonly int[] SpreadX = { 0, 1000, -1000, 0, 0 };
        static readonly int[] SpreadY = { 0, 0, 0, 1000, -1000 };

        public static bool Steer(MatchState s, GameDefs d, HeroState h, Unit hero, HeroMode best, out HeroMode mode, out Vec2i to)
        {
            mode = best;
            to = default(Vec2i);
            var st = s.Objective;
            if (!st.On || ObjectiveDefs.Shipped == null || hero == null || h.Owner < 0 || h.Owner > 1) return false;
            if (best != HeroMode.Lane && best != HeroMode.Rotate && best != HeroMode.Group && best != HeroMode.Jungle) return false;
            if (h.Focus == HeroFocus.Guard) return false;
            if (st.Rotates && TeamCalls.BackingOff(s, h)) return false; // Fall back is an order
            var c = ObjectiveDefs.Shipped.contest;
            if ((long)hero.Hp * 100 < (long)c.minHpPercent * hero.MaxHp) return false;
            if (HeroAi.UnderSiege(s, d, h.Owner, out _)) return false;
            bool sent = (st.Sent[h.Owner] & (1 << h.Slot)) != 0;
            bool round = st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active;
            if (round && sent && st.Zones.Count > 0)
            {
                var o = ObjectiveSystem.Current(s);
                var z = st.Zones[ZoneFor(s, h, hero)];
                to = Spread(z.Pos, h.Slot, c.spreadMilli, o != null ? o.radius : 0);
                mode = HeroMode.Rotate;
                return true;
            }
            var e = RandomEvents.Live(s);
            if (e == null) return false;
            var kind = RandomEvents.KindOf(s, e);
            if (kind != RandomEventKind.Merchant && kind != RandomEventKind.GoldStrike) return false;
            long seek = (long)c.eventSeekTiles * Geo.Tile;
            if (Geo.DistSq(hero.Pos, e.Pos) > seek * seek) return false;
            // Only the side's nearest free hero.
            long mine = Geo.DistSq(hero.Pos, e.Pos);
            int first = Teams.First(s, h.Owner);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                if (slot == h.Slot || (round && (st.Sent[h.Owner] & (1 << slot)) != 0)) continue;
                var mu = ObjectiveSystem.HeroAt(s, first + slot);
                if (mu == null) continue;
                long md = Geo.DistSq(mu.Pos, e.Pos);
                if (md < mine || (md == mine && slot < h.Slot)) return false;
            }
            to = e.Pos;
            mode = HeroMode.Rotate;
            return true;
        }

        // Wells: the well the side does not hold (the nearer when both are not), each sent hero's first pick taking turns.
        static int ZoneFor(MatchState s, HeroState h, Unit hero)
        {
            var zones = s.Objective.Zones;
            if (zones.Count < 2) return 0;
            int rank = 0;
            for (int slot = 0; slot < h.Slot; slot++) if ((s.Objective.Sent[h.Owner] & (1 << slot)) != 0) rank++;
            int pick = rank % zones.Count, other = (pick + 1) % zones.Count;
            if (zones[pick].Owner == h.Owner && zones[other].Owner != h.Owner) return other;
            return pick;
        }

        // A spot round the place for each slot, inside the radius.
        static Vec2i Spread(Vec2i at, int slot, int spread, int radius)
        {
            if (radius > 0 && spread > radius / 2) spread = radius / 2;
            int k = slot % SpreadX.Length;
            return new Vec2i(at.X + (int)((long)SpreadX[k] * spread / 1000), at.Y + (int)((long)SpreadY[k] * spread / 1000));
        }
    }
}
