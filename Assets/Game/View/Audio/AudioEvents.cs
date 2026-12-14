using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One sound to play: where (world position) and whether it is heard everywhere.</summary>
    public struct AudioEvent
    {
        public Sound Sound;
        public Vector3 Pos;
        public bool Global;
        /// <summary>A small number from the source's id, so jitter and pitch differ per voice but replay the same.</summary>
        public int Seed;
    }

    /// <summary>
    /// Turns what changed in a tick into sounds, by the same signals the views and the match log read: a unit's or a
    /// tower's cooldown restarting (a shot), units gone (a fall), buildings new / finished / gone, hero modes (death,
    /// respawn), levels and ability cooldowns, a wave's countdown resetting, High noon steps, the Thunderbird's camp
    /// rising and its kills, and the end of the match. Reads the state only.
    /// </summary>
    public sealed class AudioEvents
    {
        struct UnitSeen { public int Cooldown, Stamp; public Vector3 Pos; public bool Hero; }
        struct BuildingSeen { public bool Complete; public int Cooldown, Stamp, Def; public Vector3 Pos; }

        readonly AudioTuning tuning;
        readonly Dictionary<int, UnitSeen> units = new Dictionary<int, UnitSeen>();
        readonly Dictionary<int, BuildingSeen> buildings = new Dictionary<int, BuildingSeen>();
        readonly List<int> stale = new List<int>();
        HeroMode[] mode = new HeroMode[0];
        int[] level = new int[0], abilityCd = new int[0], countdown = new int[0];
        bool[] campUp = new bool[0];
        int highNoon, bossKills, stamp;
        bool ended;
        public int HumanPlayer;

        public AudioEvents(AudioTuning tuning) { this.tuning = tuning; }

        /// <summary>Takes the match as it is now as the baseline: nothing already there makes a sound.</summary>
        public void Reset(Match m, int humanPlayer)
        {
            HumanPlayer = humanPlayer;
            units.Clear(); buildings.Clear();
            var s = m.State; var d = m.Defs;
            stamp = 0;
            foreach (var u in s.Units) units[u.Id] = new UnitSeen { Cooldown = u.Cooldown, Pos = WorldSpace.FromMilli(u.Pos), Hero = u.IsHero };
            foreach (var b in s.Buildings) buildings[b.Id] = new BuildingSeen { Complete = b.Complete, Cooldown = b.Cooldown, Def = b.Def, Pos = Centre(d, b) };
            mode = new HeroMode[s.Heroes.Length]; level = new int[s.Heroes.Length]; abilityCd = new int[s.Heroes.Length];
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                mode[i] = s.Heroes[i].Mode; level[i] = s.Heroes[i].Level;
                abilityCd[i] = i < s.Team.Heroes.Length ? s.Team.Heroes[i].AbilityCooldown : 0;
            }
            countdown = new int[s.Players.Length];
            for (int p = 0; p < countdown.Length; p++) countdown[p] = s.Players[p].WaveCountdown;
            campUp = new bool[s.Lane.Camps.Length];
            for (int c = 0; c < campUp.Length; c++) campUp[c] = s.Lane.Camps[c].Up;
            highNoon = LaneSystem.HighNoonSteps(s, d);
            bossKills = BossKills(s);
            ended = s.Winner != Winner.None;
        }

        static int BossKills(MatchState s)
        {
            int n = 0;
            if (s.Lane.BossKills != null) foreach (var k in s.Lane.BossKills) n += k;
            return n;
        }

        static Vector3 Centre(GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            return WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
        }

        void Add(List<AudioEvent> into, Sound sound, Vector3 pos, bool global, int seed)
        {
            into.Add(new AudioEvent { Sound = sound, Pos = pos, Global = global || !tuning.For(sound).spatial, Seed = seed });
        }

        /// <summary>The weapon sound of a unit by its def id, else by its stats: splash zaps, short range hits, long range a rifle.</summary>
        public Sound WeaponOf(UnitDef def)
        {
            if (tuning.Weapon(def.id, out var s)) return s;
            if (def.splashRadius > 0) return Sound.ShotZap;
            if (def.range <= 1500) return Sound.Melee;
            return def.range >= 4000 ? Sound.ShotRifle : Sound.ShotPistol;
        }

        /// <summary>Appends this tick's sounds. Call once after every tick.</summary>
        public void Collect(Match m, List<AudioEvent> into)
        {
            var s = m.State; var d = m.Defs;
            stamp++;

            // Units: shots and blows from a restarted cooldown, falls from units gone.
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                var at = WorldSpace.FromMilli(u.Pos);
                if (units.TryGetValue(u.Id, out var seen) && u.Cooldown > seen.Cooldown)
                {
                    var def = UnitStats.Of(s, d, u);
                    var sound = WeaponOf(def);
                    Add(into, sound, at, false, u.Id);
                    if (sound != Sound.ThunderbirdCry && buildings.TryGetValue(u.TargetEntityId, out var tb))
                        Add(into, Sound.ImpactWood, tb.Pos, false, u.Id + 7);
                }
                units[u.Id] = new UnitSeen { Cooldown = u.Cooldown, Stamp = stamp, Pos = at, Hero = u.IsHero };
            }
            stale.Clear();
            foreach (var kv in units) if (kv.Value.Stamp != stamp) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                var gone = units[id];
                units.Remove(id);
                if (!gone.Hero) Add(into, Sound.UnitDown, gone.Pos, false, id);
            }

            // Buildings: placed, finished, gone; towers firing.
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                bool had = buildings.TryGetValue(b.Id, out var seen);
                var pos = had ? seen.Pos : Centre(d, b);
                if (!had && !b.Complete) Add(into, Sound.BuildingPlaced, pos, false, b.Id);
                if (had && !seen.Complete && b.Complete) Add(into, Sound.BuildingFinished, pos, false, b.Id);
                if (def.towerDamage > 0 && had && b.Cooldown > seen.Cooldown)
                {
                    Sound shot;
                    if (b.Powered) shot = Sound.TowerZap;
                    else if (!tuning.Tower(def.id, out shot)) shot = Sound.TowerShot;
                    var top = pos + Vector3.up * 2f;
                    Add(into, shot, top, false, b.Id);
                }
                buildings[b.Id] = new BuildingSeen { Complete = b.Complete, Cooldown = b.Cooldown, Def = b.Def, Stamp = stamp, Pos = pos };
            }
            stale.Clear();
            foreach (var kv in buildings) if (kv.Value.Stamp != stamp) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                var gone = buildings[id];
                buildings.Remove(id);
                var def = d.buildings[gone.Def];
                Add(into, def.laneTier > 0 ? Sound.TowerFell : Sound.BuildingDestroyed, gone.Pos, false, id);
            }

            // Heroes.
            for (int i = 0; i < s.Heroes.Length && i < mode.Length; i++)
            {
                var h = s.Heroes[i];
                var hu = HeroSystem.HeroUnit(s, h);
                var at = hu != null ? WorldSpace.FromMilli(hu.Pos) : Vector3.zero;
                bool ours = h.Owner == HumanPlayer;
                if (h.Mode != mode[i])
                {
                    if (h.Mode == HeroMode.Dead) Add(into, Sound.HeroDeath, at, ours, 1000 + i);
                    else if (mode[i] == HeroMode.Dead) Add(into, Sound.HeroRespawn, at, ours, 1000 + i);
                    mode[i] = h.Mode;
                }
                if (h.Level > level[i]) { if (h.Level > 1) Add(into, Sound.LevelUp, at, false, 1100 + i); level[i] = h.Level; }
                if (i < s.Team.Heroes.Length)
                {
                    int cd = s.Team.Heroes[i].AbilityCooldown;
                    if (cd > abilityCd[i])
                    {
                        var hd = d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def] : null;
                        if (hd != null && hd.ability != null && tuning.Ability(hd.ability.kind, out var cast)) Add(into, cast, at, false, 1200 + i);
                        else Add(into, Sound.AbilityBurst, at, false, 1200 + i);
                    }
                    abilityCd[i] = cd;
                }
            }

            // Waves: the human's horn is heard everywhere, the enemy's at its hall.
            for (int p = 0; p < s.Players.Length && p < countdown.Length; p++)
            {
                int now = s.Players[p].WaveCountdown;
                if (now > countdown[p])
                {
                    var halls = s.Map.TownHalls;
                    var at = halls != null && p < halls.Length ? WorldSpace.TileCenter(halls[p]) : Vector3.zero;
                    Add(into, Sound.WaveHorn, at, p == HumanPlayer, 1300 + p);
                }
                countdown[p] = now;
            }

            // The Thunderbird: a cry when its camp rises, thunder when it is brought down.
            for (int c = 0; c < campUp.Length && c < s.Lane.Camps.Length; c++)
            {
                bool up = s.Lane.Camps[c].Up;
                if (up && !campUp[c] && Camps.IsBoss(s, d, c)) Add(into, Sound.ThunderbirdCry, WorldSpace.TileCenter(s.Lane.Camps[c].Pos), true, 1400 + c);
                campUp[c] = up;
            }
            int kills = BossKills(s);
            if (kills > bossKills) Add(into, Sound.Thunder, Vector3.zero, true, 1500);
            bossKills = kills;

            int noon = LaneSystem.HighNoonSteps(s, d);
            if (noon > highNoon) Add(into, Sound.HighNoonBell, Vector3.zero, true, 1600 + noon);
            highNoon = noon;

            if (s.Winner != Winner.None && !ended) { ended = true; Add(into, Sound.Sundown, Vector3.zero, true, 1700); }
        }
    }
}
