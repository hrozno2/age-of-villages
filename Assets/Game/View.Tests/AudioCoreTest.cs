using System.Collections.Generic;
using System.Linq;
using System.Text;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The core game's sound by numbers (nobody listens here): everybody fires, strikes, moves and falls with the sound of
    /// what is drawn, each big moment has one short sound, and the purse rings only for the player's own orders and for big
    /// sums. No scene and no speaker: the match's changes are read and the voices planned as the game does it.
    /// </summary>
    public class AudioCoreTest
    {
        static readonly Vec2i Place = new Vec2i(40000, 40000);

        AudioTuning t;
        AudioEvents ev;
        Match m;
        MatchState s;
        GameDefs d;
        int nextId;

        void Start(string mine = null, string theirs = null)
        {
            t = AudioTuning.Load();
            m = new MatchSession(MapLayout.Badlands, 3, 5, 0, DefsLoader.Load(), races: new[] { mine, theirs }, houseRules: "stream").Match;
            s = m.State; d = m.Defs;
            s.Tick = 1200; // every kind of step is listened for on this tick
            nextId = 900000;
            ev = new AudioEvents(t) { Focus = WorldSpace.FromMilli(Place) };
            ev.Reset(m, 0);
        }

        List<AudioEvent> Hear() { var l = new List<AudioEvent>(); ev.Collect(m, l); return l; }
        static string Ids(IEnumerable<AudioEvent> l) { return string.Join(" ", l.Select(e => Synth.Id(e.Sound))); }

        // What is heard from where the unit stands; "" for nothing.
        string At(Unit u)
        {
            var at = WorldSpace.FromMilli(u.Pos);
            return Ids(Hear().Where(e => !e.Global && (e.Pos - at).sqrMagnitude < 1e-6f));
        }

        // A fighter comes, strikes, takes a step and is gone.
        (string shot, string step, string fall) Listen(Unit u)
        {
            u.Id = ++nextId; u.Hp = u.MaxHp = 100; u.Pos = Place; u.Cooldown = 0;
            s.Units.Add(u);
            Hear();
            u.Cooldown = 10;
            string shot = At(u);
            u.Pos = new Vec2i(Place.X + 400, Place.Y);
            string step = At(u);
            s.Units.Remove(u);
            return (shot, step, At(u));
        }

        // Everybody who fights in the core game: a soldier of each kind, each hero, each monster.
        IEnumerable<(string id, Unit unit)> Fighters()
        {
            for (int i = 0; i < d.units.Count; i++) yield return (d.units[i].id, new Unit { Owner = 0, Def = i });
            for (int i = 0; i < d.heroes.Count; i++) { s.Heroes[0].Def = i; yield return (d.heroes[i].unit.id, new Unit { Owner = 0, Def = -1, Slot = -1, IsHero = true, HeroIndex = 0 }); }
            for (int i = 0; i < d.lane.campUnits.Count; i++) yield return (d.lane.campUnits[i].id, new Unit { Owner = Camps.Neutral, Def = i });
        }

        // The weapon the figure is drawn with (FigureStyle, UnitViews.Fire), by ear; "monster" for a beast's own voice.
        static string Drawn(string id)
        {
            switch (id)
            {
                case "rider": return "hit.sabre";
                case "wrangler": return "hit.whip";
                case "brawler": return "hit.melee";
                case "prospector": return "hit.pick";
                case "sapper": return "weapon.stick";
                case "sawbones": return "weapon.vial";
                case "ironwagon": return "weapon.tower";
                case "gatlingwagon": return "weapon.gatling";
                case "fieldcannon": return "weapon.cannon";
            }
            switch (FigureStyle.Of(id).Weapon)
            {
                case Weapon.None: return "";
                case Weapon.Shotgun: return "weapon.shotgun";
                case Weapon.Rifle: return "weapon.rifle";
                case Weapon.Pistol: case Weapon.TwoPistols: return "weapon.pistol";
                case Weapon.Zap: return "weapon.zap";
                default: return "monster";
            }
        }

        // The Deputy fired a shotgun and sounded like a punch, the Gatling Wagon like a spark, the Sapper's dynamite like a pistol (24 Dec).
        [Test]
        public void EverybodyFiresAndStrikesWithWhatItHolds()
        {
            Start();
            var wrong = new StringBuilder();
            foreach (var (id, unit) in Fighters())
            {
                if (FigureStyle.Of(id).Weapon == Weapon.Flyer) continue; // a great bird strikes with its cry or with lightning
                string want = Drawn(id), heard = Listen(unit).shot;
                if (want == "monster" ? !heard.StartsWith("monster.") : heard != want) wrong.Append(id + ": drawn " + want + ", heard " + heard + "\n");
            }
            Assert.AreEqual("", wrong.ToString());
        }

        // An airship floated by in boots, a cannon fell like a man.
        [Test]
        public void MachinesRollAndBreakBeastsPadAndRidersRide()
        {
            Start();
            var wrong = new StringBuilder();
            foreach (var (id, unit) in Fighters())
            {
                bool wheels = id == "ironwagon" || id == "gatlingwagon" || id == "fieldcannon", ship = id == "airship";
                var gait = FigureStyle.Of(id).Gait;
                string step = wheels ? "unit.wagon" : ship ? "unit.airship" : id == "rider" || id == "ammomule" ? "unit.hooves"
                    : gait == Gait.Flyer ? "unit.wings" : gait == Gait.Quadruped ? "unit.paws" : "unit.steps";
                string fall = unit.IsHero ? "" : wheels || ship ? "unit.wreck" : "unit.down";
                var heard = Listen(unit);
                if (heard.step != step) wrong.Append(id + " moves: " + heard.step + ", not " + step + "\n");
                if (heard.fall != fall) wrong.Append(id + " falls: " + heard.fall + ", not " + fall + "\n");
            }
            Assert.AreEqual("", wrong.ToString());
        }

        [Test]
        public void AHeroWalksInBootsAndRidesOnHooves()
        {
            Start();
            s.Heroes[0].Def = d.heroes.FindIndex(h => h.id == "wrangler");
            var hero = new Unit { Owner = 0, Def = -1, Slot = -1, IsHero = true, HeroIndex = 0 };
            Assert.AreEqual("unit.steps", Listen(hero).step, "on foot, as he is drawn");
            var well = s.Frontier.Wells.Heroes[0];
            well.MountTicks = 100; well.MountPercent = 30;
            Assert.AreEqual("unit.hooves", Listen(hero).step, "in the saddle");
        }

        [Test]
        public void OnlyTheNearestOfAKindIsHeardWalking()
        {
            Start();
            int deputy = d.units.FindIndex(u => u.id == "deputy");
            var near = new Unit { Id = ++nextId, Def = deputy, Hp = 100, Pos = new Vec2i(Place.X + 1000, Place.Y) };
            var far = new Unit { Id = ++nextId, Def = deputy, Hp = 100, Pos = new Vec2i(Place.X + 9000, Place.Y) };
            s.Units.Add(far); s.Units.Add(near);
            Hear();
            near.Pos = new Vec2i(near.Pos.X, near.Pos.Y + 400); far.Pos = new Vec2i(far.Pos.X, far.Pos.Y + 400);
            var heard = Hear().Where(e => e.Sound == Sound.Footsteps).ToList();
            Assert.AreEqual(1, heard.Count);
            Assert.AreEqual(WorldSpace.FromMilli(near.Pos), heard[0].Pos);
        }

        [Test]
        public void AnOrcsPistolIsItsFist()
        {
            Start("orc");
            int gunslinger = d.units.FindIndex(u => u.id == "gunslinger");
            Assert.AreEqual("hit.melee", Listen(new Unit { Owner = 0, Def = gunslinger }).shot, "drawn as a flying fist");
            Assert.AreEqual("weapon.pistol", Listen(new Unit { Owner = 1, Def = gunslinger }).shot);
        }

        [Test]
        public void EachFighterHasOneLineInEachList()
        {
            Start();
            foreach (var (name, list) in new[] { ("weapons", t.weapons), ("steps", t.steps), ("falls", t.falls), ("abilities", t.abilities) })
            {
                Assert.AreEqual("", string.Join(" ", list.GroupBy(x => x.id).Where(g => g.Count() > 1).Select(g => g.Key)), name + ": listed twice");
                foreach (var x in list) Assert.IsTrue(Synth.TryParse(x.sound, out _), name + ": " + x.id + " asks for " + x.sound);
            }
        }

        // ---------------- The big moments ----------------

        string Moment(HouseRuleEvent e, bool everywhere)
        {
            e.Tick = s.Tick; e.At = Place;
            s.HouseRules.Events.Add(e);
            return Ids(Hear().Where(x => x.Global == everywhere));
        }

        // All of these passed in silence (24 Dec). What the news tells both sides is heard by both, the rival's from farther off.
        [TestCase(HouseRuleEventKind.Stampede, "world.stampede", 0.6f)]
        [TestCase(HouseRuleEventKind.RelicHome, "relic.home", 0.6f)]
        [TestCase(HouseRuleEventKind.GalleryOpen, "world.iceCrack", 0.6f)]
        [TestCase(HouseRuleEventKind.InJail, "hero.jailed", 0f)] // our Jail or our hero in theirs: our business either way
        [TestCase(HouseRuleEventKind.PrisonBreak, "hero.jailBreak", 0f)]
        public void WhatTheNewsTellsBothSidesIsHeardByBoth(HouseRuleEventKind kind, string want, float theirs)
        {
            Start(); // a gain of 0 is full
            foreach (int player in new[] { 0, 1 })
            {
                s.HouseRules.Events.Add(new HouseRuleEvent { Kind = kind, Player = player, At = Place });
                var heard = Hear().Single();
                Assert.AreEqual((want, true, player == 0 ? 0f : theirs), (Synth.Id(heard.Sound), heard.Global, heard.Gain));
            }
            Assert.AreEqual("", Ids(Hear()), "once");
        }

        [TestCase(HouseRuleEventKind.Revived, "unit.marches")]
        [TestCase(HouseRuleEventKind.Converted, "unit.turns")]
        [TestCase(HouseRuleEventKind.ItemFired, "hero.item")]
        [TestCase(HouseRuleEventKind.ScrapBlast, "weapon.dynamite")]
        [TestCase(HouseRuleEventKind.GalleryUp, "world.iceCrack")]
        public void TheSmallOnesAreHeardOnlyWhereTheyHappen(HouseRuleEventKind kind, string want)
        {
            Start();
            foreach (int player in new[] { 0, 1 })
            {
                Assert.AreEqual(want, Moment(new HouseRuleEvent { Kind = kind, Player = player }, false));
                Assert.AreEqual("", Moment(new HouseRuleEvent { Kind = kind, Player = player }, true), "not from everywhere");
            }
        }

        [Test]
        public void ARelicIsHeardEverywhereWhenItIsOursAndABargainOnlyWhenItIs()
        {
            Start();
            Assert.AreEqual("relic.taken", Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.RelicTaken, Player = 0 }, true));
            Assert.AreEqual("relic.taken", Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.RelicTaken, Player = 1 }, false));
            Assert.AreEqual("bargain.offered", Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.BargainOffered, Player = 0 }, true));
            Assert.AreEqual("bargain.due", Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.BargainDue, Player = 0 }, true));
            s.HouseRules.Events.Add(new HouseRuleEvent { Kind = HouseRuleEventKind.BargainOffered, Player = 1 });
            s.HouseRules.Events.Add(new HouseRuleEvent { Kind = HouseRuleEventKind.BargainDue, Player = 1 });
            Assert.AreEqual("", Ids(Hear()), "the rival's bargains are not told");
        }

        // Deep Freeze cracks, Thunderhead thunders, Curses and Cures hisses, Summons turns them: each strike by its own play style.
        [Test]
        public void EveryPlayStylesStrikeHasItsOwnSound()
        {
            Start();
            var heard = new HashSet<string>();
            int strikes = 0;
            var builds = BuildBoard.Rules(d).builds;
            for (int b = 0; b < builds.Count; b++)
                for (int side = -1; side < 4; side++)
                {
                    s.HouseRules.BoardPick[0] = b;
                    s.HouseRules.BoardTown[0] = side == 0 || side == 1 ? side : -1;
                    s.HouseRules.BoardBoom[0] = side >= 2 ? side - 2 : -1;
                    var strike = BuildBoard.Striker(s, d, 0);
                    if (strike == null) continue;
                    string sound = Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.BoardStrike, Player = 0 }, true);
                    Assert.AreNotEqual("ability.cast", sound, strike.name + " has only the plain tone");
                    if (heard.Add(sound)) strikes++;
                }
            Assert.AreEqual(4, strikes, string.Join(" ", heard));
        }

        // 649 fallen soldiers marched again in one match: a sound each would never stop.
        [Test]
        public void ManyAtOnceStillSoundLikeOne()
        {
            Start();
            var dir = new SoundDirector(t, Enumerable.Repeat(0.7f, Synth.Count).ToArray(), Enumerable.Repeat(0.8f, Synth.Count).ToArray(), 0f);
            var here = new ListenerPose { Focus = WorldSpace.FromMilli(Place), Height = 24f, Right = new Vector3(1f, 0f, 0f) };
            foreach (var (kind, most) in new[] { (HouseRuleEventKind.Revived, 6), (HouseRuleEventKind.Converted, 24), (HouseRuleEventKind.ItemFired, 24) })
            {
                int started = 0;
                for (int i = 0; i < 600; i++) // a minute, one each tick
                {
                    s.HouseRules.Events.Add(new HouseRuleEvent { Kind = kind, Player = 0, At = Place });
                    foreach (var e in Hear()) if (dir.Plan(e, 1000.0 * (int)kind + i * 0.1, here, i, out _)) started++;
                }
                Assert.That(started, Is.InRange(2, most), kind + " in a minute");
            }
        }

        // ---------------- Hero powers ----------------

        // The Outlaw's Dust Devil and the Wrangler's Stampede shared one sound, the doctor's Bad Medicine had only the plain tone (24 Dec).
        [Test]
        public void TheThreeBorrowedHeroPowersHaveTheirOwnSound()
        {
            Start();
            foreach (var (hero, want) in new[] { ("outlaw", "ability.whirl"), ("wrangler", "world.stampede"), ("sawbones", "ability.fumes"), ("sapper", "weapon.dynamite"), ("preacher", "ability.hymn") })
            {
                s.Heroes[0].Def = d.heroes.FindIndex(h => h.id == hero);
                Assert.AreEqual(want, Moment(new HouseRuleEvent { Kind = HouseRuleEventKind.HeroArea, Player = 0, Hero = 0 }, false), hero);
            }
        }

        // ---------------- The purse, choices and the weather ----------------

        // Coins, the till, the finished item and the power chord rang 15 to 20 times a minute for what the town does by itself.
        [Test]
        public void ThePurseRingsForTheirOwnersOrdersAndForBigSums()
        {
            Start();
            var me = s.Players[0];
            var shop = s.Shop;
            me.Gold += 100000;
            Assert.AreEqual("", Ids(Hear()), "100 gold is a hero's purse coming home");
            me.Gold += 200000;
            Assert.AreEqual("econ.coins", Ids(Hear()), "200 gold is a tower down");

            shop.Add(new ShopEvent { Kind = ShopEventKind.Queued, Player = 0, Item = 3, Auto = true });
            me.Gold -= 90000;
            Assert.AreEqual("", Ids(Hear()), "the town buys the next item by itself");
            shop.Add(new ShopEvent { Kind = ShopEventKind.Finished, Player = 0, Item = 3 });
            shop.Add(new ShopEvent { Kind = ShopEventKind.Bought, Player = 0, Item = 3 });
            shop.Add(new ShopEvent { Kind = ShopEventKind.Delivered, Player = 0, Count = 1 });
            Assert.AreEqual("", Ids(Hear()), "and hands it over by itself");

            ev.Ordered = true;
            me.Gold -= 90000;
            Assert.AreEqual("econ.buy", Ids(Hear()), "a building the player places");
            shop.Add(new ShopEvent { Kind = ShopEventKind.Queued, Player = 0, Item = 3, Auto = true });
            me.Gold -= 90000;
            Assert.AreEqual("", Ids(Hear()), "a hero is sent off while the town buys");
            shop.Add(new ShopEvent { Kind = ShopEventKind.Queued, Player = 0, Item = 5 });
            me.Gold -= 90000;
            Assert.AreEqual("econ.buy", Ids(Hear()), "an item picked by hand");
            ev.Ordered = false;
            shop.Add(new ShopEvent { Kind = ShopEventKind.Finished, Player = 0, Item = 3 });
            Assert.AreEqual("", Ids(Hear()));
            shop.Add(new ShopEvent { Kind = ShopEventKind.Finished, Player = 0, Item = 5 });
            Assert.AreEqual("econ.crafted", Ids(Hear()), "the one the player asked for is ready");
            shop.Add(new ShopEvent { Kind = ShopEventKind.Finished, Player = 0, Item = 5 });
            Assert.AreEqual("", Ids(Hear()), "once");
        }

        [Test]
        public void AWaitingChoiceGivesOneToneOnce()
        {
            Start();
            string Wait(int ticks) { var l = new List<AudioEvent>(); for (int i = 0; i < ticks; i++) { s.Tick++; l.AddRange(Hear()); } return Ids(l.Where(e => Synth.BusOf(e.Sound) == Bus.Ui)); }
            Assert.AreEqual("", Wait(600), "nothing asks at the start");
            int house = DefIndex.Building(d, "house");
            for (int i = 0; i < BuildBoard.Rules(d).setupBuildings; i++) s.Buildings.Add(new Building { Id = s.NextEntityId++, Owner = 0, Def = house, Complete = true, Hp = d.buildings[house].hp });
            Assert.AreEqual(BoardChoice.Build, BuildBoard.Due(s, d, 0));
            Assert.AreEqual("ui.choice", Wait(600), "the play style");
            s.HouseRules.BoardPick[0] = 0;
            Assert.AreEqual("", Wait(600), "picked");
            s.Tech.Players[0].HallTier = 2;
            Assert.AreEqual(BoardChoice.Town, BuildBoard.Open(s, d, 0));
            Assert.AreEqual("", Wait(10), "the hall's own bells ring first");
            Assert.AreEqual("ui.choice", Wait(600), "the first pair");
        }
    }
}
