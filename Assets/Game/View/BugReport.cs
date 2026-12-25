using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// "Report a bug" and "Send this match to the makers" open the game's GitHub issue form in the player's browser with
    /// the facts of the match already written in, for the player to read, add to and submit under their own GitHub
    /// account: the game holds no key and sends nothing by itself. Only what <see cref="Facts"/> picks goes into the
    /// address: never a name, a town's name, a chat line, a folder or an error's own words.
    /// </summary>
    public static class BugReport
    {
        // The game's own public page, where the releases are too.
        public const string Issues = "https://github.com/hrozno2/age-of-villages/issues/new";

        /// <summary>
        /// The most the address may measure once GitHub has packed it into its sign-in page's address, for a player who
        /// is not signed in. Measured on 24 December 2026: 6730 came through, at 7012 GitHub showed an error page, and
        /// above that it dropped the text. The browsers take more (16000 on Windows).
        /// </summary>
        public const int MostPacked = 5000;

        /// <summary>The address of the filled-in form for a bug; session may be null (from the title screen).</summary>
        public static string Url(MatchSession session, string version, string system, MatchLog log = null, int me = 0)
        {
            return Address("playtest", "Playtest: ", "**What happened**\n\n\n**What I expected**\n\n\n"
                + "If you can, press " + GameKeys.Save.Name + " in the match first and attach the newest file from the game's saves folder.\n", Facts(session, log, me, version, system));
        }

        /// <summary>The address of the form for sending one match (finished or not). The log file itself is an extra the player may drag in.</summary>
        public static string LogUrl(MatchSession session, string logFileName, string version, string system, MatchLog log = null, int me = 0)
        {
            return Address("match-log", session == null ? "Match log" : "Match log: " + MapName(session) + " seed " + session.Seed,
                "Anything to say about the match (optional):\n\n\n"
                + "The match in short is below: press the green button to send it. To help even more, first drag the file `" + (logFileName ?? "(the newest file)") + "` from the folder that just opened into this box.\n",
                Facts(session, log, me, version, system));
        }

        /// <summary>What the makers get to read, a line each, the most useful first.</summary>
        public static List<string> Facts(MatchSession session, MatchLog log, int me, string version, string system)
        {
            var lines = new List<string> { "Version: " + version, "System: " + system };
            if (session == null) return lines;
            var s = session.Match.State; var d = session.Match.Defs;
            int them = Sides.Rival(s, me);
            lines.Add("Map: " + MapName(session) + ", seed " + session.Seed);
            lines.Add("You: " + Side(s, d, me));
            lines.Add("The other side: " + Side(s, d, them));
            lines.Add("Length: " + Clock(s.Tick) + ", " + (s.Winner == Winner.None ? "not finished" : s.Winner == Winner.Draw ? "a draw"
                : Sides.Won(s, me) ? "you won" : s.Players[me].Resigned ? "you gave up" : "you lost"));
            if (log == null) return lines;
            if (log.LastError != null) lines.Add("Last error: " + log.LastError);
            lines.Add("How it went (you / the other side):");
            int step = Math.Max(3, (s.Tick / 600 + 7) / 8) * 600; // a line every three minutes, further apart in a long match: nine at most
            foreach (var at in log.Run) if (at.Tick % step == 0 && at.Tick < s.Tick) lines.Add(Line(at, me, them));
            lines.Add(Line(MatchPoint.Of(s, d), me, them));
            return lines;
        }

        /// <summary>
        /// An error in words fit to send: when, what kind, and where in the game's own code. The message is left out,
        /// because it can hold a folder with the player's name in it.
        /// </summary>
        public static string ErrorLine(int tick, string message, string stack)
        {
            string kind = Regex.Match(message ?? "", @"^[\w.]*Exception\b").Value;
            string place = Regex.Match(stack ?? "", @"^AgeOfVillages\.([\w.+<>:]+)", RegexOptions.Multiline).Groups[1].Value.Replace("<", "").Replace(">", ""); // GitHub would take <x> for a page's tag
            return (kind.Length > 0 ? kind : "Error") + " at " + Clock(tick) + (place.Length > 0 ? " in " + place : "");
        }

        static string MapName(MatchSession session)
        {
            var info = MapCatalog.Info(session.Layout);
            return info != null ? info.Name : session.Layout.ToString();
        }

        static string Side(MatchState s, GameDefs d, int player)
        {
            var people = RaceSystem.Def(s, d, player);
            string name = people != null ? people.name : "Humans";
            if (!BuildBoard.On(s, d)) return name;
            int style = BuildBoard.BuildOf(s, player);
            return name + ", " + (style < 0 ? "no play style yet" : "play style " + BuildBoard.Rules(d).builds[style].name);
        }

        static string Line(MatchPoint at, int me, int them)
        {
            return Clock(at.Tick) + " gold " + at.Gold[me] + " / " + at.Gold[them] + ", towers " + at.Towers[me] + " / " + at.Towers[them]
                + ", heroes killed " + at.Kills[me] + " / " + at.Kills[them];
        }

        static string Clock(int tick) { return tick / 600 + ":" + (tick / 10 % 60).ToString("00"); }

        // The form's address; when it would get too long, the last lines stay out.
        static string Address(string label, string title, string head, List<string> facts)
        {
            for (int n = facts.Count; ; n--)
            {
                string url = Issues + "?labels=" + label + "&title=" + Uri.EscapeDataString(title)
                    + "&body=" + Uri.EscapeDataString(head + "\n---\n" + string.Join("\n", facts.GetRange(0, n)) + "\n");
                if (n == 0 || Uri.EscapeDataString(url).Length <= MostPacked) return url;
            }
        }

        public static void SendLog(MatchRunner runner)
        {
            Application.OpenURL(new Uri(MatchLogFile.Folder).AbsoluteUri); // the folder, in the file manager
            Application.OpenURL(LogUrl(runner.Session, Path.GetFileName(runner.LogPath), Application.version, SystemInfo.operatingSystem, runner.Log, runner.HumanPlayer));
        }

        /// <summary>runner may be null (from the title screen).</summary>
        public static void Open(MatchRunner runner)
        {
            Application.OpenURL(runner == null ? Url(null, Application.version, SystemInfo.operatingSystem)
                : Url(runner.Session, Application.version, SystemInfo.operatingSystem, runner.Log, runner.HumanPlayer));
        }
    }
}
