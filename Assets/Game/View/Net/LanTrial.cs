using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// DEBUG: a player started with <c>-lanTrial &lt;file&gt; -lanName Bob</c> plays LAN matches by itself. It joins the first
    /// game it finds on the network and rides with the people of <c>-lanRace</c>; with <c>-lanHost n</c> it opens a game on
    /// Badlands, starts it once n people are there and have picked, and the next one right after it. Its person's orders are a bot's.
    /// <c>-lanResign t</c> gives the first match up at tick t; <c>-lanSplit t</c> gives its town gold there that the rules do not know of.
    /// The file gets every line its person would read and, every five seconds of a match, the match's seed, tick and
    /// checksum; saves go beside it. Tools/lan-trial.sh starts several on one machine and compares the files.
    /// </summary>
    public sealed class LanTrial : MonoBehaviour
    {
        StreamWriter file;
        string rider, race, said;
        int people, resign, split;
        bool picked;
        MatchRunner runner;
        MatchSession match;
        BotController hands;
        readonly List<Command> orders = new List<Command>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            string path = Word("-lanTrial", null);
            if (path == null) return;
            SaveSlots.RootOverride = Path.ChangeExtension(path, null) + "-saves";
            LanGame.Port = LanLink.Port + 10; // so it never meets a game that somebody really plays on this network
            var go = new GameObject("LAN trial");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<LanTrial>();
            t.file = new StreamWriter(path, true) { AutoFlush = true };
            t.rider = Word("-lanName", "Player");
            t.race = Word("-lanRace", "human");
            t.people = Number("-lanHost"); t.resign = Number("-lanResign"); t.split = Number("-lanSplit");
        }

        static string Word(string flag, string without)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : without;
        }

        static int Number(string flag) { return int.Parse(Word(flag, "0"), CultureInfo.InvariantCulture); }

        void Update()
        {
            Application.targetFrameRate = 30; // several of them share one machine
            if (LanGame.Status != said && (said = LanGame.Status) != null) file.WriteLine("says " + said);
            switch (LanGame.State)
            {
                case LanGame.Phase.None:
                    if (people > 0) LanGame.Host(rider, new LanSetup { Seed = 7, Races = new[] { race, "orc" }, Weather = "dust", BotLevel = "normal" });
                    else if (said != "Joining...")
                    {
                        var games = LanGame.Look();
                        if (games.Count > 0) LanGame.Join(games[0].Address, rider);
                    }
                    break;
                case LanGame.Phase.Lobby:
                    if (!picked) { picked = true; LanGame.SetMine(race, Banners.Logos[1] + ":" + rider + "s own", rider); }
                    if (LanGame.IsHost && LanGame.Peers.Count >= people && LanGame.Peers.TrueForAll(p => p.Race.Length > 0)) { people = 1; LanGame.StartMatch(); }
                    break;
                case LanGame.Phase.Playing:
                    picked = false;
                    if (runner == null && (runner = FindAnyObjectByType<MatchRunner>()) != null) runner.Ticked += Tick;
                    break;
            }
        }

        void Tick()
        {
            if (match != runner.Session)
            {
                match = runner.Session;
                hands = new BotController(LanGame.LocalSide, 500 + LanGame.LocalId);
                file.WriteLine("rides " + LanGame.Setup.Write() + " town " + LanGame.LocalSide);
            }
            int tick = match.Match.State.Tick;
            if (tick % 50 == 0) file.WriteLine("tick " + match.Seed + " " + tick + " " + match.Match.Checksum());
            if (tick % MatchSession.BotThinkInterval == 5)
            {
                orders.Clear();
                hands.Think(match.Match, orders);
                foreach (var c in orders) runner.Enqueue(c);
            }
            if (split > 0 && tick >= split) { split = 0; match.Match.State.Players[LanGame.LocalSide].Gold += 500; file.WriteLine("splits at " + tick); }
            if (resign > 0 && tick >= resign) { resign = 0; runner.Enqueue(new Resign { Player = LanGame.LocalSide }); }
        }
    }
}
