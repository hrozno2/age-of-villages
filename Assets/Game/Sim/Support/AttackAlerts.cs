using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Playtest: "for towers or buildings under attack, a minimap alert on that location should show up. I've had
    /// towers fall and not noticed". Watches one player's buildings and says which of them the map should flag: a
    /// building that lost health since the last look (at most once every <see cref="QuietTicks"/> for each building,
    /// so a long siege keeps flagging it without flickering), and a building that fell while it was being hit (always,
    /// whatever was flagged before). Health lost to the weather turning is not an attack. It reads the state and never changes it; the HUD keeps one and asks it every
    /// frame (a look within the same tick does nothing). Nothing is allocated once every building has been seen.
    /// </summary>
    public sealed class AttackAlerts
    {
        /// <summary>A building is not flagged again within this many ticks of its last flag (8 s).</summary>
        public const int QuietTicks = 80;
        /// <summary>A building that goes within this many ticks of its last hit fell to the enemy (3 s).</summary>
        public const int FellTicks = 30;

        /// <summary>A building counts as under attack for this long after its last hit (4 s).</summary>
        public const int HeldTicks = 40;

        public struct Alert
        {
            public int BuildingId, Def;
            public TilePos Origin;
            /// <summary>The building is gone (its last flag); false while it still stands.</summary>
            public bool Fell;
        }

        sealed class Seen
        {
            public int Hp, Def, Stamp, FlaggedAt, HitAt;
            public TilePos Origin;
        }

        readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        readonly List<Alert> raised = new List<Alert>();
        readonly List<int> gone = new List<int>();
        MatchState boundTo;
        int player = -1, lastTick = -1, stamp, weatherPercent;

        /// <summary>The flags the last <see cref="Scan"/> raised.</summary>
        public int Count { get { return raised.Count; } }
        public Alert this[int i] { get { return raised[i]; } }
        /// <summary>Flags raised since the match was first looked at.</summary>
        public int Total { get; private set; }

        /// <summary>The buildings under attack now, as of the last <see cref="Scan"/>.</summary>
        public void UnderAttack(List<Alert> into)
        {
            into.Clear();
            foreach (var kv in seen)
                if (kv.Value.HitAt != int.MinValue && lastTick - kv.Value.HitAt <= HeldTicks) into.Add(new Alert { BuildingId = kv.Key, Def = kv.Value.Def, Origin = kv.Value.Origin });
        }

        /// <summary>Looks at the player's buildings; returns how many flags this look raised (read them by index).</summary>
        public int Scan(MatchState s, int forPlayer)
        {
            raised.Clear();
            if (s == null) return 0;
            if (s != boundTo || forPlayer != player || s.Tick < lastTick)
            {
                // Another match, another seat, or a match loaded from earlier: start over, flagging nothing.
                boundTo = s; player = forPlayer; lastTick = -1; Total = 0;
                seen.Clear();
            }
            if (s.Tick == lastTick) return 0;
            bool first = lastTick < 0;
            lastTick = s.Tick;
            // The weather turning (a blizzard ending) rescales every building's health down: not an attack.
            int percent = WeatherSystem.BuildingHpPercent(s);
            bool rescaled = !first && percent != weatherPercent;
            weatherPercent = percent;
            stamp++;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != forPlayer || b.Hp <= 0) continue;
                if (!seen.TryGetValue(b.Id, out var was))
                {
                    seen.Add(b.Id, new Seen { Hp = b.Hp, Def = b.Def, Origin = b.Origin, Stamp = stamp, FlaggedAt = int.MinValue, HitAt = int.MinValue });
                    continue;
                }
                was.Stamp = stamp;
                if (b.Hp < was.Hp && !rescaled)
                {
                    was.HitAt = s.Tick;
                    if (was.FlaggedAt == int.MinValue || s.Tick - was.FlaggedAt >= QuietTicks)
                    {
                        was.FlaggedAt = s.Tick;
                        raised.Add(new Alert { BuildingId = b.Id, Def = b.Def, Origin = b.Origin });
                    }
                }
                was.Hp = b.Hp;
            }
            if (first) return 0;
            // Gone since the last look: flagged when it went while under fire (the last blow never shows as lost
            // health on a building that is no longer there).
            gone.Clear();
            foreach (var kv in seen) if (kv.Value.Stamp != stamp) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++)
            {
                var was = seen[gone[i]];
                seen.Remove(gone[i]);
                if (was.HitAt != int.MinValue && s.Tick - was.HitAt <= FellTicks)
                    raised.Add(new Alert { BuildingId = gone[i], Def = was.Def, Origin = was.Origin, Fell = true });
            }
            Total += raised.Count;
            return raised.Count;
        }
    }
}
