using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's heroes made visible: each hero's area attack as its own burst over the circle it struck, the
    /// Sapper's charges going off, and the charges our own side has buried (the enemy's stay hidden).
    /// </summary>
    public sealed partial class HeroEffects
    {
        static readonly Color Smoke = new Color(0.55f, 0.85f, 0.35f);
        static readonly Color Earth = new Color(0.72f, 0.56f, 0.38f);
        static readonly Color DustBrown = new Color(0.5f, 0.37f, 0.24f, 0.8f);
        static readonly Color DustHaze = new Color(0.46f, 0.35f, 0.24f, 0.55f);
        static readonly Color DustSlash = new Color(0.55f, 0.42f, 0.28f, 0.6f);
        static readonly Color Rage = new Color(1f, 0.35f, 0.05f, 0.7f), Sap = new Color(0.1f, 0.95f, 0.2f);
        int streamSeen = -1, peoplesBeat = -1;

        void StreamSync(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            if (st == null || !Sim.Stream.On(s)) return;
            if (s.Tick / 10 != peoplesBeat) { peoplesBeat = s.Tick / 10; PeoplesBeat(s, d); }
            if (streamSeen < 0 || streamSeen > st.Total) streamSeen = st.Total; // a new match or a load: nothing old again
            for (; streamSeen < st.Total; streamSeen++)
            {
                if (streamSeen < st.Dropped) continue;
                var e = st.Events[streamSeen - st.Dropped];
                if (e.Kind == HouseRuleEventKind.Neighbour) { NeighbourEvent(d, e); continue; }
                if (e.Kind == HouseRuleEventKind.Roar) { Roar(s, d, e.Player); continue; }
                if (e.Kind != HouseRuleEventKind.HeroArea && e.Kind != HouseRuleEventKind.TrapBlast && e.Kind != HouseRuleEventKind.ScrapBlast) continue;
                var at = WorldGround.On(WorldSpace.FromMilli(e.At));
                if (!FogOfWar.Sees(at)) continue;
                if (e.Kind == HouseRuleEventKind.TrapBlast) { TrapBlast(at, d.houseRules.stream.heroTrap.radius / (float)Geo.Tile); continue; }
                if (e.Kind == HouseRuleEventKind.ScrapBlast) { TrapBlast(at, e.Gold / (float)Geo.Tile); continue; } // Orcs: a machine went off
                var h = e.Hero >= 0 && e.Hero < s.Heroes.Length ? s.Heroes[e.Hero] : null;
                var a = h != null ? StreamHeroes.AreaOf(d, h.Def) : null;
                if (a == null) continue;
                var hu = HeroSystem.HeroUnit(s, h);
                UnitView cv = null;
                if (hu != null && units != null) units.TryGet(hu.Id, out cv);
                Area(a.look, e.Player, cv, at, a.radius / (float)Geo.Tile);
            }
        }

        // Good neighbours: a first hit goes off, soldiers come out of the door together, the peddler leaves a chest.
        void NeighbourEvent(GameDefs d, HouseRuleEvent e)
        {
            var at = WorldGround.On(WorldSpace.FromMilli(e.At));
            if (!FogOfWar.Sees(at)) return;
            var p = StreamNeighbours.Pairs(d)[e.Gold];
            float reach = Mathf.Max(0.7f, p.radius / (float)Geo.Tile);
            bool blast = p.effect == StreamNeighbours.FirstBlast;
            if (blast || p.effect == StreamNeighbours.FirstStun)
            {
                var c = NeighbourView.Gift(d, 1 << e.Gold);
                effects.Flash(at + Vector3.up * 0.5f, reach, c);
                effects.Ring(at, reach, c);
                if (blast) effects.Debris(at, 0.5f, 5); else effects.Dust(at, 0.5f, 4);
                return;
            }
            effects.Dust(at, 0.7f, 5);
            effects.Rays(at + Vector3.up * 0.2f, 1.4f, HudArt.Brass);
            if (e.Player != runner.HumanPlayer || p.when == StreamNeighbours.Sent) return; // every third soldier: seen, not said
            StrongerMarks.Over(at, p.effect == StreamNeighbours.Gold ? "+" + p.amount + " gold" : p.name);
        }

        static bool TrainsSoldiers(GameDefs d, Building b) { return b.Complete && b.Hp > 0 && !string.IsNullOrEmpty(d.buildings[b.Def].unlocksUnit); }

        static Vector3 Middle(GameDefs d, Building b) { return WorldGround.On(WorldSpace.FromMilli(StreamElves.Middle(d, b.Def, b.Origin))); }

        // An orc town begins to roar: one burst of red smoke over each of its soldier buildings.
        void Roar(MatchState s, GameDefs d, int owner)
        {
            foreach (var b in s.Buildings)
            {
                if (b.Owner != owner || !TrainsSoldiers(d, b)) continue;
                var at = Middle(d, b);
                if (!FogOfWar.Sees(at)) continue;
                effects.Ring(at, 2.2f, Rage, 0.9f);
                effects.Fog(at + Vector3.up * 1.6f, 0.6f, 3, Rage);
            }
        }

        // Once a second: one red cloud over each soldier building of a roaring orc town (over the roofs, or the houses hide
        // it) while the roar lasts, and a rising glow on each soldier an elf Grove heals.
        void PeoplesBeat(MatchState s, GameDefs d)
        {
            foreach (var b in s.Buildings)
            {
                if (!b.Complete || b.Hp <= 0) continue;
                bool rage = RuckusSystem.Roaring(s, b.Owner) && TrainsSoldiers(d, b);
                if (!rage && !StreamElves.IsGrove(d, b.Def)) continue;
                var at = Middle(d, b);
                if (!FogOfWar.Sees(at)) continue;
                if (rage) { effects.Fog(at + Vector3.up * 1.6f, 0.6f, 1, Rage); continue; }
                float reach = StreamElves.Rules(d).healReach / (float)Geo.Tile;
                foreach (var u in s.Units)
                {
                    if (u.Owner != b.Owner || u.IsHero || u.Hp <= 0 || u.Hp >= u.MaxHp) continue;
                    var feet = WorldGround.On(WorldSpace.FromMilli(u.Pos));
                    if ((feet - at).sqrMagnitude <= reach * reach) effects.Heal(feet, 1f, Sap);
                }
            }
        }

        /// <summary>Shows a hero's area attack of this look (shots, flash, spark, blast, dust, smoke) over a circle: for the match, previews and tests.</summary>
        public void Area(string look, int owner, UnitView caster, Vector3 at, float radius)
        {
            var from = caster != null ? caster.Muzzle : at + Vector3.up * 1.2f;
            if (caster != null) caster.Attacked(at, !FigureStyle.IsRanged(caster.Weapon));
            float r = Mathf.Max(1f, radius);
            int n = Mathf.Clamp(Mathf.RoundToInt(r * 3f), 6, points.Length);
            for (int k = 0; k < n; k++)
            {
                var off = Random.insideUnitCircle * r;
                points[k] = Ground(at + new Vector3(off.x, 0f, off.y)) + Vector3.up * 0.5f;
            }
            switch (look)
            {
                case "shots":
                    for (int k = 0; k < n; k++)
                    {
                        float delay = k * 0.035f;
                        effects.Shot(from, points[k], CombatEffects.Kind.Bullet, Gold, delay);
                        effects.Spark(points[k], 0.4f, Gold, delay + 0.08f);
                        effects.Puff(Ground(points[k]), 0.3f, 2, Earth, delay + 0.08f);
                    }
                    effects.Muzzle(from, at, 0.6f, Gold, 0f, CombatEffects.HeroSmoke);
                    effects.Ring(at, r, Gold, 0.6f);
                    effects.GroundLight(at, r, Gold, 0.5f);
                    break;
                case "flash":
                    effects.Pillar(at, 5f, Hymn, 0.8f);
                    effects.Flash(at + Vector3.up * 1.2f, r * CombatEffects.AreaGlow, Color.white);
                    effects.Rays(at, r, Hymn, 0.8f);
                    effects.Ring(at, r, Hymn, 0.8f);
                    effects.GroundLight(at, r * CombatEffects.AreaGlow, Hymn, 1f);
                    for (int k = 0; k < n; k += 2) effects.Spark(points[k], 0.5f, Hymn, 0.1f + k * 0.02f);
                    break;
                case "spark":
                    effects.Spark(at + Vector3.up * 1.2f, 1.4f, Palette.Electric);
                    for (int k = 0; k < n; k++)
                    {
                        effects.Shot(at + Vector3.up * 1.2f, points[k], CombatEffects.Kind.Arc, Palette.Electric, k * 0.03f);
                        effects.Flash(points[k], 0.5f, Palette.Electric, k * 0.03f);
                    }
                    effects.Ring(at, r, Palette.Electric, 0.6f);
                    effects.GroundLight(at, r, Palette.Electric, 0.6f);
                    break;
                case "blast":
                    effects.Dynamite(from + Vector3.up * 0.2f, at, r, 0.5f); // with its ring, smoke and scorch
                    for (int k = 0; k < n; k += 2) effects.Spark(points[k], 0.7f, Blast, 0.5f + k * 0.015f);
                    effects.Debris(at + Vector3.up * 0.3f, 0.8f, 16);
                    break;
                case "dust":
                    // Earthy, not a white cloud: a low brown haze, brown puffs where hooves strike, dull tan slashes.
                    effects.EdgeFog(at + Vector3.up * 0.4f, r, DustHaze);
                    effects.Ring(at, r, DustBrown, 0.7f);
                    for (int k = 0; k < n; k++)
                    {
                        effects.Puff(Ground(points[k]), 0.45f, 2, DustBrown, k * 0.04f);
                        if (k % 2 == 0) effects.Slash(points[k], DustSlash, k * 0.04f);
                    }
                    break;
                case "smoke":
                    effects.Vial(from, at, 0.4f);
                    effects.EdgeFog(at + Vector3.up * 0.5f, r, new Color(Smoke.r, Smoke.g, Smoke.b, 0.75f), 0.4f);
                    effects.Ring(at, r, Smoke, 0.8f, 0.4f);
                    effects.GroundLight(at, r, Smoke, 0.9f, 0.4f);
                    for (int k = 0; k < n; k += 2) effects.Puff(Ground(points[k]), 0.4f, 2, Smoke, 0.45f + k * 0.02f);
                    break;
                default:
                    effects.Ring(at, r, Palette.Team(owner), 0.7f);
                    effects.Flash(at + Vector3.up, r * 0.5f, Palette.Team(owner));
                    break;
            }
        }

        /// <summary>A charge going off: a flash, a ring out to its reach, earth and smoke thrown up.</summary>
        public void TrapBlast(Vector3 at, float radius)
        {
            float r = Mathf.Max(1f, radius);
            effects.Flash(at + Vector3.up * 0.5f, r * 0.7f, Blast);
            effects.Spark(at + Vector3.up * 0.4f, 1.4f, Blast);
            effects.Ring(at, r, Blast, 0.6f);
            effects.Debris(at + Vector3.up * 0.2f, 0.7f, 14);
            effects.Dust(at, 1.2f, 10);
            effects.EdgeFog(at + Vector3.up * 0.8f, r, new Color(0.3f, 0.26f, 0.24f, 0.8f), 0.1f);
            effects.Scorch(at, r * 0.6f);
        }

        // Our own side's charges: a faint ring on the ground and a slow spark, so we know where they lie.
        void StreamMarks(Match m, float now, Vector3 right, Vector3 up)
        {
            var s = m.State;
            if (s.HouseRules == null || s.HouseRules.Traps.Count == 0) return;
            float reach = m.Defs.houseRules.stream.heroTrap.trigger / (float)Geo.Tile;
            for (int i = 0; i < s.HouseRules.Traps.Count; i++)
            {
                var k = s.HouseRules.Traps[i];
                if (Sides.Hostile(s, k.Owner, runner.HumanPlayer)) continue; // the enemy's are hidden
                var at = WorldGround.On(WorldSpace.FromMilli(k.Pos));
                float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3f + i);
                Ring(glow, at, Mathf.Max(0.5f, reach) * (0.9f + pulse * 0.1f), 0.05f, new Color(0.45f, 0.2f, 0.06f, 0.55f), 16);
                marks.Billboard(at + Vector3.up * 0.15f, right * 0.12f, up * 0.12f, (Color32)new Color(1f, 0.45f, 0.15f, 0.4f + 0.5f * pulse));
            }
        }
    }
}
