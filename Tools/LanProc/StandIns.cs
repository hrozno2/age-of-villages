// Scratch: stand-ins for the little of Unity and of the game's screens that the LAN code touches, and a main loop.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using AgeOfVillages.Sim;

namespace Unity.Scripting.LifecycleManagement { public sealed class NoAutoStaticsCleanupAttribute : Attribute { } }

namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public readonly RuntimeInitializeLoadType Type;
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { Type = type; }
    }
    public class Object
    {
        public bool Destroyed;
        public static readonly List<Object> All = new List<Object>();
        public static void DontDestroyOnLoad(Object o) { }
        public static T FindAnyObjectByType<T>() where T : Object { foreach (var o in All) if (o is T t && !o.Destroyed) return t; return null; }
        public static bool operator ==(Object a, Object b) { bool an = a is null || a.Destroyed, bn = b is null || b.Destroyed; return an && bn || ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
    }
    public class MonoBehaviour : Object { }
    public sealed class GameObject : Object
    {
        public GameObject(string name) { }
        public T AddComponent<T>() where T : Object, new() { var t = new T(); All.Add(t); return t; }
    }
    public static class Debug
    {
        public static void Log(object o) { Console.WriteLine(Time.realtimeSinceStartup.ToString("0.00") + " " + o); }
        public static void LogWarning(object o) { Log("WARNING " + o); }
    }
    public static class Time
    {
        static readonly Stopwatch clock = Stopwatch.StartNew();
        public static float realtimeSinceStartup { get { return (float)clock.Elapsed.TotalSeconds; } }
        public static float deltaTime;
    }
    public static class Application { public static string version = "0.0.9"; public static int targetFrameRate; }
    public static class Mathf
    {
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static int CeilToInt(float a) { return (int)Math.Ceiling(a); }
    }
    public static class Random { static readonly System.Random r = new System.Random(); public static int Range(int a, int b) { return r.Next(a, b); } }
    public sealed class TextAsset : Object { public string text; }
    public static class Resources
    {
        public static string Folder;
        public static T Load<T>(string name) where T : class { return new TextAsset { text = File.ReadAllText(Path.Combine(Folder, name + ".json")) } as T; }
    }

    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static T FromJson<T>(string json)
        {
            var value = JsonSerializer.Deserialize<T>(json, Options);
            return (T)FillNulls(value, typeof(T));
        }

        // Unity's JsonUtility never leaves a serializable field null: strings come back empty, arrays empty,
        // nested serializable classes constructed. Match that so the two runners agree.
        static object FillNulls(object value, Type type)
        {
            if (type == typeof(string)) return value ?? "";
            if (type.IsArray)
            {
                var elem = type.GetElementType();
                var arr = (Array)value ?? Array.CreateInstance(elem, 0);
                if (!elem.IsPrimitive && !elem.IsEnum)
                    for (int i = 0; i < arr.Length; i++) arr.SetValue(FillNulls(arr.GetValue(i), elem), i);
                return arr;
            }
            if (type.IsPrimitive || type.IsEnum) return value;
            if (type.IsClass || (type.IsValueType && !type.IsPrimitive))
            {
                if (value == null)
                {
                    if (type.GetConstructor(Type.EmptyTypes) == null) return null;
                    value = Activator.CreateInstance(type);
                }
                foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (f.IsInitOnly) continue;
                    f.SetValue(value, FillNulls(f.GetValue(value), f.FieldType));
                }
            }
            return value;
        }
    }

}

namespace AgeOfVillages.View
{
    using UnityEngine;

    public static class FactionArt { public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion", Horseshoe = "horseshoe", Cactus = "cactus"; }
    public static class FactionLook { public const string Compact = "compact", Saints = "saints", Kin = "kin", Dominion = "dominion"; }
    public static class FactionsLoader { public static FactionRules Load(GameDefs d) { return JsonUtility.FromJson<FactionRules>(Resources.Load<TextAsset>("factions").text); } }
    public sealed class SkirmishSetup { public string PlayerBanner, PlayerLogo, RivalBanner, RivalLogo; }
    public static class SaveSlots { public static string RootOverride; }

    /// <summary>The menu: its loading screen holds the picture for a second and a half, as a real one does.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        int wait = -1;
        public void RideOutLan() { if (wait < 0) wait = 2; }
        void Update() { if (wait >= 0 && wait-- == 0) MatchLaunch.StartLan(LanGame.Setup); }
    }

    public static class MatchLaunch
    {
        public static void StartLan(LanSetup setup)
        {
            foreach (var o in Object.All) if (o is MainMenu || o is MatchRunner) o.Destroyed = true;
            Object.All.RemoveAll(o => o.Destroyed);
            Thread.Sleep(1500);
            Object.All.Add(new MatchRunner());
        }
    }

    /// <summary>The LAN lines of the real MatchRunner: CreateMatch, Update, StepOnce, Enqueue.</summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        public MatchSession Session;
        public bool Lan;
        public event Action Ticked;
        float accumulator;

        void CreateMatch()
        {
            var defs = DefsLoader.Load();
            Lan = LanGame.TakeStart();
            if (!Lan) throw new InvalidOperationException("no LAN match to take");
            Session = LanGame.TakeResumed() ?? LanGame.NewSession(defs);
            LanGame.SetBanners();
            accumulator = 0f;
        }

        public void Enqueue(Command c) { if (LanGame.Net != null) LanGame.Net.Add(c); }

        void Update()
        {
            if (Session == null) CreateMatch();
            if (Lan && LanGame.Resumed) CreateMatch();
            if (Session.Match.State.Winner != Winner.None) return;
            accumulator += Time.deltaTime;
            int ticks = 0;
            while (accumulator >= 0.1f && ticks < 5)
            {
                if (!LanGame.TryStep(Session)) { accumulator = Mathf.Min(accumulator, 0.1f); break; }
                accumulator -= 0.1f;
                ticks++;
                Ticked?.Invoke();
            }
            if (ticks == 5 && accumulator > 0.1f) accumulator = 0.1f;
        }
    }

    static class Program
    {
        // The end of LanTest's TheGameFindsAHostPlaysTheSecondTownAndComesBack: the host is a moment ahead and starts the
        // next match while this machine's last one still runs. Null when all is well.
        static string NextMatch()
        {
            LanGame.LoadScene = false;
            LanGame.Port = LanLink.Port + 20;
            var link = LanLink.Host(out _, LanGame.Port);
            var setup = new LanSetup { Seed = 21, Races = new[] { "orc", "elf" } };
            MatchSession theirs = null, mine = null;
            Lockstep net = null;
            int round = 0;
            void Start()
            {
                string game = setup.Write() + "|0:0:Hosty:0;1:1:Ann:0";
                round++;
                link.SendAll("LOBBY|" + game);
                link.SendAll("START|" + round + "|" + game);
                theirs = LanGame.SessionFor(setup, DefsLoader.Load());
                net = new Lockstep(new[] { 0, 1 }, 0);
                net.Send = l => link.SendAll("B|0|" + l);
            }
            bool Until(Func<bool> done, float seconds)
            {
                for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end; Thread.Sleep(10))
                {
                    while (link.TryRead(out _, out string line))
                    {
                        var p = (line ?? "").Split(new[] { '|' }, 3);
                        if (p[0] == "B" && p[1] == round.ToString()) net.Receive(1, p[2]);
                    }
                    for (int i = 0; i < 40 && net != null && net.TryStep(theirs); i++) { }
                    LanGame.Pump();
                    if (mine != null) LanGame.TryStep(mine);
                    if (done()) return true;
                }
                return false;
            }
            LanGame.Join("127.0.0.1", "Ann");
            while (!link.TryRead(out _, out _)) { LanGame.Pump(); Thread.Sleep(10); } // her HELLO
            link.SendAll("WELCOME|1|77");
            Start();
            if (!Until(LanGame.TakeStart, 10f)) return "the first match never started";
            mine = LanGame.NewSession(DefsLoader.Load());
            if (!Until(() => mine.Match.State.Tick >= 100, 60f)) return "the first match stands still at tick " + mine.Match.State.Tick;
            LanGame.Net.Add(new Resign { Player = 1 });
            if (!Until(() => theirs.Match.State.Winner != Winner.None, 30f)) return "nobody gave up";
            Console.WriteLine("the host's match is over at tick " + theirs.Match.State.Tick + ", this machine stands at tick " + mine.Match.State.Tick);
            setup.Seed++;
            Start();
            if (!Until(LanGame.TakeStart, 30f)) return "the next match never started";
            mine = LanGame.NewSession(DefsLoader.Load());
            if (!Until(() => mine.Match.State.Tick >= 30, 20f)) return "the next match stands still at tick " + mine.Match.State.Tick + ", waiting for machine " + LanGame.Net.WaitingFor(mine.Match.State.Tick);
            return net.DesyncPeer < 0 && LanGame.Net.DesyncPeer < 0 ? null : "the next match is not the same on both";
        }

        static void Main(string[] args)
        {
            int log = Array.IndexOf(args, "-logFile");
            if (log >= 0) Console.SetOut(new StreamWriter(args[log + 1], true) { AutoFlush = true });
            Resources.Folder = Path.Combine(AppContext.BaseDirectory, "Resources");
            foreach (var when in new[] { RuntimeInitializeLoadType.SubsystemRegistration, RuntimeInitializeLoadType.BeforeSceneLoad })
                foreach (var type in typeof(Program).Assembly.GetTypes())
                    foreach (var m in type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                    {
                        var a = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                        if (a != null && a.Type == when) m.Invoke(null, null);
                    }
            if (Array.IndexOf(args, "-nextMatch") >= 0) { string wrong = NextMatch(); Console.WriteLine(wrong ?? "the next match runs, in step"); Environment.Exit(wrong == null ? 0 : 1); }
            Object.All.Add(new MainMenu());
            float last = Time.realtimeSinceStartup;
            while (true)
            {
                float now = Time.realtimeSinceStartup;
                Time.deltaTime = Math.Min(0.333f, now - last);
                last = now;
                foreach (var o in Object.All.ToArray())
                {
                    if (o.Destroyed) continue;
                    var update = o.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    try { update.Invoke(o, null); }
                    catch (TargetInvocationException e) { Debug.Log("EXCEPTION " + e.InnerException); }
                }
                Thread.Sleep(33);
            }
        }
    }
}
