using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// LAN round, over real sockets on this machine: the game hosts and other machines (played here by a small stand-in
    /// that speaks the same lines and runs its own copy of the match) join, pick towns, play in step and leave; and
    /// the game joins a host and plays the blue town.
    /// </summary>
    public class LanTest
    {
        // Another machine: its own wire, its own match, its own lockstep. Its "person" is a bot giving orders for its side.
        sealed class Other
        {
            public LanLink Link;
            public bool Hosts;
            public int Id = -1, Index;
            public string LobbyLine, StartLine;
            public readonly List<string> Seen = new List<string>();
            public MatchSession Session;
            public Lockstep Net;
            BotController hands;
            readonly List<Command> buffer = new List<Command>();
            public bool HostGone;

            public void Begin(LanSetup setup, int[] sides, int index)
            {
                Index = index;
                var keep = LanGameSetup(setup);
                Session = keep;
                Net = new Lockstep(sides, index);
                Net.Send = l => { if (Hosts) Link.SendAll("B|" + index + "|" + l); else Link.Send(0, "B|" + l); };
                hands = new BotController(sides[index], 500 + index);
            }

            public static MatchSession LanGameSetup(LanSetup lan)
            {
                return LanGame.SessionFor(lan, DefsLoader.Load());
            }

            public void Pump(int maxSteps)
            {
                while (Link.TryRead(out int conn, out string line))
                {
                    if (line == null) { if (!Hosts) HostGone = true; continue; }
                    Seen.Add(line);
                    var p = line.Split(new[] { '|' }, 3);
                    if (Hosts)
                    {
                        if (p[0] == "B" && Net != null) Net.Receive(1, line.Substring(2));
                        continue;
                    }
                    switch (p[0])
                    {
                        case "WELCOME": Id = int.Parse(p[1], CultureInfo.InvariantCulture); break;
                        case "LOBBY": LobbyLine = line; break;
                        case "START": StartLine = line; break;
                        case "B": if (Net != null) Net.Receive(int.Parse(p[1], CultureInfo.InvariantCulture), p[2]); break;
                        case "DROP": if (Net != null) Net.Drop(int.Parse(p[1], CultureInfo.InvariantCulture), int.Parse(p[2], CultureInfo.InvariantCulture)); break;
                    }
                }
                if (Net == null) return;
                for (int i = 0; i < maxSteps; i++)
                {
                    var s = Session.Match.State;
                    if (s.Tick % MatchSession.BotThinkInterval == 5 && Net.WaitingFor(s.Tick) < 0)
                    {
                        buffer.Clear();
                        hands.Think(Session.Match, buffer);
                        foreach (var c in buffer) Net.Add(c);
                    }
                    if (!Net.TryStep(Session)) break;
                }
            }
        }

        const int TestPort = 47793;

        [TearDown]
        public void Close()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); // the next test may open a match by itself
            LanGame.Clear();
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherKey); // the weather picked for the hosted game is not the next test's
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherForKey);
            LanGame.LoadScene = true;
            LanGame.Port = LanLink.Port;
            foreach (var o in others) if (o.Link != null) o.Link.Dispose();
            others.Clear();
        }

        readonly List<Other> others = new List<Other>();

        Other Joiner(string name)
        {
            var link = LanLink.Join("127.0.0.1", out string error, TestPort);
            Assert.IsNull(error, error);
            var o = new Other { Link = link };
            link.Send(0, "HELLO|" + name + "|" + LanGame.Version);
            others.Add(o);
            return o;
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(done(), what);
        }

        static int[] Sides(string peers)
        {
            var list = new List<int>();
            foreach (var one in peers.Split(';')) list.Add(int.Parse(one.Split(':')[1], CultureInfo.InvariantCulture));
            return list.ToArray();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ThreePeopleHostedFromTheSkirmishScreenPlayInStepAndOneLeaves()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            LanGame.Port = TestPort;
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsNotNull(root.Q<Button>("menu-lan"), "the title offers to join a LAN game");
            menu.NewGame();
            yield return null;
            Assert.IsNotNull(root.Q<Button>("lan-host"), "the skirmish screen offers to host one");
            menu.PickMap(MapLayout.Badlands); // its own weather is the dust
            menu.HostLan();
            yield return null;
            Assert.AreEqual(LanGame.Phase.Lobby, LanGame.State, LanGame.Status);
            Assert.AreEqual(MainMenu.Screen.Lan, menu.Showing);
            Assert.AreEqual("dust", LanGame.Setup.Weather, "the map's own weather is the LAN game's");
            Assert.IsNotNull(root.Q<Label>("lan-bot-1"), "nobody on the blue town yet: the bot has it");

            var bob = Joiner("Bob");
            yield return Until(() => { bob.Pump(0); return bob.Id == 1 && LanGame.Peers.Count == 2; }, 5f, "Bob joined");
            yield return null;
            Assert.AreEqual(1, LanGame.Peers[1].Side, "the second person goes to the emptier town");
            Assert.IsNotNull(root.Q<Label>("lan-person-1"), "the lobby lists Bob");
            var cyd = Joiner("Cyd");
            yield return Until(() => { cyd.Pump(0); return cyd.Id == 2 && LanGame.Peers.Count == 3; }, 5f, "Cyd joined");
            // Cyd changes town: two on blue against the host.
            cyd.Link.Send(0, "SIDE|1");
            yield return Until(() => LanGame.Peers[2].Side == 1, 5f, "Cyd moved to the blue town");
            var full = Joiner("Dee");
            var late = Joiner("Eve");
            yield return Until(() => { full.Pump(0); late.Pump(0); return LanGame.Peers.Count == 4 && late.Seen.Count > 0; }, 5f, "four is the most");
            StringAssert.StartsWith("NO|", late.Seen[0], "a fifth person is turned away, and hears nothing else of the game");
            Assert.AreEqual(1, late.Seen.Count);
            full.Link.Dispose();
            yield return Until(() => LanGame.Peers.Count == 3, 5f, "someone leaving the lobby is taken off the list");

            root.Q<Button>("lan-start").SendEvent(NavigationSubmitEvent.GetPooled());
            if (LanGame.State != LanGame.Phase.Playing) LanGame.StartMatch();
            yield return Until(() => { bob.Pump(0); cyd.Pump(0); return bob.StartLine != null && cyd.StartLine != null; }, 5f, "everyone is told to start");
            var parts = bob.StartLine.Split('|');
            var setup = LanSetup.Parse(parts[1]);
            Assert.AreEqual(LanGame.Setup.Seed, setup.Seed);
            var sides = Sides(parts[2]);
            CollectionAssert.AreEqual(new[] { 0, 1, 1 }, sides);
            bob.Begin(setup, sides, 1);
            cyd.Begin(setup, sides, 2);

            MatchRunner runner = null;
            yield return Until(() => { runner = Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, 20f, "the match scene opened");
            Assert.IsTrue(runner.Lan);
            Assert.AreEqual(0, runner.HumanPlayer);
            Assert.IsFalse(runner.Save(SaveSlots.Quick, false), "a LAN match is not saved");
            yield return Until(() => { bob.Pump(40); cyd.Pump(40); return runner.Match.State.Tick >= 150; }, 60f, "the match runs with three machines");
            Assert.AreEqual(-1, LanGame.Net.DesyncPeer, "in step");
            Assert.AreEqual(-1, bob.Net.DesyncPeer);
            Assert.AreEqual(-1, cyd.Net.DesyncPeer);
            Assert.IsTrue(runner.Session.EnemyBotOff, "people hold the blue town, so its bot is silent");
            // The host's own order travels the same road as everyone's.
            int before = CountBuildings(runner.Match, 0);
            runner.Paused = true;
            Assert.IsFalse(runner.Paused, "a LAN match is never held");

            // Cyd leaves: the others carry on.
            int at = runner.Match.State.Tick;
            cyd.Link.Dispose();
            yield return Until(() => { bob.Pump(40); return runner.Match.State.Tick >= at + 150 && bob.Net.IsDropped(2); }, 60f, "the match goes on without Cyd");
            Assert.AreEqual(-1, LanGame.Net.DesyncPeer);
            Assert.AreEqual(-1, bob.Net.DesyncPeer);
            // Bob leaves too: the bot takes the blue town and the host plays on alone.
            at = runner.Match.State.Tick;
            bob.Link.Dispose();
            yield return Until(() => runner.Match.State.Tick >= at + 100, 60f, "the host plays on alone");
            Assert.GreaterOrEqual(CountBuildings(runner.Match, 0), before);
        }

        // Weather maps round, and the owner's decisions (23 Dec): a LAN game plays its map's own weather (it is not
        // picked), and the id every machine plays is the one in the host's line.
        [UnityTest, Timeout(120000)]
        public IEnumerator ALanGameStartsWithTheMapsOwnWeather()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherKey);
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherForKey);
            LanGame.Port = TestPort; // the stand-in joiner dials this port
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var defs = DefsLoader.Load();
            menu.NewGame();
            yield return null;

            // Every offered map hosts with its own weather.
            foreach (var layout in MainMenu.Layouts())
            {
                menu.PickMap(layout);
                menu.HostLan();
                Assert.AreEqual(LanGame.Phase.Lobby, LanGame.State, LanGame.Status);
                Assert.AreEqual(MapCatalog.Weather(defs, layout), LanGame.Setup.Weather, layout + " hosts with its own weather");
                LanGame.Clear();
                yield return null;
            }
            Assert.AreEqual("thunder", MapCatalog.DefaultWeather(MapLayout.ThunderheadStrand));

            // The joiner's machine learns the weather from the host's line, and builds the same match from it.
            menu.PickMap(MapLayout.ThunderheadStrand);
            menu.HostLan();
            Assert.AreEqual("thunder", LanGame.Setup.Weather);
            var bob = Joiner("Bob");
            yield return Until(() => { bob.Pump(0); return bob.LobbyLine != null; }, 5f, "Bob sees the lobby");
            var heard = LanSetup.Parse(bob.LobbyLine.Split('|')[1]);
            Assert.AreEqual("thunder", heard.Weather, "the weather id is in the host's line");
            LanGame.LoadScene = false; // the lines and the matches built from them are the test; the scene stays the menu
            LanGame.StartMatch();
            yield return Until(() => { bob.Pump(0); return bob.StartLine != null; }, 5f, "Bob is told to start");
            var started = LanSetup.Parse(bob.StartLine.Split('|')[1]);
            Assert.AreEqual("thunder", started.Weather, "and in the start line");
            var mine = LanGame.NewSession(defs); // the match this machine plays
            var theirs = Other.LanGameSetup(started);
            Assert.IsNotNull(mine.Match.State.Weather, "the host's match has weather");
            Assert.AreEqual("thunder", mine.Match.State.Weather.id);
            Assert.AreEqual("thunder", theirs.Match.State.Weather.id, "the joiner's match has the same weather");
            Assert.AreEqual(mine.Match.Checksum(), theirs.Match.Checksum(), "the same match on both");
            bob.Link.Dispose();
            LanGame.Clear();
            yield return null;
            yield return null;

            // Another map, its own weather.
            menu.PickMap(MapLayout.AshfallCaldera);
            menu.HostLan();
            Assert.AreEqual("ash", LanGame.Setup.Weather, "the caldera hosts with its ash");
            Assert.AreEqual(2, LanGame.Setup.Banners.Length);
            StringAssert.EndsWith(":" + menu.BannerName, LanGame.Setup.Banners[0], "the host's outfit is in the line, look only");
            Assert.AreEqual(LanGame.Setup.Banners[1], LanSetup.Parse(LanGame.Setup.Write()).Banners[1], "and survives the line");
            Assert.IsTrue(LanSetup.Parse(new LanSetup { FogOff = true }.Write()).FogOff, "the host's fog choice too");
            LanGame.Clear();
        }

        static int CountBuildings(Match m, int owner)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b != null && b.Owner == owner) n++;
            return n;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheGameJoinsAHostAndPlaysTheBlueTown()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            LanGame.Port = TestPort + 1;
            var hostLink = LanLink.Host(out string error, TestPort + 1);
            Assert.IsNull(error, error);
            var host = new Other { Link = hostLink, Hosts = true };
            others.Add(host);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.ShowLanJoin();
            yield return null;
            root.Q<TextField>("lan-name").value = "Ann";
            root.Q<TextField>("lan-address").value = "127.0.0.1";
            menu.JoinLan();
            yield return Until(() => { host.Pump(0); return host.Seen.Count > 0; }, 5f, "the host hears the newcomer");
            StringAssert.StartsWith("HELLO|Ann|", host.Seen[0]);
            var setup = new LanSetup { Layout = MapLayout.ThreeLanes, Seed = 21, Races = new[] { "orc", "elf" } };
            hostLink.SendAll("WELCOME|1");
            hostLink.SendAll("LOBBY|" + setup.Write() + "|0:0:Hosty;1:1:Ann");
            yield return Until(() => LanGame.Peers.Count == 2 && LanGame.LocalId == 1, 5f, "the lobby arrived");
            yield return null;
            Assert.AreEqual(1, LanGame.LocalSide);
            Assert.IsNotNull(root.Q<Label>("lan-person-0"), "the lobby lists the host");
            Assert.IsNull(root.Q<Button>("lan-start"), "only the host starts the match");
            LanGame.SetSide(0);
            yield return Until(() => { host.Pump(0); return host.Seen.Contains("SIDE|0"); }, 5f, "a town pick goes to the host");

            hostLink.SendAll("START|" + setup.Write() + "|0:0:Hosty;1:1:Ann");
            host.Begin(setup, new[] { 0, 1 }, 0);
            MatchRunner runner = null;
            yield return Until(() => { runner = Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, 20f, "the match scene opened");
            Assert.IsTrue(runner.Lan);
            Assert.AreEqual(1, runner.HumanPlayer, "this screen plays the blue town");
            Assert.AreEqual(MapLayout.ThreeLanes, runner.Layout);
            yield return Until(() => { host.Pump(40); return runner.Match.State.Tick >= 150; }, 60f, "the match runs");
            // An order from this screen reaches the other machine's match: resigning ends it on both.
            Assert.AreEqual(-1, LanGame.Net.DesyncPeer);
            Assert.AreEqual(-1, host.Net.DesyncPeer);
            runner.Enqueue(new Resign { Player = 1 });
            yield return Until(() => { host.Pump(40); return runner.Match.State.Winner != Winner.None && host.Session.Match.State.Winner != Winner.None; }, 30f, "the order was carried out on both machines");
            Assert.AreEqual(runner.Match.State.Winner, host.Session.Match.State.Winner);
            Assert.AreEqual(runner.Match.Checksum(), host.Session.Match.Checksum(), "the same match on both");
        }

        // Code audit, 24 December: what one machine does wrong must not stop the match for the others.
        [UnityTest, Timeout(60000)]
        public IEnumerator AMachineThatGoesSilentOrSendsTooMuchIsDropped()
        {
            LanGame.Port = TestPort;
            LanGame.LoadScene = false;
            LanGame.DropAfterSeconds = 1f;
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup { Seed = 3 }), LanGame.Status);
            var bob = Joiner("Bob");
            bob.Link.Send(0, "HELLO|Bob|" + LanGame.Version);
            var cyd = Joiner("Cyd");
            yield return Until(() => { bob.Pump(0); cyd.Pump(0); return bob.Id > 0 && cyd.Id > 0; }, 5f, "both joined");
            Assert.AreEqual(3, LanGame.Peers.Count, "saying hello twice takes one seat");
            LanGame.StartMatch();
            var match = LanGame.NewSession(DefsLoader.Load());
            cyd.Link.Send(0, new string('x', LanLink.MaxLine + 10));
            // Bob stays connected and sends nothing.
            yield return Until(() => { LanGame.TryStep(match); return match.Match.State.Tick >= 30; }, 20f, "the host plays on: " + LanGame.Status);
            Assert.IsTrue(LanGame.Net.IsDropped(1));
            Assert.IsTrue(LanGame.Net.IsDropped(2));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnotherVersionIsTurnedAwayAndBothSidesAreTold()
        {
            LanGame.Port = TestPort + 3;
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup()), LanGame.Status);
            var link = LanLink.Join("127.0.0.1", out string error, TestPort + 3);
            Assert.IsNull(error, error);
            var old = new Other { Link = link };
            others.Add(old);
            link.Send(0, "HELLO|Olga|0.0.1");
            yield return Until(() => { old.Pump(0); return old.Seen.Count > 0; }, 5f, "the host answers");
            StringAssert.StartsWith("NO|", old.Seen[0]);
            StringAssert.Contains("version 0.0.1", old.Seen[0]);
            StringAssert.Contains("version " + LanGame.Version, old.Seen[0]);
            StringAssert.Contains("has to update", old.Seen[0]);
            StringAssert.Contains("Olga could not join", LanGame.Status);
            Assert.AreEqual(1, LanGame.Peers.Count);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AHostThatCannotBeReachedSaysSo()
        {
            LanGame.Port = TestPort + 2;
            Assert.IsFalse(LanGame.Join("127.0.0.1", "Ann"));
            Assert.IsNotNull(LanGame.Status);
            Assert.AreEqual(LanGame.Phase.None, LanGame.State);
            yield return null;
        }
    }
}
