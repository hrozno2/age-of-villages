using System;
using System.Collections.Generic;

namespace AgeOfVillages.View
{
    /// <summary>Every one-shot sound effect. Each has a string id (the trigger API's, see <see cref="Synth.Id"/>) and 3-5 variants.</summary>
    public enum Sound : byte
    {
        // Weapons
        ShotPistol, ShotRifle, ShotShotgun, ShotZap, TowerShot, TowerGatling, TowerZap, Dynamite, Lightning,
        // Hits
        Melee, Claw, ImpactWood, Ricochet,
        // Units and the road
        UnitDown, Footsteps, Hooves, Horse, WagonWheels, TrainWhistle, TrainRumble,
        // Buildings and money
        BuildingPlaced, Hammer, BuildingFinished, Burning, BuildingDestroyed, TowerFell, Coins,
        // Heroes
        HeroDeath, HeroRespawn, LevelUp, AbilityBurst, AbilityHymn, AbilityChain, AbilityStun, AbilityAmbush, AbilityCast,
        // The world and alerts
        WaveHorn, ObjectiveHorn, AttackAlert, ThunderbirdCry, Thunder, HighNoonBell, Sundown, Bird, Creak,
        // Interface
        UiHover, UiClick, UiOpen, UiClose, UiError, ChatBlip,
        // The second batch (recipes in Synth.World.cs). New sounds go at the END: the number seeds the noise, so a moved
        // sound would change.
        WellWash, WellBottle, WellDrink, WellBell, WellHorse, WellPowder, WellWater, GateBuilt, WallPiece,
        Breach, Raised, HallTier, Research, Chop, TreeFall, Pick, Harvest, Shortage,
        TowerAlert, PowerSpike, Purchase, Crafted, PathPicked, Lasso, Whip, Sabre, Keg,
        Surgery, Coyote, Grizzly, LanternEye, Mudjaw, Hollowback, ObjectiveWon, ObjectiveLost, TeamCall,
        PointTaken, MapWarning, Flood, Rockslide, Stampede, IceCrack, LavaBurst, MarshLight, SwitchLever,
        Drums, ThunderFar,
        // The core game's own (recipes in Synth.Core.cs).
        Cannon, Stick, Vial, PickBlow, Paws, Wings, Airship, Wreck,
        Turns, Marches, RelicTaken, RelicHome, Jailed, JailBreak, ItemFired, BargainOffered, BargainDue,
        Whirl, Fumes,
        ChoiceWaits, LessonDone,
    }

    /// <summary>Which mixer bus a sound plays on; each has its own volume (see <see cref="SoundSettings"/>).</summary>
    public enum Bus : byte { Music, Fx, Ambience, Ui }

    /// <summary>
    /// Builds every sound effect from code: filtered noise, damped sines, Karplus-Strong plucks, FM and inharmonic
    /// bells, with 3-5 variants each (seed and small parameter changes). Pure C# (no UnityEngine), deterministic, so
    /// tests can measure the samples. One-shots are DC-free, faded at both ends and normalised to <see cref="OneShotPeak"/>;
    /// loudness in the game is set by the gains in audio.json.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class Synth
    {
        public const float OneShotPeak = 0.7f;
        const float TwoPi = Dsp.TwoPi;

        struct Entry { public string Id; public int Variants; public Bus Bus; public Entry(string id, int v, Bus b = Bus.Fx) { Id = id; Variants = v; Bus = b; } }

        // In the enum's order.
        static readonly Entry[] Table =
        {
            new Entry("weapon.pistol", 4), new Entry("weapon.rifle", 4), new Entry("weapon.shotgun", 3), new Entry("weapon.zap", 3),
            new Entry("weapon.tower", 3), new Entry("weapon.gatling", 3), new Entry("weapon.towerZap", 3), new Entry("weapon.dynamite", 3),
            new Entry("weapon.lightning", 3),
            new Entry("hit.melee", 5), new Entry("hit.claw", 3), new Entry("hit.wood", 4), new Entry("hit.ricochet", 4),
            new Entry("unit.down", 4), new Entry("unit.steps", 5), new Entry("unit.hooves", 4), new Entry("unit.horse", 3),
            new Entry("unit.wagon", 3), new Entry("train.whistle", 3), new Entry("train.rumble", 3),
            new Entry("build.placed", 3), new Entry("build.hammer", 5), new Entry("build.finished", 3), new Entry("build.burning", 3),
            new Entry("build.collapse", 3), new Entry("build.towerFell", 3), new Entry("econ.coins", 4),
            new Entry("hero.death", 3), new Entry("hero.respawn", 3), new Entry("hero.levelUp", 3), new Entry("ability.burst", 3),
            new Entry("ability.hymn", 3), new Entry("ability.chain", 3), new Entry("ability.stun", 3), new Entry("ability.ambush", 3),
            new Entry("ability.cast", 3),
            new Entry("alert.wave", 3), new Entry("alert.objective", 3), new Entry("alert.attack", 3), new Entry("world.thunderbirdCry", 3),
            new Entry("world.thunder", 3), new Entry("world.highNoonBell", 3), new Entry("world.sundown", 3),
            new Entry("amb.bird", 5, Bus.Ambience), new Entry("amb.creak", 4, Bus.Ambience),
            new Entry("ui.hover", 3, Bus.Ui), new Entry("ui.click", 4, Bus.Ui), new Entry("ui.open", 3, Bus.Ui), new Entry("ui.close", 3, Bus.Ui),
            new Entry("ui.error", 3, Bus.Ui), new Entry("ui.chat", 3, Bus.Ui),
            new Entry("well.wash", 3), new Entry("well.bottle", 3), new Entry("well.drink", 3), new Entry("well.bell", 3),
            new Entry("well.horse", 3), new Entry("well.powder", 3), new Entry("well.water", 3), new Entry("build.gate", 3),
            new Entry("build.wall", 4), new Entry("build.breach", 3), new Entry("build.raised", 3), new Entry("build.hallTier", 3),
            new Entry("build.research", 3), new Entry("work.chop", 5), new Entry("work.treeFall", 3), new Entry("work.pick", 4),
            new Entry("work.harvest", 3), new Entry("alert.shortage", 3), new Entry("alert.tower", 3), new Entry("hero.spike", 3),
            new Entry("econ.buy", 4), new Entry("econ.crafted", 3), new Entry("hero.path", 3), new Entry("ability.lasso", 3),
            new Entry("hit.whip", 3), new Entry("hit.sabre", 4), new Entry("ability.keg", 3), new Entry("ability.surgery", 3),
            new Entry("monster.coyote", 3), new Entry("monster.grizzly", 3), new Entry("monster.lanterneye", 3), new Entry("monster.mudjaw", 3),
            new Entry("monster.hollowback", 3), new Entry("alert.objectiveWon", 3), new Entry("alert.objectiveLost", 3), new Entry("alert.call", 3),
            new Entry("world.point", 3), new Entry("alert.world", 3), new Entry("world.flood", 3), new Entry("world.rockslide", 3),
            new Entry("world.stampede", 3), new Entry("world.iceCrack", 3), new Entry("world.lava", 3), new Entry("world.marsh", 3),
            new Entry("world.switch", 3), new Entry("world.drums", 3), new Entry("world.thunderFar", 3),
            new Entry("weapon.cannon", 3), new Entry("weapon.stick", 3), new Entry("weapon.vial", 3), new Entry("hit.pick", 4),
            new Entry("unit.paws", 4), new Entry("unit.wings", 3), new Entry("unit.airship", 3), new Entry("unit.wreck", 3),
            new Entry("unit.turns", 3), new Entry("unit.marches", 3), new Entry("relic.taken", 3), new Entry("relic.home", 3),
            new Entry("hero.jailed", 3), new Entry("hero.jailBreak", 3), new Entry("hero.item", 3), new Entry("bargain.offered", 3), new Entry("bargain.due", 3),
            new Entry("ability.whirl", 3), new Entry("ability.fumes", 3),
            new Entry("ui.choice", 3, Bus.Ui), new Entry("ui.lesson", 3, Bus.Ui),
        };

        public static int Count { get { return Table.Length; } }
        public static string Id(Sound s) { return Table[(int)s].Id; }
        public static int Variants(Sound s) { return Table[(int)s].Variants; }
        public static Bus BusOf(Sound s) { return Table[(int)s].Bus; }

        static Dictionary<string, Sound> byId;
        /// <summary>The sound with this string id; false for unknown ids (no allocation).</summary>
        public static bool TryParse(string id, out Sound s)
        {
            if (byId == null)
            {
                var d = new Dictionary<string, Sound>(Table.Length);
                for (int i = 0; i < Table.Length; i++) d[Table[i].Id] = (Sound)i;
                byId = d;
            }
            s = default;
            return id != null && byId.TryGetValue(id, out s);
        }

        /// <summary>One variant (0..Variants-1) of a sound, at the sample rate.</summary>
        public static float[] Make(Sound s, int variant, int rate)
        {
            int v = Math.Max(0, Math.Min(Variants(s) - 1, variant));
            var r = new Rng((int)s * 7919 + v * 104729 + 17);
            float k = VaryOf(v);
            float[] x;
            switch (s)
            {
                case Sound.ShotPistol: x = Gunshot(rate, ref r, 0.45f, 0.006f, 150f * (1f + 0.07f * k), 0.05f, 4200f * (1f - 0.12f * k), 0.09f, 0.16f + 0.03f * k, 0.18f); break;
                case Sound.ShotRifle: x = Gunshot(rate, ref r, 0.85f, 0.004f, 95f * (1f + 0.06f * k), 0.07f, 5600f * (1f - 0.1f * k), 0.16f, 0.22f + 0.05f * k, 0.3f); break;
                case Sound.ShotShotgun: x = Gunshot(rate, ref r, 0.7f, 0.014f, 70f * (1f + 0.06f * k), 0.09f, 2600f * (1f - 0.1f * k), 0.12f, 0.19f + 0.04f * k, 0.25f); break;
                case Sound.ShotZap: x = Zap(rate, ref r, 0.35f, 120f * (1f + 0.1f * k), 0f); break;
                case Sound.TowerShot: x = Gunshot(rate, ref r, 0.95f, 0.005f, 62f * (1f + 0.05f * k), 0.11f, 4300f, 0.2f, 0.26f + 0.05f * k, 0.32f); break;
                case Sound.TowerGatling: x = Gunshot(rate, ref r, 0.16f, 0.003f, 180f * (1f + 0.08f * k), 0.02f, 4800f, 0.03f, 0f, 0f); break;
                case Sound.TowerZap: x = Zap(rate, ref r, 0.45f, 90f * (1f + 0.08f * k), 0f); break;
                case Sound.Dynamite: x = Dynamite(rate, ref r, k); break;
                case Sound.Lightning: x = Lightning(rate, ref r, k); break;
                case Sound.Melee: x = Thump(rate, ref r, 0.24f, 95f * (1f + 0.12f * k), 0.045f, 1600f * (1f + 0.2f * k)); break;
                case Sound.Claw: x = Claw(rate, ref r, k); break;
                case Sound.ImpactWood: x = Knock(rate, ref r, 0.2f, 1f + 0.1f * k); break;
                case Sound.Ricochet: x = Ricochet(rate, ref r, k); break;
                case Sound.UnitDown: x = Thud(rate, ref r, 0.4f, 1f + 0.1f * k); break;
                case Sound.Footsteps: x = Steps(rate, ref r, k); break;
                case Sound.Hooves: x = Hooves(rate, ref r, k); break;
                case Sound.Horse: x = Whinny(rate, ref r, k); break;
                case Sound.WagonWheels: x = Wagon(rate, ref r, k); break;
                case Sound.TrainWhistle: x = Whistle(rate, ref r, k); break;
                case Sound.TrainRumble: x = Rumble(rate, ref r); break;
                case Sound.BuildingPlaced: x = Hammer(rate, ref r, 2, false, k); break;
                case Sound.Hammer: x = Hammer(rate, ref r, 1, false, k); break;
                case Sound.BuildingFinished: x = Hammer(rate, ref r, 3, true, k); break;
                case Sound.Burning: x = Burning(rate, ref r); break;
                case Sound.BuildingDestroyed: x = Crash(rate, ref r, 1.6f, 1f + 0.1f * k); break;
                case Sound.TowerFell: x = Crash(rate, ref r, 2.2f, 1.6f + 0.15f * k); break;
                case Sound.Coins: x = Coins(rate, ref r, v); break;
                case Sound.HeroDeath: x = HeroDeath(rate, ref r, k); break;
                case Sound.HeroRespawn: x = Respawn(rate, ref r, k); break;
                case Sound.LevelUp: x = HandBell(rate, ref r, k); break;
                case Sound.AbilityBurst: x = Burst(rate, ref r); break;
                case Sound.AbilityHymn: x = Hymn(rate, k); break;
                case Sound.AbilityChain: x = Zap(rate, ref r, 0.7f, 110f * (1f + 0.06f * k), 1.6f); break;
                case Sound.AbilityStun: x = Stun(rate, ref r, k); break;
                case Sound.AbilityAmbush: x = Ambush(rate, ref r, k); break;
                case Sound.AbilityCast: x = Cast(rate, ref r, k); break;
                case Sound.WaveHorn: x = Horn(rate, 146.83f * (1f + 0.004f * k), 196f, 1.7f); break;
                case Sound.ObjectiveHorn: x = Horn(rate, 110f * (1f + 0.004f * k), 164.81f, 2.2f); break;
                case Sound.AttackAlert: x = Triangle(rate, ref r, k); break;
                case Sound.ThunderbirdCry: x = Cry(rate, ref r, k); break;
                case Sound.Thunder: x = Thunder(rate, ref r); break;
                case Sound.HighNoonBell: x = Bell(rate, 293.66f * (1f + 0.003f * k), 3f); break;
                case Sound.Sundown: x = SundownSting(rate, ref r); break;
                case Sound.Bird: x = Bird(rate, ref r, v); break;
                case Sound.Creak: x = Creak(rate, ref r, k); break;
                case Sound.UiHover: x = WoodTap(rate, ref r, 880f * (1f + 0.05f * k), 0.007f); break;
                case Sound.UiClick: x = WoodTap(rate, ref r, 430f * (1f + 0.05f * k), 0.015f); break;
                case Sound.UiOpen: x = Drawer(rate, ref r, true, k); break;
                case Sound.UiClose: x = Drawer(rate, ref r, false, k); break;
                case Sound.UiError: x = ShutBox(rate, ref r, k); break;
                case Sound.ChatBlip: x = Tick(rate, ref r, k); break;
                default: x = MakeCore(s, rate, ref r, k) ?? MakeWorld(s, v, rate, ref r, k); break;
            }
            Dsp.DcBlock(x, rate);
            Dsp.Fade(x, rate, 0.001f, 0.015f);
            return Dsp.Normalize(x, OneShotPeak);
        }

        /// <summary>Variant 0 is the plain one; the others step around it: +1, -1, +0.5, -0.5.</summary>
        static float VaryOf(int v) { switch (v) { case 1: return 1f; case 2: return -1f; case 3: return 0.5f; case 4: return -0.5f; default: return 0f; } }

        static float[] Buf(int rate, float seconds) { return Dsp.Buf(rate, seconds); }
        static float Lp(float hz, int rate) { return Dsp.Lp(hz, rate); }
        static float Env(float t, float tau) { return Dsp.Env(t, tau); }
        static void Add(float[] into, float[] what, int at, float gain) { Dsp.Add(into, what, at, gain); }

        // ---------------- Weapons ----------------

        /// <summary>A gunshot: a filtered noise crack, a falling low body, a noise tail, and a darker canyon echo.</summary>
        static float[] Gunshot(int rate, ref Rng rng, float dur, float crackTau, float bodyHz, float bodyTau, float cutoff, float tailTau, float echoAt, float echoGain)
        {
            var x = Buf(rate, dur + echoAt * 1.6f);
            float a = Lp(cutoff, rate), b = Lp(cutoff * 0.25f, rate), lp1 = 0f, lp2 = 0f, phase = 0f;
            int n = (int)(dur * rate);
            for (int i = 0; i < n && i < x.Length; i++)
            {
                float t = i / (float)rate;
                float w = rng.Next();
                lp1 += (w - lp1) * a;
                lp2 += (w - lp2) * b;
                float hz = bodyHz * (1f + 1.5f * Env(t, 0.01f));
                phase += TwoPi * hz / rate;
                x[i] = lp1 * Env(t, crackTau) + (float)Math.Sin(phase) * 0.8f * Env(t, bodyTau) + lp2 * 0.5f * Env(t, tailTau);
            }
            if (echoAt > 0f)
            {
                // Two slaps off the canyon walls, each darker than the last.
                int d = (int)(echoAt * rate);
                var echo = new float[x.Length];
                float e = 0f, k = Lp(1400f, rate);
                for (int i = 0; i + d < x.Length; i++) { e += (x[i] - e) * k; echo[i + d] += e * echoGain; }
                float e2 = 0f, k2 = Lp(700f, rate);
                int d2 = (int)(d * 1.55f);
                for (int i = 0; i + d2 < x.Length; i++) { e2 += (x[i] - e2) * k2; echo[i + d2] += e2 * echoGain * 0.45f; }
                for (int i = 0; i < x.Length; i++) x[i] += echo[i];
            }
            return x;
        }

        /// <summary>An electric zap: a gated buzz through a band-pass, with hissing sparks; sweep raises the buzz.</summary>
        static float[] Zap(int rate, ref Rng rng, float dur, float hz, float sweep)
        {
            var x = Buf(rate, dur);
            float phase = 0f, gate = 1f;
            var hp = OnePole.Of(1500f, rate);
            var bp = Svf.Of(1400f, 0.9f, rate);
            var tame = OnePole.Of(3800f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, u = t / dur;
                if (i % (rate / 60) == 0) gate = rng.Unit() > 0.3f ? 1f : 0.25f;
                float f = hz * (1f + sweep * u);
                phase = Dsp.Wrap(phase + f / rate);
                float buzz = Dsp.Saw(phase, f / rate) * 0.5f + (float)Math.Sin(phase * TwoPi * 3f) * 0.3f;
                bp.Run(buzz);
                float spark = hp.High(rng.Next()) * (rng.Unit() > 0.7f ? 1f : 0.2f);
                float env = Math.Min(1f, t / 0.004f) * Env(t, dur * 0.35f);
                x[i] = tame.Low(((buzz * 0.4f + bp.Bp * 0.7f) * gate + spark * 0.22f) * env);
            }
            return x;
        }

        /// <summary>A stick of dynamite: a short fuse hiss, the blast (a falling low sweep and a roar), debris after.</summary>
        static float[] Dynamite(int rate, ref Rng rng, float k)
        {
            float fuse = 0.22f + 0.04f * k;
            var x = Buf(rate, fuse + 1.8f);
            int at = (int)(fuse * rate);
            var hiss = Svf.Of(5000f, 1.2f, rate);
            for (int i = 0; i < at; i++) { hiss.Run(rng.Next()); x[i] = hiss.Bp * 0.12f * Math.Min(1f, i / (0.02f * rate)) * (0.7f + 0.3f * rng.Unit()); }
            float lp = 0f, lp2 = 0f, phase = 0f;
            for (int i = at; i < x.Length; i++)
            {
                float t = (i - at) / (float)rate;
                float w = rng.Next();
                lp += (w - lp) * Lp(1800f * Env(t, 0.15f) + 200f, rate);
                lp2 += (lp - lp2) * Lp(160f, rate);
                phase += TwoPi * (40f + 80f * Env(t, 0.05f)) * (1f + 0.05f * k) / rate;
                x[i] = lp * 1.2f * Env(t, 0.2f) + lp2 * 4f * Env(t, 0.6f) + (float)Math.Sin(phase) * 0.9f * Env(t, 0.35f);
            }
            for (int d = 0; d < 6; d++)
                Add(x, Knock(rate, ref rng, 0.12f, 0.8f + rng.Unit() * 1.4f), at + (int)((0.25f + rng.Unit() * 1.0f) * rate), 0.18f * (1f - d / 8f));
            return x;
        }

        /// <summary>A lightning strike: a sharp crack, a sizzle, and a short rolling rumble.</summary>
        static float[] Lightning(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            var hp = OnePole.Of(1800f, rate);
            float lp = 0f, lp2 = 0f, wob = 1f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float w = rng.Next();
                if (i % (rate / 30) == 0) wob = 0.4f + rng.Unit() * 1.2f;
                float crack = hp.High(w) * Env(t, 0.012f) * 1.1f;
                float sizzle = hp.High(w) * 0.25f * Env(t, 0.18f) * wob;
                lp += (w - lp) * Lp(260f * (1f + 0.15f * k), rate);
                lp2 += (lp - lp2) * Lp(120f, rate);
                float rumble = (lp * 2f + lp2 * 4f) * Dsp.Ahr(t - 0.05f, 0.08f, 0.1f, 0.45f);
                x[i] = crack + sizzle + rumble;
            }
            return x;
        }

        // ---------------- Hits ----------------

        /// <summary>A body blow: a falling low sine with a muffled click.</summary>
        static float[] Thump(int rate, ref Rng rng, float dur, float hz, float tau, float cutoff)
        {
            var x = Buf(rate, dur);
            float phase = 0f, lp = 0f, a = Lp(cutoff, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                phase += TwoPi * hz * (0.55f + 0.45f * Env(t, 0.03f)) / rate;
                lp += (rng.Next() - lp) * a;
                x[i] = (float)Math.Sin(phase) * Env(t, tau) + lp * 0.7f * Env(t, 0.012f);
            }
            return x;
        }

        static float[] Claw(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.35f);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float cut = 800f + 2500f * (float)Math.Sin(Math.PI * Math.Min(1f, t / 0.2f));
                lp += (rng.Next() - lp) * Lp(cut, rate);
                phase = Dsp.Wrap(phase + 72f * (1f + 0.1f * k) / rate);
                float growl = Dsp.Saw(phase, 72f / rate) * (0.6f + 0.4f * (float)Math.Sin(TwoPi * 23f * t));
                x[i] = lp * Env(t, 0.06f) * Math.Min(1f, t / 0.01f) + growl * 0.35f * Env(t, 0.12f);
            }
            return x;
        }

        static readonly float[] KnockModes = { 1f, 1.742f, 2.871f, 4.58f }, KnockGains = { 1f, 0.6f, 0.35f, 0.2f };

        /// <summary>A wooden knock: a short noise contact ringing a plank's few detuned modes, with the contact's own click.</summary>
        static float[] Knock(int rate, ref Rng rng, float dur, float pitch)
        {
            var x = Buf(rate, dur);
            Resonate(x, 0.0005f, rate, ref rng, 310f * pitch, 0.05f, 1.6f, rng.Range(0.0012f, 0.002f), 4500f, 0.5f / Math.Max(1f, pitch), 0f, KnockModes, KnockGains);
            return x;
        }

        /// <summary>A bullet glancing off rock: a tick, then a falling whine with a little warble.</summary>
        static float[] Ricochet(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.5f);
            float phase = 0f, top = 2600f * (1f + 0.12f * k), bottom = 900f * (1f - 0.1f * k), wob = 0f;
            var zing = Svf.Of(top, 14f, rate); var hp = OnePole.Of(2500f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                if (i % 48 == 0) wob = rng.Next();
                float hz = bottom + (top - bottom) * Env(t, 0.12f) + 40f * (float)Math.Sin(TwoPi * 31f * t) + 25f * wob;
                phase += TwoPi * hz / rate;
                if (i % 32 == 0) zing.Set(hz, 14f, rate);
                zing.Run(rng.Next());
                float env = Math.Min(1f, t / 0.006f) * Env(t, 0.13f);
                // The whine is air torn round a tumbling slug: a narrow band of noise around a thinner tone.
                x[i] = ((float)Math.Sin(phase) * 0.45f + zing.Bp * 0.6f) * env + hp.High(rng.Next()) * 0.2f * Env(t, 0.002f);
            }
            return x;
        }

        // ---------------- Units and the road ----------------

        static float[] Thud(int rate, ref Rng rng, float dur, float pitch)
        {
            var x = Buf(rate, dur);
            float lp = 0f, a = Lp(600f * pitch, rate), phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * a;
                phase += TwoPi * 60f * pitch / rate;
                x[i] = (float)Math.Sin(phase) * Env(t, 0.06f) + lp * 1.2f * Env(t, 0.12f) * Math.Min(1f, t / 0.005f);
            }
            return x;
        }

        /// <summary>One crunch of a boot in sand: a short band of noise with grainy amplitude.</summary>
        static void Crunch(float[] x, int at, int rate, ref Rng rng, float centre, float gain)
        {
            var bp = Svf.Of(centre, 0.8f, rate);
            int n = (int)(0.09f * rate);
            float grain = 1f;
            for (int i = 0; i < n && at + i < x.Length; i++)
            {
                float t = i / (float)rate;
                if (i % (rate / 400) == 0) grain = 0.55f + 0.6f * rng.Unit(); // grainy but no lone spike sets the level
                bp.Run(rng.Next());
                x[at + i] += (bp.Bp * grain + bp.Lp * 0.5f) * gain * Dsp.Ahr(t, 0.008f, 0.01f, 0.025f);
            }
        }

        /// <summary>Two footsteps on sand.</summary>
        static float[] Steps(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.55f);
            Crunch(x, (int)(0.005f * rate), rate, ref rng, 1100f * (1f + 0.15f * k), 1f);
            Crunch(x, (int)((0.27f + 0.03f * k) * rate), rate, ref rng, 950f * (1f + 0.15f * k), 0.85f);
            return x;
        }

        /// <summary>A horse at a canter: three hoof falls, twice, on packed ground.</summary>
        static float[] Hooves(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.75f);
            float[] at = { 0f, 0.08f, 0.15f, 0.36f, 0.44f, 0.51f };
            for (int h = 0; h < at.Length; h++)
            {
                var hoof = Knock(rate, ref rng, 0.08f, 0.55f + 0.12f * k + rng.Unit() * 0.1f);
                Add(x, hoof, (int)((at[h] + rng.Unit() * 0.01f) * rate), h % 3 == 0 ? 1f : 0.7f);
                Crunch(x, (int)(at[h] * rate), rate, ref rng, 700f, 0.25f);
            }
            return x;
        }

        /// <summary>A whinny: a nasal, shaking tone rising then falling, with breath.</summary>
        static float[] Whinny(int rate, ref Rng rng, float k)
        {
            float dur = 1.0f + 0.1f * k;
            var x = Buf(rate, dur);
            float phase = 0f;
            var f1 = Svf.Of(900f, 2f, rate); var f2 = Svf.Of(2300f, 3f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, u = t / dur;
                float contour = u < 0.2f ? 600f + 500f * (u / 0.2f) : 1100f - 600f * ((u - 0.2f) / 0.8f);
                float hz = contour * (1f + 0.06f * k) * (1f + 0.05f * (float)Math.Sin(TwoPi * (11f + 4f * u) * t));
                phase = Dsp.Wrap(phase + hz / rate);
                float src = Dsp.Saw(phase, hz / rate) * 0.6f + rng.Next() * 0.5f; // a breathy throat, not a pulse wave
                f1.Run(src); f2.Run(src);
                float env = Math.Min(1f, t / 0.05f) * (u < 0.7f ? 1f : Env(t - 0.7f * dur, 0.1f));
                x[i] = (f1.Bp + f2.Bp * 0.6f) * env;
            }
            Add(x, Thud(rate, ref rng, 0.3f, 0.7f), (int)(0.75f * dur * rate), 0.05f); // a snort
            return x;
        }

        /// <summary>A wagon rolling by: rumble, a wheel squeak per turn, and rattling boards.</summary>
        static float[] Wagon(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            float lp = 0f, phase = 0f;
            float turn = 0.52f * (1f + 0.08f * k);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * Lp(180f, rate);
                float cyc = (t % turn) / turn;
                float squeakEnv = Dsp.Bump(cyc - 0.3f, 0.18f);
                float sq = 620f + 120f * cyc + 30f * k;
                phase += TwoPi * sq / rate;
                float rattle = Env(t % 0.13f, 0.01f) * rng.Next();
                x[i] = (lp * 2.5f + (float)Math.Sin(phase) * 0.12f * squeakEnv + rattle * 0.3f) * Dsp.Bump(t, 1.6f);
            }
            return x;
        }

        // wiring: a steam whistle, two reedy chords (the second a little lower), breath on top.
        static float[] Whistle(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.6f);
            float[] chord = { 523.25f, 622.25f, 783.99f };
            float lp = 0f;
            float p = 1f + 0.01f * k;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float bend = t < 0.7f ? 1f : 0.94f;
                float env = Math.Min(1f, t / 0.05f) * (t < 0.62f ? 1f : t < 0.72f ? 0.35f : 1f) * (t < 1.35f ? 1f : Env(t - 1.35f, 0.08f));
                float v = 0f;
                for (int c = 0; c < chord.Length; c++) v += (float)Math.Sin(TwoPi * chord[c] * p * bend * t + 0.3f * Math.Sin(TwoPi * 6f * t));
                lp += (rng.Next() - lp) * Lp(3000f, rate);
                x[i] = (v * 0.3f + lp * 0.35f) * env;
            }
            return x;
        }

        // wiring: a train going by: low rolling noise with a chuff on every beat and the clack of rail joints.
        static float[] Rumble(int rate, ref Rng rng)
        {
            var x = Buf(rate, 3.2f);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * Lp(140f, rate);
                lp2 += (rng.Next() - lp2) * Lp(1400f, rate);
                float chuff = Env(t % 0.36f, 0.06f);
                float clack = Env((t + 0.1f) % 0.8f, 0.012f);
                float swell = (float)Math.Sin(Math.PI * Math.Min(1f, t / 3.2f));
                x[i] = (lp * 3f + lp2 * 0.5f * chuff + rng.Next() * 0.35f * clack) * swell;
            }
            return x;
        }

        // ---------------- Buildings and money ----------------

        /// <summary>Hammer blows on timber (a nail's ping on top); the finished building rings a small bell.</summary>
        static float[] Hammer(int rate, ref Rng rng, int knocks, bool ding, float k)
        {
            var x = Buf(rate, ding ? 1.1f : knocks == 1 ? 0.25f : 0.45f);
            for (int n = 0; n < knocks; n++)
            {
                int at = (int)((n * 0.15f + 0.01f * rng.Unit()) * rate);
                Add(x, Knock(rate, ref rng, 0.2f, 1f + 0.06f * n + 0.08f * k), at, 1f);
                // The nail: a short metallic ping.
                float f = 2350f * (1f + 0.05f * k + 0.03f * n);
                Strike(x, at / (float)rate, rate, f, 0.025f, 0.16f, 1f, 1.48f, 2.61f);
            }
            if (ding) Add(x, Bell(rate, 880f, 0.6f), (int)(knocks * 0.15f * rate), 0.35f);
            return x;
        }

        /// <summary>A building on fire (played over and over while it burns): a low roar with crackles and pops.</summary>
        static float[] Burning(int rate, ref Rng rng)
        {
            var x = Buf(rate, 1.6f);
            float lp = 0f, lp2 = 0f;
            var bp = Svf.Of(2200f, 1.5f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float w = rng.Next();
                lp += (w - lp) * Lp(300f, rate);
                lp2 += (lp - lp2) * Lp(120f, rate);
                bp.Run(w);
                float crackle = rng.Unit() > 0.9965f ? 1f : 0f;
                x[i] = (lp * 1.4f + lp2 * 1.5f) * (0.8f + 0.2f * (float)Math.Sin(TwoPi * 1.3f * t)) + crackle * rng.Next() * 0.9f + bp.Bp * 0.05f;
                x[i] *= Dsp.Bump(t, 1.6f);
            }
            var pop = OnePole.Of(2500f, rate);
            for (int p = 0; p < 5; p++)
            {
                int at = (int)(rng.Range(0.1f, 1.4f) * rate);
                for (int i = 0; i < rate / 100 && at + i < x.Length; i++) x[at + i] += pop.Low(rng.Next()) * 0.8f * Env(i / (float)rate, 0.002f);
            }
            return x;
        }

        /// <summary>Timber crashing down: a rumble, a noise roar and splintering cracks.</summary>
        static float[] Crash(int rate, ref Rng rng, float dur, float size)
        {
            var x = Buf(rate, dur);
            float lp = 0f, a = Lp(700f / size, rate), phase = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                lp += (rng.Next() - lp) * a;
                phase += TwoPi * (48f / size) / rate;
                x[i] = lp * 2.2f * Env(t, 0.45f * size) * Math.Min(1f, t / 0.02f) + (float)Math.Sin(phase) * 0.6f * Env(t, 0.35f * size);
            }
            for (int n = 0; n < 7; n++)
                Add(x, Knock(rate, ref rng, 0.15f, 0.7f + rng.Unit() * 0.8f), (int)(rng.Unit() * 0.6f * dur * rate), 0.5f * (1f - n / 9f));
            return x;
        }

        static readonly float[] CoinModes = { 1f, 1.68f, 2.41f, 3.32f };
        static readonly float[] CoinGains = { 1f, 0.7f, 0.45f, 0.3f };

        /// <summary>Coins dropped on a counter: a few bright metal clinks, then a settling ring.</summary>
        static float[] Coins(int rate, ref Rng rng, int v)
        {
            var x = Buf(rate, 0.7f);
            int count = 3 + v % 3;
            float t0 = 0.002f;
            var gains = (float[])CoinGains.Clone();
            for (int c = 0; c < count; c++)
            {
                // Each coin a struck silver disc: inharmonic plate modes, detuned, each ringing its own short time.
                float f = rng.Range(2300f, 3500f);
                gains[1] = rng.Range(0.4f, 0.9f); gains[2] = rng.Range(0.25f, 0.6f); gains[3] = rng.Range(0.1f, 0.4f);
                Resonate(x, t0, rate, ref rng, f, rng.Range(0.035f, 0.07f), 1f - c * 0.12f, rng.Range(0.0003f, 0.0006f), 9000f, 0.6f, 0f, CoinModes, gains);
                t0 += rng.Range(0.04f, 0.11f);
            }
            // The last one rolls on its edge and settles: ticks closing up, fainter and fainter.
            float gap = 0.045f, sf = rng.Range(2600f, 3300f);
            for (int c = 0; c < 6 && t0 + 0.05f < 0.66f; c++)
            {
                Resonate(x, t0, rate, ref rng, sf * rng.Range(0.98f, 1.02f), 0.012f, 0.3f * (1f - c / 7f), 0.0003f, 9000f, 0.5f, 0f, CoinModes, null);
                t0 += gap; gap *= 0.72f;
            }
            var lp = OnePole.Of(3000f, rate);
            for (int i = 0; i < x.Length; i++) x[i] = lp.Low(x[i]) * 0.6f + x[i] * 0.4f;
            return x;
        }

        // ---------------- Heroes ----------------

        /// <summary>A hero falls: the body hits the dirt, the revolver clatters away, dust, and one low toll far off.</summary>
        static float[] HeroDeath(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.3f);
            Add(x, Thud(rate, ref rng, 0.5f, 1f + 0.05f * k), (int)(0.01f * rate), 1.1f);
            Add(x, Thud(rate, ref rng, 0.4f, 0.8f), (int)(0.16f * rate), 0.6f);
            Strike(x, 0.12f, rate, 1450f * (1f + 0.04f * k), 0.03f, 0.3f, 1f, 2.32f, 3.85f);
            Strike(x, 0.21f, rate, 1380f * (1f + 0.04f * k), 0.025f, 0.18f, 1f, 2.32f, 3.85f);
            Roar(x, 0.05f, 0.7f, rate, ref rng, 900f, 0.6f);
            Add(x, Bell(rate, 146.83f * (1f + 0.01f * k), 1.05f), (int)(0.22f * rate), 0.55f);
            return x;
        }

        static readonly float[] HandBellModes = { 1f, 1.52f, 2.43f, 2.94f, 4.27f }, HandBellGains = { 1f, 0.45f, 0.35f, 0.28f, 0.12f };
        static readonly float[] RodModes = { 1f, 2.71f, 5.33f, 8.86f };

        /// <summary>A level gained: a brass hand bell swung twice, the clapper's tick and the bell's own beating ring.</summary>
        static float[] HandBell(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.9f);
            float f = 880f * (1f + 0.012f * k);
            Resonate(x, 0.003f, rate, ref rng, f, 0.2f, 1f, 0.0008f, 7000f, 1.2f, 1.3f, HandBellModes, HandBellGains);
            Resonate(x, 0.17f + 0.012f * rng.Unit(), rate, ref rng, f * 1.002f, 0.17f, 0.62f, 0.0008f, 6000f, 0.2f, 1.3f, HandBellModes, HandBellGains);
            return x;
        }

        /// <summary>A hero back on their feet: one low hand bell, a struck steel triangle over it, a breath of air rising.</summary>
        static float[] Respawn(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.1f);
            Sweep(x, 0f, 0.95f, rate, ref rng, 350f, 1500f, 1.1f, 0.5f);
            Resonate(x, 0.02f, rate, ref rng, 293.66f * (1f + 0.006f * k), 0.16f, 0.9f, 0.0015f, 4000f, 0.15f, 0.9f, HandBellModes, HandBellGains);
            Resonate(x, 0.05f, rate, ref rng, 1180f * (1f + 0.01f * k), 0.13f, 0.4f, 0.0005f, 9000f, 0.2f, 0f, RodModes, null);
            return x;
        }

        static float[] Burst(int rate, ref Rng rng)
        {
            var x = Buf(rate, 0.95f);
            for (int n = 0; n < 3; n++)
                Add(x, Gunshot(rate, ref rng, 0.4f, 0.006f, 150f + n * 12f, 0.05f, 4200f, 0.08f, 0f, 0f), (int)((n * 0.085f + 0.01f * rng.Unit()) * rate), 1f - n * 0.1f);
            return x;
        }

        /// <summary>A soft reed-organ swell on a minor triad.</summary>
        static float[] Hymn(int rate, float k)
        {
            var x = Buf(rate, 1.5f);
            float[] f = { 220f, 261.63f, 329.63f };
            float p = 1f + 0.03f * k;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int m = 0; m < f.Length; m++)
                {
                    float ph = TwoPi * f[m] * p * t * (1f + 0.002f * (float)Math.Sin(TwoPi * 4.5f * t + m));
                    v += (float)(Math.Sin(ph) + 0.3 * Math.Sin(2 * ph) + 0.12 * Math.Sin(3 * ph));
                }
                float env = Math.Min(1f, t / 0.3f) * (t < 1.0f ? 1f : Env(t - 1.0f, 0.18f));
                x[i] = v * env;
            }
            return x;
        }

        static float[] Stun(int rate, ref Rng rng, float k)
        {
            var x = Thump(rate, ref rng, 1.0f, 70f, 0.08f, 900f);
            float[] f = { 523f, 1307f, 2110f, 2870f };
            float p = 1f + 0.04f * k;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int m = 0; m < f.Length; m++) v += (float)Math.Sin(TwoPi * f[m] * p * t) * Env(t, 0.35f / (1 + m)) / (1 + m);
                x[i] += v * 0.5f;
            }
            return x;
        }

        static float[] Ambush(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.6f);
            float lp = 0f, len = 0.35f * (1f + 0.1f * k);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float cut = 300f + 3000f * (float)Math.Sin(Math.PI * Math.Min(1f, t / len));
                lp += (rng.Next() - lp) * Lp(cut, rate);
                x[i] = lp * (float)Math.Sin(Math.PI * Math.Min(1f, t / len)) * 0.9f;
            }
            // The click of a hammer drawn back.
            Add(x, Knock(rate, ref rng, 0.05f, 3.2f), (int)(0.38f * rate), 0.6f);
            Add(x, Knock(rate, ref rng, 0.05f, 3.8f), (int)(0.45f * rate), 0.5f);
            return x;
        }

        /// <summary>A generic ability: a rising whoosh of band-passed noise with a shimmering fifth on top.</summary>
        static float[] Cast(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.8f);
            var bp = Svf.Of(400f, 2f, rate);
            float root = 440f * (1f + 0.06f * k);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                bp.Set(400f + 2600f * Math.Min(1f, t / 0.45f), 2f, rate);
                bp.Run(rng.Next());
                float shimmer = (float)(Math.Sin(TwoPi * root * t) + Math.Sin(TwoPi * root * 1.5f * t)) * 0.25f * Dsp.Ahr(t - 0.2f, 0.15f, 0.1f, 0.15f);
                x[i] = bp.Bp * Dsp.Bump(t, 0.6f) + shimmer;
            }
            return x;
        }

        // ---------------- The world and alerts ----------------

        /// <summary>A brass-like horn call: a band-limited saw through a swelling low-pass, rising from low to high.</summary>
        static float[] Horn(int rate, float low, float high, float dur)
        {
            var x = Buf(rate, dur);
            var rng = new Rng((int)(low * 17f));
            var breath = Svf.Of(1100f, 0.9f, rate);
            float phase = 0f, lp = 0f, lp2 = 0f, split = dur * 0.33f, lip = 0f, want = 0f, f = low;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                if (i % (rate / 25) == 0) want = rng.Next();
                lip += (want - lip) * 0.002f;
                // The player's lips slur up to the upper note (a few ms), not a jump; the pitch wanders a hair.
                f += ((t < split ? low : high) - f) * 0.004f;
                float hz = f * (1f + 0.006f * (float)Math.Sin(TwoPi * 5f * t) + 0.003f * lip);
                phase = Dsp.Wrap(phase + hz / rate);
                float saw = Dsp.Saw(phase, hz / rate);
                float env = Math.Min(1f, t / 0.12f) * (t < dur - 0.4f ? 1f : Env(t - (dur - 0.4f), 0.12f));
                lp += (saw - lp) * Lp(500f + 900f * env, rate);
                lp2 += (lp - lp2) * Lp(2500f, rate);
                breath.Run(rng.Next());
                x[i] = (lp2 + breath.Bp * 0.06f) * env;
            }
            return x;
        }

        /// <summary>A ranch's dinner triangle rung fast: the alarm that the town is under attack. A steel rod's
        /// inharmonic modes, struck by an iron beater round the inside corners (each blow lands elsewhere, so its
        /// partials differ), every ring overlapping the next.</summary>
        static float[] Triangle(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.3f);
            float f = 1320f * (1f + 0.03f * k);
            var g = new float[RodModes.Length];
            for (int hit = 0; hit < 6; hit++)
            {
                g[0] = 1f; g[1] = rng.Range(0.3f, 0.7f); g[2] = rng.Range(0.15f, 0.45f); g[3] = rng.Range(0.05f, 0.2f);
                float at = hit * 0.11f + 0.008f * rng.Unit() + 0.002f;
                Resonate(x, at, rate, ref rng, f * rng.Range(0.997f, 1.003f), 0.3f, hit % 2 == 0 ? 1f : 0.75f, 0.0004f, 9000f, 1.4f, 0f, RodModes, g);
            }
            var lp = OnePole.Of(4500f, rate);
            for (int i = 0; i < x.Length; i++) x[i] = lp.Low(x[i]);
            return x;
        }

        /// <summary>A great bird's screech: a falling, warbling FM tone with breath.</summary>
        static float[] Cry(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 1.1f);
            float phase = 0f, mod = 0f, lp = 0f, top = 1700f * (1f + 0.05f * k);
            var tame = OnePole.Of(3500f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float hz = top - 800f * Math.Min(1f, t / 0.9f) + 60f * (float)Math.Sin(TwoPi * 9f * t);
                mod += TwoPi * hz * 0.5f / rate;
                phase += TwoPi * hz / rate + 0.9f * (float)Math.Sin(mod) * TwoPi * 40f / rate;
                lp += (rng.Next() - lp) * Lp(3000f, rate);
                float env = Math.Min(1f, t / 0.06f) * (t < 0.7f ? 1f : Env(t - 0.7f, 0.12f));
                x[i] = tame.Low(((float)Math.Sin(phase) * 0.8f + lp * 0.3f) * env);
            }
            return x;
        }

        static float[] Thunder(int rate, ref Rng rng)
        {
            var x = Buf(rate, 3.2f);
            var hp = OnePole.Of(1500f, rate);
            float lp = 0f, lp2 = 0f, a = Lp(220f, rate), b = Lp(90f, rate), wob = 1f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float w = rng.Next();
                lp += (w - lp) * a;
                lp2 += (lp - lp2) * b;
                if (i % (rate / 12) == 0) wob = 0.5f + rng.Unit();
                float rumble = (lp * 3f + lp2 * 6f) * wob * Env(t, 1.1f) * Math.Min(1f, t / 0.08f);
                x[i] = hp.High(w) * 0.6f * Env(t, 0.03f) + rumble;
            }
            return x;
        }

        /// <summary>A bell: inharmonic partials with their own decays.</summary>
        public static float[] Bell(int rate, float hz, float dur)
        {
            var x = Buf(rate, dur);
            // A founder's tuned bell: hum, prime, minor third, fifth, octave, twelfth, double octave. A cast bell is
            // never quite round, so each partial is a pair a hair apart that beats slowly; the clapper's iron strike
            // is a short burst of noise at the start.
            float[] r = { 0.5f, 1f, 1.189f, 1.498f, 2f, 2.997f, 4f };
            float[] g = { 0.5f, 1f, 0.6f, 0.45f, 0.35f, 0.22f, 0.15f };
            var rng = new Rng((int)(hz * 100f) + (int)(dur * 1000f));
            var split = new float[r.Length]; var tune = new float[r.Length];
            for (int m = 0; m < r.Length; m++) { split[m] = rng.Range(0.4f, 1.8f); tune[m] = 1f + rng.Range(-0.002f, 0.002f); }
            var hp = OnePole.Of(2500f, rate); var clap = OnePole.Of(6000f, rate);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int m = 0; m < r.Length; m++)
                {
                    float f = hz * r[m] * tune[m];
                    v += g[m] * (float)(Math.Sin(TwoPi * f * t) + 0.6 * Math.Sin(TwoPi * (f + split[m]) * t + m)) * 0.62f * Env(t, dur * 0.35f / (1 + m * 0.4f));
                }
                float strike = t < 0.03f ? clap.Low(hp.High(rng.Next())) * 0.5f * Env(t, 0.004f) : 0f;
                x[i] = (v * Math.Min(1f, t / 0.0015f) + strike) * Math.Min(1f, (dur - t) / (0.4f * dur)); // rings out to nothing: cut off short it clicked
            }
            return x;
        }

        static float[] SundownSting(int rate, ref Rng rng)
        {
            var x = Buf(rate, 3.6f);
            float[] notes = { 293.66f, 220f, 174.61f, 146.83f };
            for (int n = 0; n < notes.Length; n++) Dsp.Pluck(x, (int)(n * 0.45f * rate), rate, notes[n], 3.6f - n * 0.45f, 1f, 0.55f, 2.5f, 0.2f, ref rng);
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate;
                float drone = (float)(Math.Sin(TwoPi * 73.42f * t) + 0.5 * Math.Sin(TwoPi * 110f * t));
                x[i] += drone * 0.25f * Math.Min(1f, t / 0.8f) * Env(Math.Max(0f, t - 2f), 0.5f);
            }
            return x;
        }

        /// <summary>A small desert bird: a few quick whistled chirps; each variant is its own call.</summary>
        static float[] Bird(int rate, ref Rng rng, int v)
        {
            var x = Buf(rate, 0.9f);
            int chirps = 2 + v % 3;
            float t0 = 0.01f, baseHz = 2600f + 350f * v;
            for (int c = 0; c < chirps; c++)
            {
                float len = rng.Range(0.05f, 0.11f), up = (v % 2 == 0) ? 1f : -1f;
                float phase = 0f;
                int at = (int)(t0 * rate), n = (int)(len * rate);
                for (int i = 0; i < n && at + i < x.Length; i++)
                {
                    float u = i / (float)n;
                    float hz = baseHz * (1f + up * 0.35f * u) * (1f + 0.04f * (float)Math.Sin(TwoPi * 60f * u * len));
                    phase += TwoPi * hz / rate;
                    x[at + i] += (float)Math.Sin(phase) * (float)Math.Sin(Math.PI * u);
                }
                t0 += len + rng.Range(0.03f, 0.12f);
            }
            return x;
        }

        /// <summary>Old timber creaking under load: stick-slip pulses at a wandering rate through a wooden band-pass.</summary>
        static float[] Creak(int rate, ref Rng rng, float k)
        {
            float dur = 0.8f + 0.15f * k;
            var x = Buf(rate, dur);
            var bp = Svf.Of(700f * (1f + 0.15f * k), 4f, rate); var bp2 = Svf.Of(1600f, 5f, rate);
            float next = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float t = i / (float)rate, u = t / dur;
                float pulse = 0f;
                if (t >= next) { pulse = 1f; next = t + 1f / (55f + 70f * (float)Math.Sin(Math.PI * u) + 8f * rng.Next()); }
                bp.Run(pulse); bp2.Run(pulse);
                x[i] = (bp.Bp + bp2.Bp * 0.4f) * Dsp.Bump(t, dur);
            }
            return x;
        }

        // ---------------- Interface (the wooden parts are in Synth.World.cs) ----------------

        /// <summary>A hero's chat line: a pen nib's brass tick on the paper, a leather flick, a second softer tick.</summary>
        static float[] Tick(int rate, ref Rng rng, float k)
        {
            var x = Buf(rate, 0.16f);
            float f = 2050f * (1f + 0.04f * k);
            Resonate(x, 0.002f, rate, ref rng, f, 0.018f, 1f, 0.0005f, 8000f, 0.8f, 0f, BrassModes, null);
            Sweep(x, 0.004f, 0.045f, rate, ref rng, 2600f, 1700f, 0.8f, 0.35f);
            Resonate(x, 0.068f + 0.006f * rng.Unit(), rate, ref rng, f * rng.Range(0.9f, 0.97f), 0.015f, 0.6f, 0.0005f, 7000f, 0.45f, 0f, BrassModes, null);
            return x;
        }

        static readonly float[] BrassModes = { 1f, 2.32f, 3.85f };
    }
}
