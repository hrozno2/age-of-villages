using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// Resources/cine.json: the cinematics described as data. A scene is a list of shots; a shot is a camera move from
    /// one pose to another over a duration with an easing, a hard cut or a blend from the last shot, an optional text
    /// card, slow motion, a pause of the match, the letterbox amount and an effect. Poses are anchored to places the
    /// director resolves at play time (the enemy hall, a lane, the two duelling heroes, the place an alert happened).
    /// Shots that share a "pick" group are alternatives: the scene's seed keeps one of them, so scenes do not repeat.
    /// </summary>
    [Serializable]
    public sealed class CineFile
    {
        public CineSettingsData settings = new CineSettingsData();
        public CineLook look = new CineLook();
        public CineTextData text = new CineTextData();
        public List<CineAlertText> alerts = new List<CineAlertText>();
        /// <summary>Map events round: each map event's words (the railway's too, id "train").</summary>
        public List<CineMapEventText> mapEvents = new List<CineMapEventText>();
        public List<CineSceneData> scenes = new List<CineSceneData>();

        public CineSceneData Scene(string id)
        {
            for (int i = 0; i < scenes.Count; i++) if (scenes[i].id == id) return scenes[i];
            return null;
        }

        public CineMapEventText MapEvent(string id)
        {
            for (int i = 0; i < mapEvents.Count; i++) if (mapEvents[i].id == id) return mapEvents[i];
            return null;
        }

        public CineAlertText Alert(string kind)
        {
            for (int i = 0; i < alerts.Count; i++) if (alerts[i].kind == kind) return alerts[i];
            return null;
        }
    }

    [Serializable]
    public sealed class CineSettingsData
    {
        /// <summary>Height of each letterbox bar as a share of the screen height.</summary>
        public float letterbox = 0.115f;
        public float barsInSeconds = 0.45f, barsOutSeconds = 0.4f;
        /// <summary>The glide back to where the player had the camera, after the last shot (not after a skip).</summary>
        public float returnSeconds = 0.7f;
        /// <summary>The Short setting: shots marked long are dropped and the rest run this much of their time.</summary>
        public float shortScale = 0.6f;
        public float cardFadeSeconds = 0.35f;
        public float typeCharsPerSecond = 30f;
        /// <summary>An alert chip's life when nobody clicks it, and how many show at once.</summary>
        public float alertSeconds = 25f;
        public int alertMax = 3;
        /// <summary>The trail of recent hero positions: one sample every this many ticks, this many samples.</summary>
        public int trailSampleTicks = 5, trailSamples = 32;
        /// <summary>Opposing heroes this close (tiles) during High noon start a duel scene.</summary>
        public float duelRange = 9f;
        public float duelCooldownSeconds = 240f;
        public int duelMax = 3;
        public float breakInCooldownSeconds = 90f;
        /// <summary>Hero kills: a plain kill is offered only this long after the last offered one; two or more kills
        /// by one side inside the streak window are a run (Double kill, Triple kill, Rampage) and always offered.</summary>
        public float killCooldownSeconds = 30f, streakWindowSeconds = 10f;
        /// <summary>The camera never goes lower than this above the ground under it.</summary>
        public float groundClearance = 0.8f;
        public List<string> keyBuildings = new List<string>();
    }

    [Serializable]
    public sealed class CineLook
    {
        public float vignette = 0.42f, vignetteSmooth = 0.45f, temperature = 22f, tint = 4f, saturation = -6f, contrast = 14f;
        public Color filter = new Color(1f, 0.9f, 0.76f, 1f);
        /// <summary>Keep the vignette on the Low graphics preset (the grade is always on; both are one post pass).</summary>
        public bool lowVignette = true;
    }

    [Serializable]
    public sealed class CineTextData
    {
        public string skipHint = "CLICK OR ESC  SKIP", ownFallback = "The Posse", enemyFallback = "The Ambush";
        public string mapName = "The Badlands", mapNameOld = "The Frontier";
        public string objective = "Burn down their town hall", objectiveSub = "or hold the stronger town when the sun goes down";
        public string victory = "Victory", defeat = "Defeat", draw = "A Draw";
        public string victoryLine = "", defeatLine = "", drawLine = "", sundownVictoryLine = "", sundownDefeatLine = "", resignLine = "";
        public string duelKicker = "The clock strikes twelve", duelTitle = "High noon", duelDraw = "Draw.";
        public string ago = "{n} seconds ago", justNow = "Just now";
        /// <summary>The Watch card's small line, and the end screen's button.</summary>
        public string watch = "Watch", showdownButton = "Watch the last fight";
        /// <summary>The High noon banner's line under the big words.</summary>
        public string noonLine = "Creeps hit harder by the step. Somebody ends this.";
        /// <summary>The showdown replay's first card: its small line (the hall fell; or not), and its words when a
        /// hero stood at the falling hall ({hero}), when nobody did, and when two heroes faced each other.</summary>
        public string showdownKicker = "The last stand", showdownKickerPair = "The showdown";
        public string showdownHall = "{hero} at the falling town hall", showdownHallAlone = "The town hall falls", showdownPair = "{heroA} faces {heroB}";
    }

    [Serializable]
    public sealed class CineAlertText
    {
        public string kind;
        public string enemyChip, enemyTitle, enemyMeaning, ownChip, ownTitle, ownMeaning;
    }

    /// <summary>Map events round: one map event's words: the small line over the title card, the title, the line under
    /// it (what to do), the Watch card's words, and the poster's line when a prize is paid to you, to them, to nobody.</summary>
    [Serializable]
    public sealed class CineMapEventText
    {
        public string id;
        public string kicker = "", title = "", line = "", chip = "";
        public string wonLine = "", lostLine = "", nobodyLine = "";
    }

    [Serializable]
    public sealed class CineSceneData
    {
        public string id;
        /// <summary>The match waits while the scene plays (single player; shots may override).</summary>
        public bool pause;
        /// <summary>"" for a camera scene; "leader" or "territory" for a campaign scene drawn on the overlay only.</summary>
        public string overlay = "";
        public List<CineShot> shots = new List<CineShot>();
    }

    [Serializable]
    public sealed class CineShot
    {
        public float dur = 2f;
        /// <summary>True: a hard cut into this shot's first pose. False: it blends on from where the last shot ended.</summary>
        public bool cut = true;
        public string ease = "inout";
        public CinePose from = new CinePose(), to = new CinePose();
        public CineCard card = new CineCard();
        /// <summary>Time scale while this shot plays (1 normal, below 1 slow motion).</summary>
        public float slow = 1f;
        /// <summary>run: the match goes on during this shot although the scene holds it; hold: the match waits.</summary>
        public bool run, hold;
        public float letterbox = 1f;
        /// <summary>Dropped by the Short setting.</summary>
        public bool @long;
        /// <summary>Shots of one pick group are alternatives; the scene's seed keeps one.</summary>
        public string pick = "";
        /// <summary>"bell", "flash", "shake", "silence" or "".</summary>
        public string fx = "";
        /// <summary>The two duelling heroes turn to face each other.</summary>
        public bool face;
        /// <summary>Degrees the sun stands off the camera's own direction in this shot, so faces are lit (0: where the day has it).</summary>
        public float sun;
    }

    [Serializable]
    public sealed class CinePose
    {
        /// <summary>enemyHall, ownHall, loserHall, mapCentre, lane, team, pair, heroA, heroB, event, trail.</summary>
        public string at = "ownHall";
        public int lane = -1;
        /// <summary>Along a lane (0 your hall, 1 theirs) or the alert's trail (0 its oldest sample, 1 the event).</summary>
        public float along;
        public float ox, oy, oz;
        public float dist = 20f;
        /// <summary>Added to dist: this times the distance between the two duelling heroes; maxDist caps the sum (0 none).</summary>
        public float sep, maxDist;
        public float pitch = 40f;
        /// <summary>world (0 looks north), view (0 looks from your town toward theirs), side (across the duel line),
        /// behindA / behindB (from behind one hero, at the other), faceA / faceB (in front of the hero, at it), trail.</summary>
        public string yawMode = "view";
        public float yaw;
        /// <summary>Sideways shift of the camera (to put a shoulder in the frame), still looking at the target.</summary>
        public float lat;
        public float fov = 40f;
    }

    [Serializable]
    public sealed class CineCard
    {
        public string kicker = "", title = "", sub = "", quote = "", stamp = "";
        /// <summary>title (big, centred), lower (lower third), name (a name plate), line (a subtitle line), clock (the
        /// High noon clock), leader (the campaign leader card), territory (the campaign territory card).</summary>
        public string style = "";
        /// <summary>Seconds into the shot the card comes in.</summary>
        public float at;

        public bool Empty { get { return string.IsNullOrEmpty(style) || (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(kicker) && string.IsNullOrEmpty(quote)); } }
    }

    /// <summary>Loads cine.json once (and again after <see cref="Reload"/>); a missing or broken file plays nothing.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CineData
    {
        public const string ResourceName = "cine";
        static CineFile file;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { file = null; }

        public static CineFile File
        {
            get
            {
                if (file == null) file = Load();
                return file;
            }
        }

        public static void Reload() { file = null; }

        static CineFile Load()
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) return new CineFile();
            try { return JsonUtility.FromJson<CineFile>(asset.text) ?? new CineFile(); }
            catch (Exception e)
            {
                Debug.LogWarning("cine.json could not be read: " + e.Message);
                return new CineFile();
            }
        }
    }
}
