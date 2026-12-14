using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One sound's mix settings from audio.json.</summary>
    [Serializable]
    public class SoundTuning
    {
        public string id;
        /// <summary>Volume of one voice at the listener, 0..1 (times the clip's own peak).</summary>
        public float gain = 0.3f;
        /// <summary>At most this many voices of the sound at once, and never two starts closer than minInterval seconds.</summary>
        public int maxVoices = 2;
        public float minInterval = 0.05f;
        /// <summary>Higher wins when the mix is full: it may cut a lower one short.</summary>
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
        /// <summary>A unit, building or ability kind id, and the sound it makes.</summary>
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
        public float musicGain = 0.14f, windGain = 0.1f;
        public ListenerTuning listener = new ListenerTuning();
        public List<SoundTuning> sounds = new List<SoundTuning>();
        /// <summary>Weapon sound per unit or hero id; units not listed get one from their stats (see AudioEvents).</summary>
        public List<SoundMap> weapons = new List<SoundMap>();
        /// <summary>Tower fire per building id; unlisted towers use TowerShot.</summary>
        public List<SoundMap> towers = new List<SoundMap>();
        /// <summary>Ability cast per ability kind.</summary>
        public List<SoundMap> abilities = new List<SoundMap>();

        [NonSerialized] SoundTuning[] bySound;
        [NonSerialized] Dictionary<string, Sound> weaponBy, towerBy, abilityBy;

        public static AudioTuning Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            var t = asset != null ? JsonUtility.FromJson<AudioTuning>(asset.text) : new AudioTuning();
            t.Index();
            return t;
        }

        public void Index()
        {
            int n = Enum.GetValues(typeof(Sound)).Length;
            bySound = new SoundTuning[n];
            if (sounds != null)
                foreach (var s in sounds)
                    if (s != null && Enum.TryParse(s.id, out Sound id)) bySound[(int)id] = s;
            for (int i = 0; i < n; i++) if (bySound[i] == null) bySound[i] = new SoundTuning { id = ((Sound)i).ToString() };
            weaponBy = Map(weapons); towerBy = Map(towers); abilityBy = Map(abilities);
        }

        static Dictionary<string, Sound> Map(List<SoundMap> list)
        {
            var d = new Dictionary<string, Sound>();
            if (list != null)
                foreach (var m in list)
                    if (m != null && m.id != null && Enum.TryParse(m.sound, out Sound s)) d[m.id] = s;
            return d;
        }

        public SoundTuning For(Sound s) { return bySound[(int)s]; }

        public bool Weapon(string unitId, out Sound s) { return weaponBy.TryGetValue(unitId ?? "", out s); }
        public bool Tower(string buildingId, out Sound s) { return towerBy.TryGetValue(buildingId ?? "", out s); }
        public bool Ability(string kind, out Sound s) { return abilityBy.TryGetValue(kind ?? "", out s); }
    }
}
