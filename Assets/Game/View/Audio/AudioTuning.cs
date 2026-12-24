using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One sound's mix settings from audio.json, by its string id (see <see cref="Synth.Id"/>).</summary>
    [Serializable]
    public class SoundTuning
    {
        public string id;
        /// <summary>Volume of one voice at the listener, 0..1 (times the clip's own peak).</summary>
        public float gain = 0.3f;
        /// <summary>At most this many voices of the sound at once, and never two starts closer than minInterval seconds.</summary>
        public int maxVoices = 2;
        public float minInterval = 0.05f;
        /// <summary>Higher wins when the mix is full: it may cut a lower one short. At or above the duck's minPriority it ducks the music.</summary>
        public int priority = 1;
        /// <summary>Played from its place in the world (distance and zoom from the camera); false: heard everywhere.</summary>
        public bool spatial = true;
        /// <summary>Random pitch spread, +/- this fraction, so repeats do not sound identical.</summary>
        public float pitchSpread = 0.03f;
        /// <summary>Random start delay up to this many seconds, so a tick's shots spread out instead of landing together.</summary>
        public float jitter = 0f;
        /// <summary>Sounds of one kind share a cap on voices (see <see cref="AudioTuning.groups"/>); empty: none.</summary>
        public string group = "";
    }

    /// <summary>A kind of sound (gunfire, blows, monsters): at most this many voices of it at once, whatever the mix of its sounds.</summary>
    [Serializable]
    public class GroupTuning
    {
        public string id;
        public int maxVoices = 4;
    }

    /// <summary>A weather's loop while its spell is on, and how loud of ambience.weatherGain.</summary>
    [Serializable]
    public class WeatherBed
    {
        public string id, bed;
        public float gain = 1f;
    }

    [Serializable]
    public class SoundMap
    {
        /// <summary>A unit, building or ability kind id, and the sound id it makes.</summary>
        public string id, sound;
    }

    [Serializable]
    public class ListenerTuning
    {
        /// <summary>Full volume within refDistance + refPerHeight * camera height of the camera's focus (tiles), then
        /// falling off as 1 / (1 + (d/ref)^2), silent past cutoff * ref.</summary>
        public float refDistance = 4f, refPerHeight = 0.45f, cutoff = 2.6f;
        /// <summary>Zoomed fully out (maxHeight) the world is this much quieter than zoomed fully in (minHeight).</summary>
        public float minHeight = 12f, maxHeight = 45f, farZoomGain = 0.55f;
        /// <summary>Stereo pan: the offset across the screen (tiles per unit of pan) is panWidth * ref, at most maxPan.</summary>
        public float panWidth = 1.6f, maxPan = 0.6f;
    }

    /// <summary>Music levels and how the songs follow the match (see <see cref="MatchMusic"/>).</summary>
    [Serializable]
    public class MusicTuning
    {
        /// <summary>The fight level (see <see cref="AudioEvents.Combat"/>) at which a fight song starts, and the share of it below which the fight is over.</summary>
        public float tensionAt = 14f, fightOver = 0.2f;
        /// <summary>Seconds a fight song takes to come in and to go, and any other song.</summary>
        public float rise = 3f, fall = 7f, fade = 2f;
        /// <summary>Seconds without music after every song.</summary>
        public float rest = 35f;
        /// <summary>The second each fight song starts at (fight2 opens too softly for a fight).</summary>
        public float[] fightFrom = { 0f, 52f };
        /// <summary>How loud the title song is on the end screen, of its level in the menu.</summary>
        public float endLevel = 0.5f;
        /// <summary>Level of the stings and the faction motifs.</summary>
        public float cueGain = 0.2f;
        /// <summary>Level of the recorded songs (title, calm, fight, defeat).</summary>
        public float recordedGain = 0.16f;
    }

    /// <summary>Big moments duck the music: down by depth, attack and release in seconds.</summary>
    [Serializable]
    public class DuckTuning
    {
        public float depth = 0.45f, attack = 0.06f, release = 1.4f;
        public int minPriority = 7;
    }

    [Serializable]
    public class AmbienceTuning
    {
        /// <summary>Level of the map's wind bed, and of a positional loop (campfire, river) under the camera.</summary>
        public float windGain = 0.1f, emitterGain = 0.16f;
        /// <summary>Level of the weather's loop (rain, blizzard, dust) over the wind, at full.</summary>
        public float weatherGain = 0.1f;
        /// <summary>Seconds between distant birds and between creaks of timber, at random in the range.</summary>
        public float birdMin = 5f, birdMax = 14f, creakMin = 9f, creakMax = 22f;
    }

    /// <summary>How often the match's movement and building sounds are sampled near the camera, in ticks.</summary>
    [Serializable]
    public class MovementTuning
    {
        public int stepsEvery = 3, hoovesEvery = 4, wagonEvery = 12, hammerEvery = 4, burnEvery = 14;
        /// <summary>A building below this fraction of its health burns.</summary>
        public float burnBelow = 0.4f;
        /// <summary>Ticks between two "the town is under attack" alerts, and between two alarms for a tower.</summary>
        public int attackAlertTicks = 200, towerAlertTicks = 60;
        /// <summary>How often the work at the resource points (axe, pick, scythe) is sampled near the camera, and one wood load in this many fells a tree.</summary>
        public int workEvery = 8, treeFallOneIn = 3;
        /// <summary>Ticks between two "the stores are empty" knocks while the town starves.</summary>
        public int shortageTicks = 400;
        /// <summary>Gold (milli) gained in a tick that rings the coins, and spent by the player's own order that rings the till.</summary>
        public int coinsAt = 150000, tillAt = 20000;
        /// <summary>Ticks between a choice opening (a play style, a pair, a perk) and its tone.</summary>
        public int choiceTicks = 20;
        /// <summary>One shot in this many at a building also ricochets.</summary>
        public int ricochetOneIn = 5;
    }

    [Serializable]
    public class MapWind
    {
        public string layout, wind;
        /// <summary>The loop heard at the map's water ("" : the river).</summary>
        public string water = "";
        /// <summary>No songbirds: snow, lava, the night swamp.</summary>
        public bool noBirds;
    }

    /// <summary>
    /// The audio mix's numbers, read from Resources/audio.json (view only, so it lives beside the audio code rather than
    /// in the sim's defs.json). Missing sounds fall back to the defaults of <see cref="SoundTuning"/>.
    /// </summary>
    [Serializable]
    public class AudioTuning
    {
        public const string ResourceName = "audio";

        public int sampleRate = 44100;
        /// <summary>Pooled AudioSources for one-shots.</summary>
        public int maxVoices = 24;
        /// <summary>The sum of every playing voice's peak amplitude (beds included) is kept under this, so the mix cannot clip.</summary>
        public float mixBudget = 0.94f;
        /// <summary>The finished mix is lifted this many times (see <see cref="Loudness"/>).</summary>
        public float loudness = 5f;
        /// <summary>A voice that would get less than this fraction of its wanted level is dropped instead.</summary>
        public float minGrant = 0.35f;
        public ListenerTuning listener = new ListenerTuning();
        public MusicTuning music = new MusicTuning();
        public DuckTuning duck = new DuckTuning();
        public AmbienceTuning ambience = new AmbienceTuning();
        public MovementTuning movement = new MovementTuning();
        public List<MapWind> maps = new List<MapWind>();
        public List<SoundTuning> sounds = new List<SoundTuning>();
        /// <summary>What each unit and hero fights with, by ear, per id: the weapon it is drawn with (see FigureStyle). Unlisted: unarmed, silent.</summary>
        public List<SoundMap> weapons = new List<SoundMap>();
        /// <summary>What a unit sounds like under way and when it falls, per id; unlisted: boots, and a body.</summary>
        public List<SoundMap> steps = new List<SoundMap>(), falls = new List<SoundMap>();
        /// <summary>Tower fire per building id; unlisted towers use weapon.tower.</summary>
        public List<SoundMap> towers = new List<SoundMap>();
        /// <summary>What a hero hears of a well (a building with an effect on a cooldown), per building id; unlisted: well.water.</summary>
        public List<SoundMap> wells = new List<SoundMap>();
        /// <summary>What each map event sounds like, per event id; unlisted: world.rockslide.</summary>
        public List<SoundMap> mapEvents = new List<SoundMap>();
        /// <summary>Caps per kind of sound.</summary>
        public List<GroupTuning> groups = new List<GroupTuning>();
        /// <summary>The loop of each weather, per weather id; unlisted weathers are silent.</summary>
        public List<WeatherBed> weather = new List<WeatherBed>();
        /// <summary>A power's sound by the id of the ability, hero or play style, or, for ids not listed, by the ability's kind or look; the rest use ability.cast.</summary>
        public List<SoundMap> abilities = new List<SoundMap>();

        [NonSerialized] SoundTuning[] bySound;
        [NonSerialized] Dictionary<string, Sound> weaponBy, stepBy, fallBy, towerBy, abilityBy, wellBy, eventBy;
        [NonSerialized] int[] groupOf, groupMax;

        public static AudioTuning Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            var t = asset != null ? JsonUtility.FromJson<AudioTuning>(asset.text) : new AudioTuning();
            t.Index();
            return t;
        }

        public void Index()
        {
            int n = Synth.Count;
            bySound = new SoundTuning[n];
            if (sounds != null)
                foreach (var s in sounds)
                    if (s != null && Synth.TryParse(s.id, out Sound id)) bySound[(int)id] = s;
            for (int i = 0; i < n; i++) if (bySound[i] == null) bySound[i] = new SoundTuning { id = Synth.Id((Sound)i) };
            weaponBy = Map(weapons); stepBy = Map(steps); fallBy = Map(falls); towerBy = Map(towers); abilityBy = Map(abilities);
            wellBy = Map(wells); eventBy = Map(mapEvents);
            int kinds = groups != null ? groups.Count : 0;
            groupMax = new int[kinds];
            groupOf = new int[n];
            for (int g = 0; g < kinds; g++) groupMax[g] = groups[g].maxVoices;
            for (int i = 0; i < n; i++)
            {
                groupOf[i] = -1;
                for (int g = 0; g < kinds; g++) if (!string.IsNullOrEmpty(bySound[i].group) && groups[g].id == bySound[i].group) groupOf[i] = g;
            }
        }

        static Dictionary<string, Sound> Map(List<SoundMap> list)
        {
            var d = new Dictionary<string, Sound>();
            if (list != null)
                foreach (var m in list)
                    if (m != null && m.id != null && Synth.TryParse(m.sound, out Sound s)) d[m.id] = s;
            return d;
        }

        public SoundTuning For(Sound s) { return bySound[(int)s]; }

        public bool Weapon(string unitId, out Sound s) { return weaponBy.TryGetValue(unitId ?? "", out s); }
        public Sound StepOf(string unitId) { return stepBy.TryGetValue(unitId ?? "", out var s) ? s : Sound.Footsteps; }
        public Sound FallOf(string unitId) { return fallBy.TryGetValue(unitId ?? "", out var s) ? s : Sound.UnitDown; }
        public bool Tower(string buildingId, out Sound s) { return towerBy.TryGetValue(buildingId ?? "", out s); }
        /// <summary>The cast sound of an ability id or kind.</summary>
        public bool Ability(string idOrKind, out Sound s) { return abilityBy.TryGetValue(idOrKind ?? "", out s); }
        public Sound AbilityOf(string id, string kind) { return Ability(id, out var s) || Ability(kind, out s) ? s : Sound.AbilityCast; }
        public bool Well(string buildingId, out Sound s) { return wellBy.TryGetValue(buildingId ?? "", out s); }
        public bool MapEvent(string eventId, out Sound s) { return eventBy.TryGetValue(eventId ?? "", out s); }
        /// <summary>Per sound the index of its kind (-1 none), and per kind its cap.</summary>
        public int[] GroupOf { get { return groupOf; } }
        public int[] GroupMax { get { return groupMax; } }

        MapWind MapOf(string layout)
        {
            if (maps != null) foreach (var m in maps) if (m != null && m.layout == layout) return m;
            return null;
        }

        /// <summary>The loop at a layout's water, and whether songbirds live there.</summary>
        public Bed WaterFor(string layout) { var m = MapOf(layout); return m != null && Beds.TryParse(m.water, out var b) ? b : Bed.River; }
        public bool BirdsOn(string layout) { var m = MapOf(layout); return m == null || !m.noBirds; }

        /// <summary>The loop of a weather and its level 0..1; false for weathers without one.</summary>
        public bool WeatherFor(string id, out Bed bed, out float gain)
        {
            bed = default; gain = 0f;
            if (weather == null || id == null) return false;
            for (int i = 0; i < weather.Count; i++)
                if (weather[i] != null && weather[i].id == id && Beds.TryParse(weather[i].bed, out bed)) { gain = Mathf.Clamp01(weather[i].gain); return true; }
            return false;
        }

        /// <summary>The wind bed for a map layout (by its enum name), the desert wind if none is listed.</summary>
        public Bed WindFor(string layout)
        {
            if (maps != null)
                foreach (var m in maps)
                    if (m != null && m.layout == layout && Beds.TryParse(m.wind, out var b)) return b;
            return Bed.WindDesert;
        }
    }
}
