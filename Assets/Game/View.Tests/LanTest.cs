using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// LAN round, over real sockets on this machine: the game hosts and other machines (played here by a small stand-in
    /// that speaks the same lines and runs its own copy of the match) join, pick, play in step, lose their connection, come
    /// back and leave; and the game finds a host, joins it, plays the second town and comes back itself.
    /// </summary>
    public class LanTest
    {
        // Another machine: its own wire, its own match, its own lockstep. Its "person" is a bot giving orders for its side.
        sealed class Other
        {
            public LanLink Link;
            public bool Hosts;
            public int Id = -1, Conn;
            /// <summary>Its key to its own seat, the lobby as it last heard of it, and "round|setup|people" of the match it plays.</summary>
            public string Key = "0", Lobby, Match;
            public readonly List<string> Seen = new List<string>();
            public MatchSession Session;
            public Lockstep Net;
            BotController hands;
            readonly List<Command> buffer = new List<Command>();

            public string Round { get { return Match.Split('|')[0]; } }
            public LanSetup Setup { get { return LanSetup.Parse(Match.Split('|')[1]); } }

            /// <summary>Plays the match of a START line, or goes on from the host's.</summary>
            public void Ride(string match, MatchSession from = null)
            {
                Match = match;
                string round = Round;
                var people = new List<string>(match.Split('|')[2].Split(';'));
                int me = people.FindIndex(p => p.StartsWith(Id + ":"));
                var sides = people.ConvertAll(p => Int(p.Split(':')[1])).ToArray();
                Session = from ?? LanGame.SessionFor(Setup, DefsLoader.Load());
                Net = new Lockstep(sides, me, start: Session.Match.State.Tick, before: from != null ? Net : null);
                for (int i = 0; i < sides.Length; i++) if (people[i].EndsWith(":2")) Net.Drop(i, Session.Match.State.Tick);
                Net.Send = l => { if (Hosts) Link.SendAll("B|0|" + l); else Link.Send(0, "B|" + round + "|" + l); };
                hands = new BotController(sides[me], 500 + me);
            }

            /// <summary>As a host: everybody goes on from this machine's match.</summary>
            public void HandOut(string match, string line)
            {
                string save = LanGame.Packed(Session);
                Link.SendAll("STATE|" + match + "|" + line + "|" + save);
                Ride(match, LanGame.Unpacked(save));
            }

            public void Pump(int maxSteps)
            {
                while (Link.TryRead(out int conn, out string line))
                {
                    if (line == null) continue;
                    Conn = conn;
                    Seen.Add(line);
                    var p = line.Split(new[] { '|' }, 3);
                    if (Hosts)
                    {
                        if (p[0] == "B" && Net != null && p[1] == Round) Net.Receive(1, p[2]);
                        continue;
                    }
                    switch (p[0])
                    {
                        case "WELCOME": Id = Int(p[1]); Key = p[2]; break;
                        case "LOBBY": Lobby = line; break;
                        case "START": Ride(line.Substring(6)); break;
                        case "STATE":
                        {
                            var f = line.Substring(6).Split(new[] { '|' }, 5);
                            Ride(f[0] + "|" + f[1] + "|" + f[2], LanGame.Unpacked(f[4]));
                            break;
                        }
                        case "B": Net.Receive(Int(p[1]), p[2]); break;
                        case "DROP": Net.Drop(Int(p[1]), Int(p[2])); break;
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
        // What the skirmish screen and the LAN pages remember of the person who really plays here.
        internal static readonly string[] Picks =
        {
            GameSettings.TutorialOfferedKey, Banners.NameKey, Banners.LogoKey, SkirmishSetup.DifficultyKey, SkirmishSetup.FogOfWarKey, SkirmishSetup.RaceKey,
            SkirmishSetup.RivalRaceKey, SkirmishSetup.MapKey, SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, MainMenu.LanNameKey, MainMenu.LanAddressKey,
        };
        readonly List<Other> others = new List<Other>();
        KeptPrefs kept;

        [SetUp]
        public void Open()
        {
            kept = new KeptPrefs(Picks);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            PlayerPrefs.SetString(MainMenu.LanNameKey, "Ann");
            LanGame.Port = TestPort;
        }

        [TearDown]
        public void Close()
        {
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); // the next test may open a match by itself
            LanGame.Clear();
            LanGame.LoadScene = true;
            LanGame.Port = LanLink.Port;
            LanGame.DropAfterSeconds = 30f;
            foreach (var o in others) o.Link.Dispose();
            others.Clear();
            kept.Dispose();
        }

        static int Int(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        Other Joiner(string name)
        {
            var o = new Other();
            Dial(o, name);
            others.Add(o);
            return o;
        }

        static void Dial(Other o, string name)
        {
            o.Link = LanLink.Join("127.0.0.1", out string error, TestPort);
            Assert.IsNull(error, error);
            o.Link.Send(0, "HELLO|" + name + "|" + LanGame.Version + "|" + o.Key);
        }

        static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(done(), what + " (status: " + LanGame.Status + ")");
        }

        static void Press(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        MainMenu menu;
        VisualElement root;

        IEnumerator Menu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return MenuIsOpen();
        }

        IEnumerator MenuIsOpen()
        {
            menu = null;
            yield return Until(() => (menu = Object.FindAnyObjectByType<MainMenu>()) != null, 20f, "the menu opened");
            yield return null;
            yield return null;
            root = menu.GetComponent<UIDocument>().rootVisualElement;
        }

        static bool Says(string line) { return LanGame.Status != null && LanGame.Status.StartsWith(line); }

        [UnityTest, Timeout(300000)]
        public IEnumerator FriendsPickPlayInStepComeBackLeaveAndPlayAgain()
        {
            yield return Menu();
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
            Assert.IsNotNull(root.Q<Label>("lan-bot-1"), "nobody on the second town yet: the bot has it");

            var bob = Joiner("Bob");
            yield return Until(() => { bob.Pump(0); return bob.Id == 1 && LanGame.Peers.Count == 2; }, 5f, "Bob joined");
            Assert.AreEqual(1, LanGame.Peers[1].Side, "the second person goes to the emptier town");
            Assert.IsNotNull(root.Q<Label>("lan-person-1"), "the lobby lists Bob");
            // Whoever is first on a town picks its people, its name and its flag; what the game does not have is not taken.
            bob.Link.Send(0, "MINE|elf|" + Banners.Logos[4] + ":Night Riders|Bob");
            yield return Until(() => LanGame.Setup.Races[1] == "elf", 5f, "Bob rides with the elves");
            Assert.AreEqual("Night Riders", root.Q<Label>("lan-flag-1-name").text, "the host sees his outfit");
            bob.Link.Send(0, "MINE|dragon|nothing:<b>x|<b>Bob</b>");
            yield return Until(() => LanGame.Peers[1].Name == "bBobb", 5f, "a name is cleaned");
            Assert.AreEqual("elf", LanGame.Setup.Races[1]);
            Assert.AreEqual(Banners.Logos[4] + ":Night Riders", LanGame.Setup.Banners[1]);
            bob.Link.Send(0, "MINE|elf|" + Banners.Logos[4] + ":Night Riders|Ann");
            yield return Until(() => LanGame.Peers[1].Name == "Ann 2", 5f, "two of one name are told apart");
            bob.Link.Send(0, "MINE|elf|" + Banners.Logos[4] + ":Night Riders|Bob");

            var cyd = Joiner("Cyd");
            yield return Until(() => { cyd.Pump(0); return cyd.Id == 2 && LanGame.Peers.Count == 3; }, 5f, "Cyd joined");
            cyd.Link.Send(0, "SIDE|1"); // two on the second town against the host
            cyd.Link.Send(0, "MINE|orc|" + Banners.Logos[0] + ":Late|Cyd");
            yield return Until(() => LanGame.Peers[2].Side == 1 && LanGame.Peers[2].Race == "orc", 5f, "Cyd moved to the second town");
            Assert.AreEqual("elf", LanGame.Setup.Races[1], "Bob was there first");
            var full = Joiner("Dee");
            var late = Joiner("Eve");
            yield return Until(() => { full.Pump(0); late.Pump(0); return LanGame.Peers.Count == 4 && late.Seen.Count > 0; }, 5f, "four is the most");
            StringAssert.StartsWith("NO|", late.Seen[0], "a fifth person is turned away, and hears nothing else of the game");
            Assert.AreEqual(1, late.Seen.Count);
            full.Link.Dispose();
            yield return Until(() => LanGame.Peers.Count == 3, 5f, "someone leaving the lobby is taken off the list");

            Press(root, "lan-start");
            yield return Until(() => root.Q("loading-versus") != null, 5f, "the loading screen");
            var peoples = root.Query<Label>(className: "fe-versus__people").ToList();
            Assert.AreEqual(2, peoples.Count);
            Assert.AreEqual(MatchWiring.People(DefsLoader.Load(), "elf"), peoples[1].text, "the loading screen names Bob's people");
            yield return Until(() => { bob.Pump(0); cyd.Pump(0); return bob.Match != null && cyd.Match != null; }, 5f, "everyone is told to start");
            int seed = LanGame.Setup.Seed;
            Assert.AreEqual(seed, bob.Setup.Seed);
            Assert.AreEqual("elf", bob.Setup.Races[1]);
            StringAssert.EndsWith("|0:0:Ann:0;1:1:Bob:0;2:1:Cyd:0", bob.Match);

            MatchRunner runner = null;
            yield return Until(() => { runner = Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, 30f, "the match scene opened");
            Assert.IsTrue(runner.Lan);
            Assert.AreEqual(0, runner.HumanPlayer);
            Assert.IsFalse(runner.Save(SaveSlots.Quick, false), "a LAN match is not saved");
            yield return Until(() => { bob.Pump(40); cyd.Pump(40); return runner.Match.State.Tick >= 150; }, 60f, "the match runs with three machines");
            Assert.IsTrue(runner.Session.EnemyBotOff, "people hold the second town, so its bot is silent");
            runner.Paused = true;
            Assert.IsFalse(runner.Paused, "a LAN match is never held");

            // Cyd leaves on purpose: nobody waits.
            cyd.Link.Send(0, "BYE");
            yield return Until(() => { bob.Pump(40); return Says("Cyd left the match."); }, 5f, "the others hear it");
            int at = runner.Match.State.Tick;
            yield return Until(() => { bob.Pump(40); return runner.Match.State.Tick >= at + 60; }, 30f, "the match goes on without Cyd");
            Assert.IsTrue(bob.Net.IsDropped(2));

            // Bob's connection breaks: the match waits and says for whom, and he comes back into it.
            LanGame.DropAfterSeconds = 15f;
            bob.Link.Dispose();
            yield return Until(() => Says("Waiting for Bob to come back, "), 10f, "it says for whom it waits");
            at = runner.Match.State.Tick;
            for (int f = 0; f < 30; f++) yield return null;
            Assert.AreEqual(at, runner.Match.State.Tick, "nothing happens meanwhile");
            Dial(bob, "Bob");
            yield return Until(() => { bob.Pump(40); return bob.Round == "2" && Says("Bob is back."); }, 20f, "Bob is back");
            yield return Until(() => { bob.Pump(40); return runner.Match.State.Tick >= at + 60; }, 30f, "and the match goes on");
            Assert.IsTrue(bob.Net.IsDropped(2), "still without Cyd");
            InStep(bob);

            // Two machines that differ go on from the host's match.
            bob.Session.Match.State.Players[1].Gold += 500;
            yield return Until(() => { bob.Pump(40); return bob.Round == "3" && Says("Two machines did not agree on the match. It goes on from Ann's."); }, 20f, "a split is put right");
            at = runner.Match.State.Tick;
            yield return Until(() => { bob.Pump(40); return runner.Match.State.Tick >= at + 60; }, 30f, "and the match goes on");
            InStep(bob);

            // The match ends, and Play again finds the same people in the lobby.
            runner.Enqueue(new Resign { Player = 0 });
            yield return Until(() => { bob.Pump(40); return runner.Match.State.Winner != Winner.None && bob.Session.Match.State.Winner != Winner.None; }, 30f, "the order was carried out on both machines");
            Assert.AreEqual(runner.Match.Checksum(), bob.Session.Match.Checksum(), "the same match on both");
            Assert.AreEqual(LanGame.Phase.Lobby, LanGame.State);
            yield return Until(() => { bob.Pump(0); return bob.Lobby.EndsWith("|0:0:Ann:0;1:1:Bob:0"); }, 5f, "Bob hears that both are there, and Cyd is not");
            var hud = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            yield return Until(() => !hud.Q("end-screen").ClassListContains("hidden"), 20f, "the end screen");
            Press(hud, "end-play-again");
            yield return MenuIsOpen();
            Assert.AreEqual(MainMenu.Screen.Lan, menu.Showing);
            Assert.IsNotNull(root.Q<Label>("lan-person-1"), "Bob is still there");
            LanGame.LoadScene = false;
            Press(root, "lan-start");
            yield return Until(() => { bob.Pump(0); return bob.Round == "4"; }, 5f, "the next match");
            Assert.AreEqual(seed + 1, bob.Setup.Seed, "is another one");
        }

        static void InStep(Other other)
        {
            Assert.AreEqual(-1, LanGame.Net.DesyncPeer, "in step");
            Assert.AreEqual(-1, other.Net.DesyncPeer, "in step");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheGameFindsAHostPlaysTheSecondTownAndComesBack()
        {
            var link = LanLink.Host(out string error, TestPort);
            Assert.IsNull(error, error);
            var host = new Other { Link = link, Hosts = true, Id = 0 };
            others.Add(host);
            using (new LanSearch(TestPort + 1, "9|1|" + (int)MapLayout.Badlands + "|Hosty"))
            {
                yield return Menu();
                menu.ShowLanJoin();
                Assert.IsNotNull(root.Q<Label>("lan-nothing"), "nothing heard yet: the page says what to do");
                yield return Until(() => root.Q<Button>("lan-game-0") != null, 6f, "the game shows up by itself");
                Press(root, "lan-game-0");
            }
            yield return Until(() => { host.Pump(0); return host.Seen.Count > 0; }, 5f, "the host hears the newcomer");
            StringAssert.StartsWith("HELLO|Ann|" + LanGame.Version + "|0", host.Seen[0]);
            var setup = new LanSetup { Layout = MapLayout.Badlands, Seed = 21, Races = new[] { "orc", "elf" } };
            string game = setup.Write() + "|0:0:Hosty:0;1:1:Ann:0";
            link.SendAll("LOBBY|" + game);
            for (int f = 0; f < 20; f++) yield return null;
            Assert.AreEqual(LanGame.Phase.None, LanGame.State, "a lobby without this person in it is not believed");
            link.SendAll("WELCOME|1|77");
            link.SendAll("LOBBY|" + game);
            yield return Until(() => LanGame.Peers.Count == 2 && LanGame.LocalId == 1, 5f, "the lobby arrived");
            yield return null;
            Assert.AreEqual(1, LanGame.LocalSide);
            Assert.IsNotNull(root.Q<Label>("lan-person-0"), "the lobby lists the host");
            Assert.IsNull(root.Q<Button>("lan-start"), "only the host starts the match");
            Press(root, "lan-race-glacian"); // she came from the title: the skirmish pages were never built
            yield return Until(() => { host.Pump(0); return host.Seen.Exists(l => l.StartsWith("MINE|glacian|") && l.EndsWith("|Ann")); }, 5f, "her pick goes to the host");
            LanGame.SetSide(0);
            yield return Until(() => { host.Pump(0); return host.Seen.Contains("SIDE|0"); }, 5f, "a town pick too");

            link.SendAll("START|1|" + game);
            host.Ride("1|" + game);
            MatchRunner runner = null;
            yield return Until(() => { runner = Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, 30f, "the match scene opened");
            Assert.IsTrue(runner.Lan);
            Assert.AreEqual(1, runner.HumanPlayer, "this screen plays the second town");
            Assert.AreEqual(Palette.TeamRed, Palette.Team(1), "which wears the person's own colour all the same");
            Assert.AreEqual(Palette.TeamBlue, Palette.Team(0));
            yield return Until(() => { host.Pump(40); return runner.Match.State.Tick >= 100; }, 60f, "the match runs");
            InStep(host);

            // The connection breaks: this machine finds its way back by itself, with its key, and takes the host's match.
            link.Dispose();
            yield return Until(() => Says("The connection is lost. Trying to get back in"), 10f, "it says so");
            host.Link = link = LanLink.Host(out error, TestPort);
            Assert.IsNull(error, error);
            yield return Until(() => { host.Pump(40); return host.Seen.Exists(l => l == "HELLO|Ann|" + LanGame.Version + "|77"); }, 10f, "and calls the host again");
            link.SendAll("WELCOME|1|77");
            host.HandOut("2|" + game, "Ann is back.");
            int at = host.Session.Match.State.Tick;
            yield return Until(() => { host.Pump(40); return runner.Match.State.Tick >= at + 60; }, 30f, "the match goes on");
            Assert.AreEqual("Ann is back.", LanGame.Status);
            Assert.AreEqual(1, runner.HumanPlayer);
            InStep(host);

            // An order from this screen reaches the other machine's match: resigning ends it on both. The host is a moment
            // ahead and starts the next match at once: this machine ends its own first and then rides along.
            runner.Enqueue(new Resign { Player = 1 });
            var theirs = host.Session;
            yield return Until(() => { host.Pump(40); return theirs.Match.State.Winner != Winner.None; }, 30f, "the order was carried out");
            var mine = runner.Match;
            setup.Seed++;
            game = setup.Write() + "|0:0:Hosty:0;1:1:Ann:0";
            link.SendAll("LOBBY|" + game);
            link.SendAll("START|3|" + game);
            host.Ride("3|" + game);
            yield return Until(() => { host.Pump(40); runner = Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null && runner.Match != mine && runner.Match.State.Tick >= 30; }, 40f, "the next match runs");
            Assert.AreEqual(theirs.Match.Checksum(), mine.Checksum(), "the last one ended the same on both");
            Assert.AreEqual(22, runner.Session.Seed);
            InStep(host);

            link.SendAll("BYE");
            yield return Until(() => Says("The host left. The bot rides for the others."), 5f, "the host leaves");
            at = runner.Match.State.Tick;
            yield return Until(() => runner.Match.State.Tick >= at + 30, 10f, "the match goes on with the bot");
        }

        // Weather maps round, and the owner's decisions (23 Dec): a LAN game plays its map's own weather (it is not
        // picked), and the id every machine plays is the one in the host's line.
        [UnityTest, Timeout(120000)]
        public IEnumerator ALanGameStartsWithTheMapsOwnWeather()
        {
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherKey);
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherForKey);
            yield return Menu();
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
            yield return Until(() => { bob.Pump(0); return bob.Lobby != null; }, 5f, "Bob sees the lobby");
            Assert.AreEqual("thunder", LanSetup.Parse(bob.Lobby.Split('|')[1]).Weather, "the weather id is in the host's line");
            LanGame.LoadScene = false; // the lines and the matches built from them are the test; the scene stays the menu
            LanGame.StartMatch();
            yield return Until(() => { bob.Pump(0); return bob.Match != null; }, 5f, "Bob is told to start");
            Assert.AreEqual("thunder", bob.Setup.Weather, "and in the start line");
            var mine = LanGame.NewSession(defs); // the match this machine plays
            Assert.IsNotNull(mine.Match.State.Weather, "the host's match has weather");
            Assert.AreEqual("thunder", mine.Match.State.Weather.id);
            Assert.AreEqual("thunder", bob.Session.Match.State.Weather.id, "the joiner's match has the same weather");
            Assert.AreEqual(mine.Match.Checksum(), bob.Session.Match.Checksum(), "the same match on both");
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
        }

        // Code audit, 24 December: what one machine does wrong must not stop the match for the others.
        [UnityTest, Timeout(60000)]
        public IEnumerator AMachineThatGoesSilentOrSendsTooMuchIsDropped()
        {
            LanGame.LoadScene = false;
            LanGame.DropAfterSeconds = 1f;
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup { Seed = 3 }), LanGame.Status);
            var bob = Joiner("Bob");
            bob.Link.Send(0, "HELLO|Bob|" + LanGame.Version + "|0");
            var cyd = Joiner("Cyd");
            yield return Until(() => { bob.Pump(0); cyd.Pump(0); return bob.Id > 0 && cyd.Id > 0; }, 5f, "both joined");
            Assert.AreEqual(3, LanGame.Peers.Count, "saying hello twice takes one seat");
            LanGame.StartMatch();
            var match = LanGame.NewSession(DefsLoader.Load());
            cyd.Link.Send(0, new string('x', LanLink.MaxLine + 10));
            // Bob stays connected and sends nothing.
            yield return Until(() => { LanGame.TryStep(match); return match.Match.State.Tick >= 30; }, 20f, "the host plays on");
            Assert.IsTrue(LanGame.Net.IsDropped(1));
            Assert.IsTrue(LanGame.Net.IsDropped(2));
        }

        // Two machines with one key would throw each other out of the seat, again and again.
        [UnityTest, Timeout(60000)]
        public IEnumerator WhoTakesAnEmptySeatGetsAKeyOfTheirOwn()
        {
            LanGame.LoadScene = false;
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup { Seed = 3 }), LanGame.Status);
            var bob = Joiner("Bob");
            yield return Until(() => { bob.Pump(0); return bob.Id > 0; }, 5f, "Bob joined");
            LanGame.StartMatch();
            bob.Link.Send(0, "BYE");
            yield return Until(() => LanGame.Peers[1].Seat == LanSeat.Gone, 5f, "Bob left the match");

            var cyd = Joiner("Cyd");
            yield return Until(() => { cyd.Pump(0); return cyd.Id > 0; }, 5f, "Cyd takes the empty seat");
            Assert.AreNotEqual(bob.Key, cyd.Key, "with a key of their own");

            bob.Link.Dispose();
            bob.Seen.Clear();
            Dial(bob, "Bob");
            yield return Until(() => { bob.Pump(0); return bob.Seen.Count > 0; }, 5f, "Bob hears back");
            StringAssert.StartsWith("NO|", bob.Seen[0], "the seat is taken");
            Assert.AreEqual("Cyd", LanGame.Peers[1].Name);
            Assert.AreEqual(LanSeat.Here, LanGame.Peers[1].Seat, "and Cyd stays in it");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnotherVersionIsTurnedAwayAndBothSidesAreTold()
        {
            Assert.IsTrue(LanGame.Host("Hosty", new LanSetup()), LanGame.Status);
            var old = new Other { Link = LanLink.Join("127.0.0.1", out string error, TestPort) };
            Assert.IsNull(error, error);
            others.Add(old);
            old.Link.Send(0, "HELLO|Olga|0.0.1");
            yield return Until(() => { old.Pump(0); return old.Seen.Count > 0; }, 5f, "the host answers");
            StringAssert.StartsWith("NO|", old.Seen[0]);
            StringAssert.Contains("version 0.0.1", old.Seen[0]);
            StringAssert.Contains("version " + LanGame.Version, old.Seen[0]);
            StringAssert.Contains("has to update", old.Seen[0]);
            StringAssert.Contains("Olga could not join", LanGame.Status);
            Assert.AreEqual(1, LanGame.Peers.Count);
        }

        // A Mac lets the game through only once its person has said yes, which may be many seconds after the click.
        [UnityTest, Timeout(60000)]
        public IEnumerator AHostThatAnswersLateIsJoinedAndOneThatNeverDoesIsNamed()
        {
            LanGame.DropAfterSeconds = 2f;
            LanGame.Join("127.0.0.1", "Ann");
            Assert.AreEqual("Joining...", LanGame.Status);
            yield return Until(() => LanGame.Status != "Joining...", 8f, "it gives up");
            StringAssert.StartsWith("No answer from 127.0.0.1. Are you on the same Wi-Fi", LanGame.Status);
            Assert.AreEqual(LanGame.Phase.None, LanGame.State);

            LanGame.DropAfterSeconds = 10f;
            LanGame.Join("127.0.0.1", "Ann");
            yield return new WaitForSecondsRealtime(1.5f);
            var host = new Other { Link = LanLink.Host(out string error, TestPort), Hosts = true };
            Assert.IsNull(error, error);
            others.Add(host);
            yield return Until(() => { host.Pump(0); return host.Seen.Count > 0; }, 5f, "a host that opens later is still joined");
            StringAssert.StartsWith("HELLO|Ann|", host.Seen[0]);
        }
    }
}
