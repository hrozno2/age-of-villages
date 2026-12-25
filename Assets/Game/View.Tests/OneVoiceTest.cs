using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The core game speaks in three places, and little (owner: "tons of popups in the section above the minimap" and
    /// "things like towers falling i didnt notice"): the banner under the clock, the one row over the minimap, the log. The
    /// match is held and hit by hand, a tick at a time. Pictures: voice-calm, voice-attack, voice-lost, voice-won, voice-log.
    /// </summary>
    public class OneVoiceTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        MatchRunner runner;
        VisualElement root;
        MatchState s;
        GameDefs d;
        int me, them;

        [SetUp] public void ForgetSetupPicks() { core.ForgetSetupPicks(); }
        [TearDown] public void PutThingsBack() { core.PutThingsBack(); FogOfWar.Force = null; }

        // Three and a half minutes in, with a town that has soldier buildings; then the match is held.
        IEnumerator Begin()
        {
            FogOfWar.Force = false;
            yield return CoreHudTest.StartCoreGame();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            root = Object.FindAnyObjectByType<HudController>().Root;
            s = runner.Match.State; d = runner.Match.Defs;
            me = runner.HumanPlayer; them = Sides.Rival(s, me);
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(2100);
            runner.DebugBotPlaysHuman = false;
            runner.Paused = true;
            for (int f = 0; f < 4; f++) yield return null;
            yield return Pass(100); // the goal, said as the match opens, is gone
        }

        string Banner { get { var p = root.Q("poster"); return p.ClassListContains("hidden") ? "" : root.Q<Label>("poster-title").text; } }
        string Row { get { return root.Q<Label>("next-step-text").text; } }
        Button RowButton { get { return root.Q<Button>("next-step-do"); } }
        string Press { get { return RowButton.ClassListContains("hidden") ? "" : RowButton.text; } }
        static bool Logged(string part) { return Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains(part)); }

        Building Tower(int owner, int lane)
        {
            return s.Buildings.Where(b => b.Owner == owner && b.Lane == lane && b.Hp > 0 && d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].laneTier < 3)
                .OrderBy(b => d.buildings[b.Def].laneTier).First();
        }

        Vector3 At(Building b) { return WorldSpace.FootprintCenter(b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height); }

        IEnumerator Pass(int ticks) { s.Tick += ticks; for (int f = 0; f < 3; f++) yield return null; }

        void Event(MatchEventKind kind, string text, int ticks, string sub = "")
        {
            int until = s.Tick + ticks;
            MatchEvents.Current.Post(new MatchEvent { Kind = kind, Side = me, HeroDef = -1, Text = text, Sub = sub, Lane = 1, At = Vector3.one, AskBuilding = DefIndex.Building(d, "lumbercamp"), Still = () => s.Tick < until });
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator FourTowersFallAndEachIsSeenWhileTheRestKeepsQuiet()
        {
            yield return Begin();
            var falls = new Dictionary<int, int> { { 4920, 0 }, { 8140, 1 }, { 9750, 2 }, { 10840, 0 } }; // 8:12, 13:34, 16:15, 18:04
            var others = new List<int>(); var said = new Dictionary<string, int>();
            string banner = "", row = "";
            int news = 0;
            foreach (var b in s.Buildings) if (b.Owner == me && d.buildings[b.Def].laneTier > 0) b.Hp = TownTech.MaxHp(s, d, b); // whole, whatever the match did to them
            for (s.Tick = 4500; s.Tick <= 10900; s.Tick += 10)
            {
                foreach (var fall in falls)
                {
                    if (s.Tick >= fall.Key - 100 && s.Tick < fall.Key) { var t = Tower(me, fall.Value); t.Hp -= TownTech.MaxHp(s, d, t) / 20; }
                    if (s.Tick == fall.Key) s.Buildings.Remove(Tower(me, fall.Value));
                }
                if (s.Tick % 150 == 0) // a busy match: something every fifteen seconds
                    switch (news++ % 6)
                    {
                        case 0: Event(MatchEventKind.TownHit, "east", 100); break;
                        case 1: Event(MatchEventKind.HallGrown, "Town Hall 2", 0); break;
                        case 2: Event(MatchEventKind.CampLost, "Lumber Camp", 600, "wood"); break;
                        case 3: Event(MatchEventKind.HeroDied, "Your hero is down: Outlaw", 0); break;
                        case 4: Event(MatchEventKind.HelpNeeded, "Middle", 200); break;
                        case 5: Event(MatchEventKind.HighNoon, "", 0); break;
                    }
                yield return null; yield return null;
                if (falls.TryGetValue(s.Tick, out int lane)) StringAssert.StartsWith(LaneColours.Name(s.Map, lane) + " tower lost", Banner, "at " + s.Tick / 10 + " s, within the second");
                if (Banner != banner) { banner = Banner; if (banner.Length > 0 && !banner.Contains("tower") && !banner.StartsWith("Enemies at")) others.Add(s.Tick); }
                if (Row != row)
                {
                    row = Row;
                    // Coming back to what is still true after a tower's alarm is no new message.
                    bool known = said.TryGetValue(row, out int last) && s.Tick - last < 600;
                    if (row.StartsWith("Enemies at")) Assert.AreEqual("Defend: all to Middle", Press, "an attack on the town has its button");
                    if (!known && (row.StartsWith("Enemies at") || row.Contains("Camp lost") || row.Contains("needs help"))) { said[row] = s.Tick; others.Add(s.Tick); }
                }
            }
            Assert.IsNotEmpty(others, "the rest is said too");
            foreach (int from in others) Assert.LessOrEqual(others.Count(t => t >= from && t < from + 600), 2, "in the minute from " + from / 10 + " s: " + string.Join(", ", others));
            foreach (var part in new[] { "North tower lost", "Middle tower lost", "South tower lost", "Enemies at your east gate", "Town Hall 2 stands", "Lumber Camp lost: no wood", "Middle needs help", "High Noon. From" }) Assert.IsTrue(Logged(part), part + " is in the log");
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator EveryButtonDoesWhatItSays()
        {
            yield return Begin();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var place = Object.FindAnyObjectByType<PlacementController>();
            var press = RowButton.parent.worldBound; // the row's foot: the button stands at its right end
            Assert.IsNotEmpty(StreamOrders.SoldierBuildings(s, me), "a town with soldier buildings");

            // A scratch is no attack; a real one is, and it held once nothing hits it any more.
            var south = Tower(me, 2);
            south.Hp = TownTech.MaxHp(s, d, south);
            yield return Pass(100);
            south.Hp -= 10;
            yield return Pass(1);
            StringAssert.DoesNotContain("under attack", Row);
            south.Hp -= TownTech.MaxHp(s, d, south) / 10;
            yield return Pass(1);
            Assert.AreEqual("Your South tower is under attack", Row);
            Assert.AreEqual("All to South", Press);
            Assert.AreEqual(press.yMax, RowButton.worldBound.yMax, 1f, "the button stays in its place");
            Assert.AreEqual(press.xMax, RowButton.worldBound.xMax, 1f, "the button stays in its place");
            var focus = rig.Focus;
            CoreHudTest.Click(RowButton);
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 3);
            runner.Paused = true;
            foreach (int id in StreamOrders.SoldierBuildings(s, me)) Assert.AreEqual(2, AgeOfVillages.Sim.Stream.LaneOf(s, id), "everybody goes south");
            Assert.Less((rig.Focus - focus).magnitude, 0.5f, "the view stays");
            yield return Pass(1);
            Assert.AreEqual("", Press, "done: no button any more");
            yield return Pass(60);
            Assert.AreEqual("Your South tower held.", Row);
            yield return Pass(60);
            StringAssert.DoesNotContain("held", Row);

            // Their tower falls: as big as a loss, in gold; its button looks there.
            var north = Tower(them, 0);
            s.Buildings.Remove(north);
            yield return Pass(1);
            Assert.AreEqual("Their North tower fell!", Banner);
            Assert.IsFalse(root.Q("poster").ClassListContains("poster--loss"));
            CoreHudTest.Click(root.Q<Button>("poster-do"));
            yield return Pass(1);
            Assert.Less((rig.Focus - At(north)).magnitude, 2f, "the view is there");

            // Two of ours within three seconds are one banner, and two lines.
            yield return Pass(40);
            s.Buildings.Remove(Tower(me, 2));
            yield return Pass(1);
            Assert.AreEqual("South tower lost", Banner);
            Assert.IsTrue(root.Q("poster").ClassListContains("poster--loss"));
            Assert.AreEqual("All to South", root.Q<Button>("poster-do").text);
            s.Buildings.Remove(Tower(me, 2));
            yield return Pass(10);
            Assert.AreEqual("2 towers lost on the South trail", Banner);
            Assert.IsTrue(Logged("South tower lost. The next one stands behind it.") && Logged("South tower lost. Nothing else guards"), "both in the log");

            // A camp goes: its button takes the same building up to place.
            yield return Pass(700);
            int def = DefIndex.Building(d, "lumbercamp");
            var camp = s.Buildings.First(b => b.Owner == me && b.Def == def);
            camp.Hp -= 10;
            yield return Pass(1);
            s.Buildings.Remove(camp);
            yield return Pass(1); yield return Pass(1); // the row looks once a tick, before the news of this one
            StringAssert.StartsWith(d.buildings[def].name + " lost: no wood from there", Row);
            Assert.AreEqual("Rebuild", Press);
            runner.Paused = false; // a paused match takes no building orders
            CoreHudTest.Click(RowButton);
            Assert.IsTrue(place.Active && place.Def == def, "it is in hand");
            place.Cancel();
            runner.Paused = true;

            // The log is closed, counts, opens and closes; a line keeps its button.
            var log = root.Q(EventFeed.LogName); var open = root.Q<Button>("log-open");
            Assert.IsFalse(HudOverlapTest.Shown(log), "closed by itself");
            StringAssert.IsMatch("^Log [0-9]+$", open.text);
            CoreHudTest.Click(open);
            yield return Pass(1);
            Assert.IsTrue(HudOverlapTest.Shown(log));
            Assert.AreEqual("Close", open.text);
            Assert.IsTrue(log.Query<Button>(className: "news__do").ToList().Any(b => b.text == "All to South" && HudOverlapTest.Shown(b)), "a banner's button is on its line");
            CoreHudTest.Click(open);
            yield return Pass(1);
            Assert.IsFalse(HudOverlapTest.Shown(log));
            Assert.AreEqual("Log", open.text);
        }

        // New players: "Enemy inside my town, no way to call the soldiers home." The button is on the banner, in the row and in
        // the log; the row speaks of nothing else; new soldiers come out at home and fight in the town.
        [UnityTest, Timeout(400000)]
        public IEnumerator TheTownIsDefendedByOneButton()
        {
            yield return Begin();
            var hall = Defence.HallCentre(s, d, me);
            int rider = DefIndex.Unit(d, "rider");
            StreamControls.AllTo(runner, 0);
            runner.Paused = false; yield return SimWait.Ticks(runner, 2); runner.Paused = true;
            var foes = new List<Unit>();
            for (int i = 0; i < 6; i++)
            {
                var foe = new Unit { Id = s.NextEntityId++, Owner = them, Def = rider, Slot = -1, Lane = 1, Pos = new Vec2i(hall.X + 5000, hall.Y + i * 400), Hp = 3000, MaxHp = 3000, Damage = 1, CooldownTicks = 10 };
                s.Units.Add(foe); foes.Add(foe);
            }
            yield return Pass(1); yield return Pass(1);
            StringAssert.StartsWith("Enemies at your ", Banner);
            StringAssert.StartsWith("Enemies at your ", Row);
            Assert.AreEqual("Look", root.Q<Button>("poster-do").text);
            Assert.AreEqual("Defend: all to Middle", root.Q<Button>("poster-defend").text);
            Assert.AreEqual("Defend: all to Middle", Press);
            var foot = RowButton.parent.worldBound;
            Assert.LessOrEqual(root.Q("log-open").worldBound.xMax, RowButton.worldBound.xMin, "the row's two buttons stand side by side");
            Assert.LessOrEqual(RowButton.worldBound.xMax, foot.xMax + 1f);
            ResourceWarning.Report("Lumber Camp", 9000, 0, 0);
            yield return Pass(1);
            StringAssert.StartsWith("Enemies at your ", Row, "nothing but the defence");

            int last = s.NextEntityId;
            CoreHudTest.Click(root.Q<Button>("poster-defend"));
            var seen = new HashSet<int>(); bool fights = false;
            runner.Paused = false;
            for (int t = 0; t < 40 && !(seen.Count > 0 && fights); t++)
            {
                yield return SimWait.Ticks(runner, 5);
                foreach (var u in s.Units)
                {
                    if (u.Owner != me || u.IsHero || u.Id < last) continue;
                    if (seen.Add(u.Id)) { Assert.AreEqual(1, u.Lane, "sent to the Middle"); Assert.IsTrue(Defence.InZone(s, d, me, u.Pos), "it comes out at home"); }
                    fights |= foes.Exists(f => f.Id == u.TargetEntityId) && Defence.InZone(s, d, me, u.Pos);
                }
            }
            runner.Paused = true;
            Assert.IsNotEmpty(seen, "new soldiers came out");
            Assert.IsTrue(fights, "and one of them fights in the town");

            foreach (var f in foes) s.Units.Remove(f);
            yield return Pass(1); yield return Pass(1);
            StringAssert.DoesNotContain("Enemies at", Row, "over: the row goes on");
        }

        // What the row says when nothing is wrong: never that all is well while something waits to be decided. And the words
        // for a charge, a style, the weather and their burning Town Hall.
        [UnityTest, Timeout(400000)]
        public IEnumerator NothingWaitsUnsaidAndTheWordsSayForWhom()
        {
            yield return Begin();
            bool asked = false; string seen = "";
            for (int i = 0; i < 150 && !asked; i++)
            {
                s.HouseRules.AllWait[me] = 0;
                var p = s.Players[me];
                p.Wood = p.Gold = p.Food = 3000000;
                yield return Pass(1);
                var step = StreamStep.For(s, d, me);
                string said = Row, press = Press;
                bool waits = step.Kind != StepKind.None || BuildBoard.Open(s, d, me) != BoardChoice.None;
                if (waits) Assert.AreNotEqual("All is well.", said, "a " + step.Kind + " waits at " + s.Tick / 10 + " s");
                asked = step.Kind == StepKind.All && press == "All there";
                seen += " " + step.Kind + (step.Kind == StepKind.Build ? ":" + d.buildings[step.Subject].id : "");
                // Do what it says: a building simply stands.
                if (step.Kind == StepKind.Build)
                {
                    var def = d.buildings[step.Subject];
                    s.Buildings.Add(new Building { Id = s.NextEntityId++, Owner = me, Def = step.Subject, Origin = s.Map.TownHalls[me], Hp = def.hp, Complete = true, Workers = def.workers, Powered = true });
                }
                else if (step.Kind != StepKind.None && step.Kind != StepKind.All) CoreHudTest.Click(RowButton);
                if (BuildBoard.CanPickBuild(s, d, me)) runner.Enqueue(new PickBuild { Player = me, Build = BuildBoard.Rules(d).builds.FindIndex(b => b.firstPick) });
                runner.Paused = false; yield return SimWait.Ticks(runner, 5); runner.Paused = true;
            }
            Assert.IsTrue(asked, "the proposal which trail to send everybody to was shown; the steps were" + seen);

            // The answer to a press is in the row for a moment: the log is closed.
            StreamControls.AllTo(runner, 0);
            yield return Pass(1);
            StringAssert.StartsWith("New soldiers go North.", Row);

            var rules = BuildBoard.Rules(d);
            foreach (var b in rules.builds) Assert.IsNotEmpty(rules.answers.Find(a => a.id == b.id)?.text ?? "", b.id + ": what helps against it");
            foreach (var id in new[] { "stable", "range", "sheriff", "watchtower" }) Assert.IsTrue(AgeOfVillages.Sim.Stream.Offered(s, d, DefIndex.Building(d, id), me), id + " is what the answers name");

            var hall = s.Buildings.First(b => b.Owner == them && d.buildings[b.Def].id == Placement.TownHallId);
            hall.Hp = TownTech.MaxHp(s, d, hall) / 2 - 1;
            yield return Pass(1); yield return Pass(40);
            Assert.IsTrue(Logged("Their Town Hall is burning!"));

            foreach (int side in new[] { me, them })
            {
                s.Units.Add(new Unit { Id = s.NextEntityId++, Owner = side, Def = DefIndex.Unit(d, "rider"), Slot = -1, Lane = 1, Pos = Defence.HallCentre(s, d, side), Hp = 100, MaxHp = 100, Damage = 1, CooldownTicks = 10 });
                s.HouseRules.Events.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Stampede, Player = side, Hero = 1, Gold = 8 });
                yield return Pass(1); yield return Pass(1);
            }
            Assert.IsTrue(Logged("8 of your riders charge down Middle") && Logged("8 of their riders charge down Middle"));
            StringAssert.EndsWith("It hits both sides.", AgeOfVillages.View.Cine.CineData.File.MapEvent("flashFlood").line);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Pictures()
        {
            yield return Begin();
            var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.TileCenter(s.Map.TownHalls[me]), 26f);
            for (int f = 0; f < 60; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "voice-calm", 1366, 768);
            var south = Tower(me, 2);
            south.Hp -= TownTech.MaxHp(s, d, south) / 4;
            yield return Pass(1);
            yield return CoreHudTest.Shot(doc, "voice-attack", 1366, 768);
            s.Buildings.Remove(south);
            yield return Pass(1);
            yield return CoreHudTest.Shot(doc, "voice-lost", 1366, 768);
            yield return Pass(100);
            s.Buildings.Remove(Tower(them, 0));
            yield return Pass(1);
            yield return CoreHudTest.Shot(doc, "voice-won", 1366, 768);
            yield return Pass(60);
            Event(MatchEventKind.TownHit, "east", 100);
            yield return Pass(1); yield return Pass(1);
            for (int f = 0; f < 30; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "voice-town", 1366, 768);
            // A tip of the guided match opens the log by itself; its buttons are whole at this size (seen half cut off).
            EventFeed.PostButtons(NewsKind.Brass, "guide:test", "Your first buildings stand. When you have a quiet moment, click the glowing Play Style button and choose one of the three paths. The one marked Easiest is right for a first match.", "icon-i-lead", 0f,
                new NewsButton("tip-ok", "Got it", () => { }), new NewsButton("tip-skip", "Skip all", () => { }));
            yield return Pass(1);
            for (int f = 0; f < 30; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "voice-tip", 1366, 768);
            Assert.LessOrEqual(root.Q("tip-skip").worldBound.yMax, root.Q(EventFeed.LogName).worldBound.yMax + 0.5f, "the tip's buttons are inside the log");
            EventFeed.Retire("guide:test");
            yield return Pass(1);
            Event(MatchEventKind.WagonLost, "the Silver Spurs for your Outlaw", 0);
            CoreHudTest.Click(root.Q<Button>("log-open"));
            yield return Pass(100);
            yield return CoreHudTest.Shot(doc, "voice-log", 1366, 768);
        }
    }
}
