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
        /// <summary>A small number from the source's id, so jitter, pitch and variant differ per voice but replay the same.</summary>
        public int Seed;
        /// <summary>Extra level 0..1 (0 means 1).</summary>
        public float Gain;
    }

    /// <summary>
    /// Turns what changed in a tick into sounds, by the same signals the views and the match log read: a unit's or a
    /// tower's cooldown restarting (a shot, sometimes a ricochet off a building), units gone (a fall), buildings new /
    /// finished / gone / burning / being built, the human's buildings hurt (an alarm), the human's gold jumping
    /// (coins), hero modes (death, respawn), levels and ability casts, waves, High noon, the Thunderbird, the train,
    /// wagons, chat lines, and footsteps and hooves near the camera. Also keeps the fight level the music follows.
    /// The wells, walls, levels, work, alarms, map events and house rules are in AudioEvents.World.cs.
    /// Reads the state only; allocates nothing per tick once its maps are warm.
    /// </summary>
    public sealed partial class AudioEvents
    {
        struct UnitSeen { public int Cooldown, Stamp; public Vector3 Pos; public bool Hero; }
        struct BuildingSeen { public bool Complete; public int Cooldown, Stamp, Def, Hp, TopHp, Progress, Owner; public Vector3 Pos; }

        readonly AudioTuning tuning;
        readonly Dictionary<int, UnitSeen> units = new Dictionary<int, UnitSeen>();
        readonly Dictionary<int, BuildingSeen> buildings = new Dictionary<int, BuildingSeen>();
        readonly List<int> stale = new List<int>();
        HeroMode[] mode = new HeroMode[0];
        Vector3[] heroAt = new Vector3[0]; // where each stood last: a hero that falls has no unit any more
        int[] level = new int[0], abilityCd = new int[0], countdown = new int[0];
        bool[] campUp = new bool[0];
        int highNoon, bossKills, stamp;
        bool ended;
        int frontierSeen, handSeen; // content wave
        int trainSeen, chatSeen, rumbleAt = Never;
        int shopSeen;
        bool sundown;
        int goldSeen, attackAlertAt = Never;
        public int HumanPlayer;
        /// <summary>The camera's focus: footsteps, hooves, hammering and fires are sampled from the nearest source to it.</summary>
        public Vector3 Focus;

        /// <summary>How big the fight is that the music follows: rises with every blow that counts (<see cref="Worth"/>) and every hero's death, and halves every 5 s.</summary>
        public float Combat { get; private set; }
        /// <summary>This tick High noon struck (the music's duel cue): once in a match.</summary>
        public bool HighNoonNow { get; private set; }
        /// <summary>This tick the match ended: 1 the human won, -1 lost, 2 nobody won; 0 not this tick.</summary>
        public int EndedNow { get; private set; }

        public AudioEvents(AudioTuning tuning) { this.tuning = tuning; }

        // The rumble clip is 3.2 s; a new one starts every 2.5 s so the passing train never falls silent.
        const int RumbleEveryTicks = 25;
        // Long ago, but not int.MinValue: ticks minus that overflows, and the town's alarm and the train's rumble never once rang.
        const int Never = -1000000;

        /// <summary>Takes the match as it is now as the baseline: nothing already there makes a sound.</summary>
        public void Reset(Match m, int humanPlayer)
        {
            HumanPlayer = humanPlayer;
            units.Clear(); buildings.Clear();
            // Room for a late match, so nothing grows (and leaves garbage) in the middle of one.
            units.EnsureCapacity(512); buildings.EnsureCapacity(512);
            if (stale.Capacity < 128) stale.Capacity = 128;
            var s = m.State; var d = m.Defs;
            stamp = 0;
            foreach (var u in s.Units) units[u.Id] = new UnitSeen { Cooldown = u.Cooldown, Pos = WorldSpace.FromMilli(u.Pos), Hero = u.IsHero };
            foreach (var b in s.Buildings) buildings[b.Id] = Seen(d, b, Centre(d, b));
            heroAt = new Vector3[s.Heroes.Length]; mode = new HeroMode[s.Heroes.Length]; level = new int[s.Heroes.Length]; abilityCd = new int[s.Heroes.Length];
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
            trainSeen = s.Lane.Train != null ? s.Lane.Train.Total : 0;
            chatSeen = s.Morale != null ? s.Morale.Chat.Count : 0;
            frontierSeen = s.Frontier.Total;
            handSeen = s.Hand.Total;
            shopSeen = s.Shop != null ? s.Shop.Total : 0;
            sundown = s.Lane.Sundown;
            rumbleAt = Never;
            goldSeen = humanPlayer < s.Players.Length ? s.Players[humanPlayer].Gold : 0;
            attackAlertAt = Never;
            Combat = 0f; HighNoonNow = false; EndedNow = 0;
            ResetWorld(m);
        }

        static BuildingSeen Seen(GameDefs d, Building b, Vector3 pos)
        {
            return new BuildingSeen { Complete = b.Complete, Cooldown = b.Cooldown, Def = b.Def, Hp = b.Hp, TopHp = b.Hp, Progress = b.BuildProgress, Owner = b.Owner, Pos = pos };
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

        void Add(List<AudioEvent> into, Sound sound, Vector3 pos, bool global, int seed, float gain = 0f)
        {
            // Fog of war: nothing out of sight is heard, but for what is told to both sides (the trains, a tower's fall).
            if (!global && sound != Sound.TrainRumble && sound != Sound.TowerFell && tuning.For(sound).spatial && !FogOfWar.Sees(pos)) return;
            into.Add(new AudioEvent { Sound = sound, Pos = pos, Global = global || !tuning.For(sound).spatial, Seed = seed, Gain = gain });
        }

        /// <summary>The weapon sound of a unit by its def id, else by its stats: splash zaps, short range hits, long range a rifle.</summary>
        public Sound WeaponOf(UnitDef def)
        {
            if (tuning.Weapon(def.id, out var s)) return s;
            if (def.splashRadius > 0) return Sound.ShotZap;
            if (def.range <= 1500) return Sound.Melee;
            return def.range >= 4000 ? Sound.ShotRifle : Sound.ShotPistol;
        }

        /// <summary>The def id of a unit for its movement sound, without building anything.</summary>
        static string MoverId(MatchState s, GameDefs d, Unit u)
        {
            if (u.IsHero)
            {
                if (u.HeroIndex < 0 || u.HeroIndex >= s.Heroes.Length) return null;
                int hd = s.Heroes[u.HeroIndex].Def;
                return d.heroes != null && hd >= 0 && hd < d.heroes.Count && d.heroes[hd].unit != null ? d.heroes[hd].unit.id : null;
            }
            if (u.Owner == Camps.Neutral) return null;
            return u.Def >= 0 && u.Def < d.units.Count ? d.units[u.Def].id : null;
        }

        static float Dist2(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z; }

        /// <summary>What a blow adds to the fight level: a hero's on a hero or on the human's town or towers, and a little a soldier's on the town.
        /// Monsters, soldiers among themselves and the waves at the towers are everyday business.</summary>
        float Worth(GameDefs d, Unit u)
        {
            if (units.TryGetValue(u.TargetEntityId, out var hit)) return u.IsHero && hit.Hero ? 1f : 0f;
            if (!buildings.TryGetValue(u.TargetEntityId, out var b) || b.Owner != HumanPlayer) return 0f;
            return u.IsHero ? 1f : d.buildings[b.Def].laneTier > 0 ? 0f : 0.25f;
        }

        /// <summary>Appends this tick's sounds. Call once after every tick.</summary>
        public void Collect(Match m, List<AudioEvent> into)
        {
            var s = m.State; var d = m.Defs;
            var mv = tuning.movement;
            stamp++;
            HighNoonNow = false; EndedNow = 0;
            Combat *= 0.9862f; // halves every 50 ticks
            CollectWalls(s, into);

            // Units: shots and blows from a restarted cooldown, falls from units gone, steps and hooves near the camera.
            float bestFoot = float.MaxValue, bestHoof = float.MaxValue;
            Vector3 footAt = default, hoofAt = default;
            int footId = 0, hoofId = 0;
            bool sampleFeet = s.Tick % mv.stepsEvery == 0, sampleHooves = s.Tick % mv.hoovesEvery == 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                var at = WorldSpace.FromMilli(u.Pos);
                if (units.TryGetValue(u.Id, out var seen))
                {
                    if (u.Cooldown > seen.Cooldown)
                    {
                        var def = UnitStats.Of(s, d, u);
                        var sound = WeaponOf(def);
                        Add(into, sound, at, false, u.Id);
                        if (FogOfWar.Sees(at)) Combat += Worth(d, u);
                        if (!IsBlow(sound) && buildings.TryGetValue(u.TargetEntityId, out var tb))
                        {
                            Add(into, Sound.ImpactWood, tb.Pos, false, u.Id + 7);
                            if ((u.Id + s.Tick) % mv.ricochetOneIn == 0) Add(into, Sound.Ricochet, tb.Pos, false, u.Id + 11);
                        }
                    }
                    else if ((sampleFeet || sampleHooves) && Dist2(at, seen.Pos) > 1e-4f && FogOfWar.Sees(at))
                    {
                        float dd = Dist2(at, Focus);
                        if (dd < bestFoot || dd < bestHoof)
                        {
                            bool mounted = tuning.Mounted(MoverId(s, d, u));
                            if (mounted && dd < bestHoof) { bestHoof = dd; hoofAt = at; hoofId = u.Id; }
                            else if (!mounted && dd < bestFoot) { bestFoot = dd; footAt = at; footId = u.Id; }
                        }
                    }
                }
                units[u.Id] = new UnitSeen { Cooldown = u.Cooldown, Stamp = stamp, Pos = at, Hero = u.IsHero };
            }
            if (sampleFeet && footId != 0) Add(into, Sound.Footsteps, footAt, false, footId + s.Tick);
            if (sampleHooves && hoofId != 0) Add(into, Sound.Hooves, hoofAt, false, hoofId + s.Tick);
            stale.Clear();
            foreach (var kv in units) if (kv.Value.Stamp != stamp) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                var gone = units[id];
                units.Remove(id);
                if (!gone.Hero) Add(into, Sound.UnitDown, gone.Pos, false, id);
            }

            // Buildings: placed, being built, finished, burning, gone; towers firing; the human's town hurt.
            float bestHammer = float.MaxValue, bestFire = float.MaxValue;
            Vector3 hammerAt = default, fireAt = default;
            int hammerId = 0, fireId = 0;
            bool hurt = false, towerHurt = false;
            Vector3 hurtAt = default, towerAt = default;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp <= 0) continue;
                var def = d.buildings[b.Def];
                bool had = buildings.TryGetValue(b.Id, out var seen);
                var pos = had ? seen.Pos : Centre(d, b);
                bool piece = Walls.IsPieceDef(s, b.Def);
                if (piece)
                {
                    // A town wall goes up section by section: a stake driven home each, and only the gate makes a show.
                    if ((!had || !seen.Complete) && b.Complete) Add(into, Walls.IsGateDef(s, b.Def) ? Sound.GateBuilt : Sound.WallPiece, pos, false, b.Id);
                }
                else
                {
                    if (!had && !b.Complete) Add(into, Sound.BuildingPlaced, pos, false, b.Id);
                    if (had && !seen.Complete && b.Complete) Add(into, Sound.BuildingFinished, pos, false, b.Id);
                }
                if (had && seen.Def != b.Def) Add(into, Sound.Raised, pos, false, b.Id);
                if (had && !b.Complete && b.BuildProgress > seen.Progress && FogOfWar.Sees(pos))
                {
                    float dd = Dist2(pos, Focus);
                    if (dd < bestHammer) { bestHammer = dd; hammerAt = pos; hammerId = b.Id; }
                }
                if (b.Complete && def.hp > 0 && b.Hp < def.hp * mv.burnBelow && FogOfWar.Sees(pos))
                {
                    float dd = Dist2(pos, Focus);
                    if (dd < bestFire) { bestFire = dd; fireAt = pos; fireId = b.Id; }
                }
                int top = had && seen.Def == b.Def ? Mathf.Max(seen.TopHp, b.Hp) : b.Hp;
                if (had && b.Owner == HumanPlayer && b.Hp < seen.Hp)
                {
                    // A tower on the lane is hit by every wave; its bell rings as each part of its strength goes.
                    if (def.laneTier > 0) { if (Quarter(b.Hp, top) < Quarter(seen.Hp, top)) { towerHurt = true; towerAt = pos; } }
                    else if (!hurt) { hurt = true; hurtAt = pos; }
                }
                if (def.towerDamage > 0 && had && b.Cooldown > seen.Cooldown)
                {
                    Sound shot;
                    if (CombatSystem.Splashes(s, d, b)) shot = Sound.TowerZap;
                    else if (!tuning.Tower(def.id, out shot)) shot = Sound.TowerShot;
                    Add(into, shot, pos + Vector3.up * 2f, false, b.Id);
                }
                buildings[b.Id] = new BuildingSeen { Complete = b.Complete, Cooldown = b.Cooldown, Def = b.Def, Hp = b.Hp, TopHp = top, Progress = b.BuildProgress, Owner = b.Owner, Stamp = stamp, Pos = pos };
            }
            if (hammerId != 0 && s.Tick % mv.hammerEvery == 0) Add(into, Sound.Hammer, hammerAt, false, hammerId + s.Tick);
            if (fireId != 0 && s.Tick % mv.burnEvery == 0) Add(into, Sound.Burning, fireAt, false, fireId + s.Tick);
            if (hurt && s.Tick - attackAlertAt >= mv.attackAlertTicks)
            {
                attackAlertAt = s.Tick;
                Add(into, Sound.AttackAlert, hurtAt, true, 2200 + s.Tick % 13);
            }
            if (towerHurt && s.Tick - towerAlertAt >= mv.towerAlertTicks)
            {
                towerAlertAt = s.Tick;
                Add(into, Sound.TowerAlert, towerAt, true, 2250 + s.Tick % 13);
            }
            stale.Clear();
            foreach (var kv in buildings) if (kv.Value.Stamp != stamp) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                var gone = buildings[id];
                buildings.Remove(id);
                var def = d.buildings[gone.Def];
                Add(into, def.laneTier > 0 ? Sound.TowerFell : Walls.IsPieceDef(s, gone.Def) ? Sound.Breach : Sound.BuildingDestroyed, gone.Pos, false, id);
            }

            // Heroes.
            for (int i = 0; i < s.Heroes.Length && i < mode.Length; i++)
            {
                var h = s.Heroes[i];
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu != null) heroAt[i] = WorldSpace.FromMilli(hu.Pos);
                var at = heroAt[i];
                bool ours = h.Owner == HumanPlayer;
                if (h.Mode != mode[i])
                {
                    if (h.Mode == HeroMode.Dead) { Add(into, Sound.HeroDeath, at, ours, 1000 + i); Combat += 3f; }
                    else if (mode[i] == HeroMode.Dead) Add(into, Sound.HeroRespawn, at, ours, 1000 + i);
                    mode[i] = h.Mode;
                }
                if (h.Level > level[i]) { if (h.Level > 1) Add(into, Sound.LevelUp, at, ours, 1100 + i); level[i] = h.Level; }
                if (i < s.Team.Heroes.Length)
                {
                    int cd = s.Team.Heroes[i].AbilityCooldown;
                    if (cd > abilityCd[i])
                    {
                        var hd = d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def] : null;
                        Add(into, hd != null && hd.ability != null ? tuning.AbilityOf(hd.ability.id, hd.ability.kind) : Sound.AbilityCast, at, false, 1200 + i);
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

            // The human's purse: a big gain rings coins, a big spend the till.
            if (HumanPlayer < s.Players.Length)
            {
                int gold = s.Players[HumanPlayer].Gold;
                if (gold - goldSeen >= mv.coinsAt) Add(into, Sound.Coins, Vector3.zero, true, 2300 + s.Tick % 17);
                else if (goldSeen - gold >= mv.coinsAt) Add(into, Sound.Purchase, Vector3.zero, true, 2300 + s.Tick % 17);
                goldSeen = gold;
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

            // The rules count a step every minute from here on; only the first is High noon.
            int noon = LaneSystem.HighNoonSteps(s, d);
            if (noon > 0 && highNoon == 0) { Add(into, Sound.HighNoonBell, Vector3.zero, true, 1600); HighNoonNow = true; }
            highNoon = noon;

            if (s.Lane.Sundown && !sundown) Add(into, Sound.Sundown, Vector3.zero, true, 1700);
            sundown = s.Lane.Sundown;
            if (s.Winner != Winner.None && !ended)
            {
                ended = true;
                EndedNow = Sides.Won(s, HumanPlayer) ? 1 : s.Winner == Winner.Draw ? 2 : -1;
            }

            // The train's whistle on its warning (heard everywhere), then its rumble where it is while it runs.
            var train = s.Lane.Train;
            if (train != null)
            {
                if (trainSeen < train.Dropped) trainSeen = train.Dropped;
                for (; trainSeen < train.Total; trainSeen++)
                    if (train.Events[trainSeen - train.Dropped].Kind == TrainEventKind.Warning) Add(into, Sound.TrainWhistle, Vector3.zero, true, 1800 + trainSeen);
                if (trainSeen > train.Total) trainSeen = train.Total;
                if (train.Phase == TrainPhase.Running && s.Tick - rumbleAt >= RumbleEveryTicks)
                {
                    rumbleAt = s.Tick;
                    long along = train.Dir > 0 ? train.Front : TrainSystem.Length(s) - train.Front;
                    var front = WorldSpace.FromMilli(TrainSystem.PointAt(s, along, 0));
                    Add(into, Sound.TrainRumble, front, false, 1900 + s.Tick % 97);
                }
            }

            // Content wave: the Night Freight's whistle and rumble, and the gong when the Wheel turns.
            var frontier = s.Frontier;
            if (frontierSeen < frontier.Dropped) frontierSeen = frontier.Dropped;
            if (frontierSeen > frontier.Total) frontierSeen = frontier.Total;
            for (; frontierSeen < frontier.Total; frontierSeen++)
            {
                var e = frontier.Events[frontierSeen - frontier.Dropped];
                if (e.Kind == FrontierEventKind.FreightWarning) Add(into, Sound.TrainWhistle, Vector3.zero, true, 1850 + frontierSeen % 40);
                else if (e.Kind == FrontierEventKind.WheelDrawn) Add(into, Sound.Sundown, Vector3.zero, true, 1890);
                else Frontier(s, d, e, into);
            }
            var freight = frontier.Freight;
            if (freight.On && freight.Phase == TrainPhase.Running && s.Tick - rumbleAt >= RumbleEveryTicks)
            {
                rumbleAt = s.Tick;
                Add(into, Sound.TrainRumble, WorldSpace.FromMilli(SupplyLine.PointAlong(s, freight.From, freight.Lane, freight.Front, out _)), false, 1900 + s.Tick % 97);
            }

            // The Sheriff's Hand: each power where it is used, the caller's own bugle and Last Round everywhere.
            var hand = s.Hand;
            if (handSeen < hand.Dropped) handSeen = hand.Dropped;
            if (handSeen > hand.Total) handSeen = hand.Total;
            for (; handSeen < hand.Total; handSeen++)
            {
                var e = hand.Events[handSeen - hand.Dropped];
                var at = WorldSpace.FromMilli(e.At);
                bool mine = e.Player == HumanPlayer;
                int seed = 2500 + handSeen % 60;
                if (e.Kind == HandEventKind.Blast) Add(into, Sound.Dynamite, at, false, seed);
                else if (e.Power == HandPower.PatchUp) Add(into, Sound.AbilityHymn, at, false, seed);
                else if (e.Power == HandPower.Dynamite) Add(into, Sound.AbilityCast, at, false, seed);
                else if (e.Power == HandPower.Bugle) Add(into, Sound.WaveHorn, at, mine, seed);
                else Add(into, Sound.HighNoonBell, at, mine, seed);
            }

            // A soft blip for each chat line the human's feed shows (its own team's, the enemy's banter).
            if (s.Morale != null)
            {
                var chat = s.Morale.Chat;
                if (chatSeen > chat.Count) chatSeen = chat.Count;
                bool any = false;
                for (; chatSeen < chat.Count; chatSeen++) if (chat[chatSeen].Player == HumanPlayer) any = true;
                if (any) Add(into, Sound.ChatBlip, Vector3.zero, true, 2000);
            }

            // Loop-shop round: the human's batch hand-out (the power spike) has its own chord; the till rings for a purchase; wagons roll.
            if (s.Shop != null)
            {
                var sh = s.Shop;
                if (shopSeen < sh.Dropped || shopSeen > sh.Total) shopSeen = shopSeen > sh.Total ? sh.Total : sh.Dropped;
                bool spike = false, bought = false;
                for (; shopSeen < sh.Total; shopSeen++)
                {
                    var e = sh.Events[shopSeen - sh.Dropped];
                    if (e.Player != HumanPlayer) continue;
                    if (e.Kind == ShopEventKind.Delivered || e.Kind == ShopEventKind.SignatureFull) spike = true;
                    else if (e.Kind == ShopEventKind.Finished) Add(into, Sound.Crafted, Vector3.zero, true, 2420 + shopSeen % 11);
                    else if (e.Kind == ShopEventKind.PathPicked || e.Kind == ShopEventKind.SignatureMark) Add(into, Sound.PathPicked, Vector3.zero, true, 2440 + shopSeen % 11);
                    else if (e.Kind == ShopEventKind.WagonLost) Add(into, Sound.Breach, Vector3.zero, true, 2460);
                    else if (e.Kind == ShopEventKind.Bought) bought = true;
                }
                if (spike) Add(into, Sound.PowerSpike, Vector3.zero, true, 2100);
                if (bought) Add(into, Sound.Purchase, Vector3.zero, true, 2400 + s.Tick % 11);
                if (s.Tick % mv.wagonEvery == 0)
                    for (int p = 0; p < s.Players.Length; p++)
                    {
                        var side = SupplyWagons.Of(s, p);
                        if (side != null && side.Cart != null) Add(into, Sound.WagonWheels, WorldSpace.FromMilli(side.Cart.Pos), false, side.Cart.Id + s.Tick);
                    }
            }

            CollectWorld(m, into);
        }
    }
}
