using System;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Where the core game says an event. All of them are lines in the log (<see cref="EventFeed"/>) too.</summary>
    public enum Place { Log, Row, Banner, BannerAtOnce }

    /// <summary>What an event's button does: moves the view there, sends every soldier to its trail, or takes the building up to place.</summary>
    public enum Act { None, Look, AllTo, Rebuild }

    /// <summary>How the core game says one kind of event. In the words {0} is the event's text, {1} its second text, {2} its trail.</summary>
    public struct Saying
    {
        public Place Place;
        public NewsKind Kind;
        public string Icon, Words, Button;
        public Act Act;
        /// <summary>An attack on the town: a second button sends the soldiers to that trail, and the row says it too, as long as it is true.</summary>
        public bool Defend;
    }

    /// <summary>
    /// The core game speaks in three places: the banner under the clock (<see cref="Announcer"/>), the one row over the
    /// minimap (<see cref="StreamHud"/>) and the log behind its button (<see cref="EventFeed"/>). This is the one table that
    /// says which event goes where, in what words and with which button.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Voice
    {
        const string Tower = "icon-i-tower", Alert = "icon-i-alert", Sun = "icon-i-sun", Good = "icon-i-check";

        public static Saying Of(MatchEvent e, int me)
        {
            bool ours = e.Side == me, friend = HudArt.Friend(e.Side, me);
            switch (e.Kind)
            {
                case MatchEventKind.TowerHit: return Say(Place.Row, NewsKind.Red, Tower, "Your {0} is under attack", "All to {2}", Act.AllTo);
                case MatchEventKind.TowerHeld: return Say(Place.Row, NewsKind.Grey, Tower, "Your {0} held.");
                case MatchEventKind.TowerFell:
                    return ours ? Say(Place.BannerAtOnce, NewsKind.Red, Tower, "{0} lost. {1}", "All to {2}", Act.AllTo)
                        : friend ? Say(Place.Log, NewsKind.Red, Tower, "An ally's {0} fell", "Look", Act.Look)
                        : Say(Place.BannerAtOnce, NewsKind.Brass, Tower, "Their {0} fell! Your soldiers start further forward now.", "Look", Act.Look);
                case MatchEventKind.HallHit:
                    return ours ? Attack("Your Town Hall is under attack!") : Say(Place.BannerAtOnce, NewsKind.Brass, "icon-i-check", "Their Town Hall is burning! Bring it down to win.", "Look", Act.Look);
                case MatchEventKind.TownHit: return Attack("Enemies at your {0} gate");
                case MatchEventKind.CampLost: return Say(Place.Row, NewsKind.Red, Alert, "{0} lost: no {1} from there", "Rebuild", Act.Rebuild);
                case MatchEventKind.HelpNeeded: return Say(Place.Row, NewsKind.Brass, "icon-i-enlisted", "{0} needs help", "All to {2}", Act.AllTo);
                // Its second text names the building that helps; without one more soldiers do.
                case MatchEventKind.Stopped: return Say(Place.Row, NewsKind.Brass, "icon-i-enlisted", "{0}", e.AskBuilding >= 0 ? "{1}" : "All to {2}", e.AskBuilding >= 0 ? Act.Rebuild : Act.AllTo);
                case MatchEventKind.InTheirTown: return Say(Place.Row, NewsKind.Brass, "icon-i-hall", "Burn their Town Hall to win. Tents do not count.", "Look", Act.Look);
                case MatchEventKind.OwnWill: return Say(Place.Row, NewsKind.Brass, "icon-i-lead", "Your heroes choose for themselves. Help with soldiers and gear.");
                case MatchEventKind.HallGrown: return Say(Place.Banner, NewsKind.Brass, Good, "{0} stands. New buildings are open.");
                case MatchEventKind.HighNoon: return Say(Place.Banner, NewsKind.Brass, Sun, "High Noon. From now on every soldier hits harder and marches faster, and towers get weaker.");
                case MatchEventKind.Sundown: return Say(Place.Banner, NewsKind.Brass, Sun, "Sundown. The towns are open.");
                case MatchEventKind.Goal: return Say(Place.BannerAtOnce, NewsKind.Brass, "icon-i-lead", "{0}");
                case MatchEventKind.Charge:
                    return friend ? Say(Place.Log, NewsKind.Grey, "icon-i-enlisted", "{0}") : Say(Place.Log, NewsKind.Red, "icon-i-enlisted", "{0}", "All to {2}", Act.AllTo);
                case MatchEventKind.WagonLost: return Say(Place.Log, NewsKind.Red, Alert, "Robbed on the road: {0}. The shop makes it again.");
                case MatchEventKind.Supplies: return Say(Place.Log, NewsKind.Grey, Good, "{0}. {1}");
                case MatchEventKind.BossRisen: return Say(Place.Log, NewsKind.Brass, "icon-i-boss", "{0}. {1}", "Look", Act.Look);
                case MatchEventKind.BossTaken: return Say(Place.Log, NewsKind.Grey, "icon-i-boss", "{0}: {1}");
                case MatchEventKind.HeroDied: return Say(Place.Log, NewsKind.Grey, "icon-i-death", "{0}");
                case MatchEventKind.Signature: return Say(Place.Log, NewsKind.Grey, "icon-i-lead", "{0}. {1}");
                case MatchEventKind.Call: return Say(Place.Log, NewsKind.Grey, e.Sub, "{0}");
                case WeatherHud.WeatherEvent: return Say(Place.Log, NewsKind.Grey, Sun, "{0}: {1}");
                default: return Say(Place.Log, NewsKind.Grey, Alert, string.IsNullOrEmpty(e.Sub) ? "{0}" : e.Text.Contains(":") ? "{0}. {1}" : "{0}: {1}");
            }
        }

        static Saying Say(Place place, NewsKind kind, string icon, string words, string button = null, Act act = Act.None)
        {
            return new Saying { Place = place, Kind = kind, Icon = icon, Words = words, Button = button, Act = act };
        }

        static Saying Attack(string words)
        {
            var how = Say(Place.BannerAtOnce, NewsKind.Red, Alert, words, "Look", Act.Look);
            how.Defend = true;
            return how;
        }

        public static string Words(Saying how, MatchEvent e)
        {
            string t = string.Format(how.Words, e.Text, e.Sub);
            return char.ToUpperInvariant(t[0]) + t.Substring(1);
        }

        public static string Button(Saying how, MatchEvent e, MatchRunner runner)
        {
            return Do(how.Act, e, runner) == null ? null : string.Format(how.Button, e.Text, e.Sub, LaneColours.Name(runner.Match.State.Map, e.Lane));
        }

        /// <summary>What the event's button does; null when there is nothing to do.</summary>
        public static Action Do(Act act, MatchEvent e, MatchRunner runner)
        {
            if (act == Act.Look && e.At != Vector3.zero) return () => MatchNews.Look(e.At);
            if (act == Act.AllTo && Lanes.Count(runner.Match.State.Map) > 1) return () => StreamControls.AllTo(runner, e.Lane);
            if (act == Act.Rebuild) return () => StreamHud.Place(e.AskBuilding);
            return null;
        }

        /// <summary>
        /// The button that calls the soldiers to defend the town: the trail the enemy came on. Null when there is none, and
        /// when this trail's new soldiers start at a tower out on it: they would not come out at home.
        /// </summary>
        public static string Defence(Saying how, MatchEvent e, MatchRunner runner)
        {
            var m = runner.Match;
            if (!how.Defend || Lanes.Count(m.State.Map) < 2 || Stream.StartTower(m.State, m.Defs, runner.HumanPlayer, e.Lane) != null) return null;
            return "Defend: all to " + LaneColours.Name(m.State.Map, e.Lane);
        }

        // ---- How often: one unhurried message a minute; an attack on the town, which never waits, counts as one ----

        static int spokeAt;

        public static void Reset() { spokeAt = int.MinValue / 2; }

        public static void Spoke(int tick) { spokeAt = tick; }

        /// <summary>Whether something that can wait may be said now; if so, it counts as said.</summary>
        public static bool MaySpeak(int tick)
        {
            if (tick - spokeAt < 600) return false;
            spokeAt = tick;
            return true;
        }
    }
}
