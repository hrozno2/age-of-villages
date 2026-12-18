using System;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Playtest 4: "Report a bug" opens the game's GitHub issue form in the player's browser with the facts of this
    /// session already written in (version, platform, map, seed, match time). The player writes what happened and
    /// submits it under their own GitHub account: the game holds no key and sends nothing by itself. Only facts about
    /// the game go into the address, never a name or a file path.
    /// </summary>
    public static class BugReport
    {
        // The public playtest page (builds and feedback only); the game's own repository is private.
        public const string Issues = "https://github.com/hrozno2/age-of-villages-playtest/issues/new";

        /// <summary>The address of the filled-in form; session may be null (from the title screen).</summary>
        public static string Url(MatchSession session, string version, string platform)
        {
            var body = new StringBuilder();
            body.Append("**What happened**\n\n\n**What I expected**\n\n\n---\n");
            body.Append("Version: ").Append(version).Append('\n');
            body.Append("Platform: ").Append(platform).Append('\n');
            if (session != null)
            {
                int tick = session.Match.State.Tick, seconds = tick / 10;
                body.Append("Map: ").Append(session.Layout).Append(", seed ").Append(session.Seed).Append('\n');
                body.Append("Match time: ").Append(seconds / 60).Append(':').Append((seconds % 60).ToString("00")).Append(" (tick ").Append(tick).Append(")\n");
                if (session.Factions != null) body.Append("Factions: ").Append(string.Join(" vs ", session.Factions)).Append('\n');
            }
            body.Append("\nIf you can, press F5 in the match first and attach the newest file from the game's saves folder.\n");
            return Issues + "?labels=playtest&title=" + Uri.EscapeDataString("Playtest: ") + "&body=" + Uri.EscapeDataString(body.ToString());
        }

        /// <summary>
        /// The form for sending one match's log (finished or not): the same facts, and the log's file name so the
        /// player can find it in the folder that opens beside the form. Pressing the button is the player's yes for
        /// this one match; the file leaves the machine only when they attach it and submit.
        /// </summary>
        public static string LogUrl(MatchSession session, string logFileName, string version, string platform)
        {
            var body = new StringBuilder();
            body.Append("Match log for testing. Drag this file into the box, from the folder that just opened:\n\n`").Append(logFileName ?? "(the newest file)").Append("`\n\n");
            body.Append("Anything to say about the match (optional):\n\n\n---\n");
            body.Append("Version: ").Append(version).Append("\nPlatform: ").Append(platform).Append('\n');
            string title = "Match log";
            if (session != null)
            {
                var st = session.Match.State;
                int seconds = st.Tick / 10;
                title += ": " + session.Layout + " seed " + session.Seed;
                body.Append("Map: ").Append(session.Layout).Append(", seed ").Append(session.Seed).Append('\n');
                body.Append("Length: ").Append(seconds / 60).Append(':').Append((seconds % 60).ToString("00"));
                body.Append(st.Winner == Winner.None ? " (not finished)" : " (" + st.Winner + ")").Append('\n');
            }
            return Issues + "?labels=match-log&title=" + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body.ToString());
        }

        public static void SendLog(MatchSession session, string logPath)
        {
            string name = string.IsNullOrEmpty(logPath) ? null : System.IO.Path.GetFileName(logPath);
            Application.OpenURL(new Uri(MatchLogFile.Folder).AbsoluteUri); // the folder, in the file manager
            Application.OpenURL(LogUrl(session, name, Application.version, Application.platform + " " + SystemInfo.operatingSystem));
        }

        public static void Open(MatchSession session)
        {
            Application.OpenURL(Url(session, Application.version, Application.platform + " " + SystemInfo.operatingSystem));
        }
    }
}
