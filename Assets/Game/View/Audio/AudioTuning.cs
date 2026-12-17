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

    /// <summary>Music levels and how the layers follow the match.</summary>
    [Serializable]
    public class MusicTuning
    {
        /// <summary>Level of a music layer at full (times the clip's peak).</summary>
        public float gain = 0.16f;
        /// <summary>The fight level (see <see cref="AudioEvents.Combat"/>) at which the tension layer is fully in.</summary>
        public float tensionAt = 6f;
        /// <summary>Seconds to cross-fade into and out of tension.</summary>
        public float rise = 2.5f, fall = 6f;
        /// <summary>The town layer's level while tension is fully in (the layers share the bars, so they blend).</summary>
        public float townUnderTension = 0.45f;
        /// <summary>Seconds a cue's layers fade in or out.</summary>
        public float fade = 1.5f;
        /// <summary>Level of the title theme, the stings and the faction motifs.</summary>
        public float cueGain = 0.2f;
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
        /// <summary>Ticks between two "the town is under attack" alerts.</summary>
        public int attackAlertTicks = 200;
        /// <summary>Gold (milli) gained or spent in a tick that rings the coins.</summary>
        public int coinsAt = 20000;
        /// <summary>One shot in this many at a building also ricochets.</summary>
        public int ricochetOneIn = 5;
    }

    [Serializable]
    public class MapWind
    {
        public string layout, wind;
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
        public float mixBudget = 0.9f;
        /// <summary>A voice that would get less than this fraction of its wanted level is dropped instead.</summary>
        public float minGrant = 0.35f;
        public float masterDefault = 0.8f;
        public ListenerTuning listener = new ListenerTuning();
        public MusicTuning music = new MusicTuning();
        public DuckTuning duck = new DuckTuning();
        public AmbienceTuning ambience = new AmbienceTuning();
        public MovementTuning movement = new MovementTuning();
        public List<MapWind> maps = new List<MapWind>();
        public List<SoundTuning> sounds = new List<SoundTuning>();
        /// <summary>Weapon sound per unit or hero id; units not listed get one from their stats (see AudioEvents).</summary>
        public List<SoundMap> weapons = new List<SoundMap>();
        /// <summary>Tower fire per building id; unlisted towers use weapon.tower.</summary>
        public List<SoundMap> towers = new List<SoundMap>();
        /// <summary>Ability cast per ability kind; unlisted kinds use ability.cast.</summary>
        public List<SoundMap> abilities = new List<SoundMap>();
        /// <summary>Unit and hero ids that ride (hooves instead of footsteps).</summary>
        public List<string> mounted = new List<string>();

        [NonSerialized] SoundTuning[] bySound;
        [NonSerialized] Dictionary<string, Sound> weaponBy, towerBy, abilityBy;
        [NonSerialized] HashSet<string> mountedSet;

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
            weaponBy = Map(weapons); towerBy = Map(towers); abilityBy = Map(abilities);
            mountedSet = new HashSet<string>(mounted ?? new List<string>());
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
        public bool Tower(string buildingId, out Sound s) { return towerBy.TryGetValue(buildingId ?? "", out s); }
        public bool Ability(string kind, out Sound s) { return abilityBy.TryGetValue(kind ?? "", out s); }
        public bool Mounted(string unitId) { return unitId != null && mountedSet.Contains(unitId); }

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
