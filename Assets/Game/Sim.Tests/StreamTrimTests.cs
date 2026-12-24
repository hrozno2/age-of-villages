using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The owner's decisions on the old game's leftovers (23 December), in the core game only: no town plan, no team calls,
    /// no storm answers, factions only for looks; the Generator back for the electric buildings alone; the Farm and the
    /// Windmill back.
    /// </summary>
    public class StreamTrimTests
    {
        static Match New(bool core = true, string weather = null, string[] factions = null, bool openCalls = false, int seed = 1)
        {
            var d = TestWorld.LoadDefs();
            if (factions != null) d.factions = JsonUtility.FromJson<FactionRules>(File.ReadAllText("Assets/Game/Data/Resources/factions.json"));
            return new Match(new MatchSetup
            {
                Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = core ? "stream" : null,
                Weather = weather, Factions = factions, OpenCalls = openCalls,
            }, d);
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } }

        // Places the building at the first tile round the hall that takes it (from ring `from` outwards), and finishes it.
        static Building Put(Match m, int player, string id, int from = 4)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = from; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = m.State.Buildings.Last(o => o.Owner == player && o.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static int Soldiers(Match m, int player) { return m.State.Units.Count(u => u.Owner == player && !u.IsHero); }

        // ---- The Generator: only the electric buildings ----

        [Test]
        public void AnUnpoweredTeslaWorkshopSendsNothingAndAPoweredOneDoes()
        {
            var m = New();
            Rich(m);
            var house = Put(m, 0, "house");
            var tesla = Put(m, 0, "teslaworkshop");
            Run(m, 400);
            Assert.IsTrue(tesla.Complete);
            Assert.IsTrue(house.Powered, "everything else needs no power");
            Assert.IsFalse(tesla.Powered);
            Assert.IsFalse(Stream.Works(m.Defs, tesla));
            Assert.AreEqual(PowerSystem.Lack.NoGenerator, PowerSystem.Why(m.State, m.Defs, tesla));
            Assert.AreEqual(0, Soldiers(m, 0), "no power, no soldiers");
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" }) Put(m, 0, id);
            Run(m, 300);
            if (m.State.Players[0].Population >= m.State.Players[0].PopulationCap) m.State.Players[0].Population = m.State.Players[0].PopulationCap - 1; // nothing more urgent than the power
            var step = StreamStep.For(m.State, m.Defs, 0);
            Assert.AreEqual(StepKind.Build, step.Kind, step.Text);
            Assert.AreEqual(DefIndex.Building(m.Defs, "generator"), step.Subject, "the next step is a Generator: " + step.Text);
            StringAssert.Contains("no power", step.Text);

            m.State.Players[0].Population = 60; // hands for the Generator too
            var gen = Put(m, 0, "generator");
            Run(m, 600);
            Assert.IsTrue(PowerSystem.IsRunning(m.State, m.Defs, gen), "staffed and burning wood");
            Assert.IsTrue(tesla.Powered);
            Assert.AreEqual(PowerSystem.Lack.None, PowerSystem.Why(m.State, m.Defs, tesla));
            Assert.Greater(Soldiers(m, 0), 0, "powered, it sends its sparkers");
        }

        [Test]
        public void TheMagicWorkshopAndTheSkyDockNeedPowerToo()
        {
            var m = New();
            Rich(m);
            foreach (var id in new[] { "teslaworkshop", "conjurer", "skydock" })
                Assert.IsTrue(m.Defs.buildings[DefIndex.Building(m.Defs, id)].requiresPower, id);
            Assert.IsTrue(Stream.Offered(m.State, m.Defs, DefIndex.Building(m.Defs, "generator")), "the Generator is offered");
            foreach (var b in m.Defs.buildings)
                if (b.requiresPower) Assert.Contains(b.id, new[] { "teslaworkshop", "conjurer", "skydock" }.Concat(m.Defs.buildings.Where(x => !Stream.Offered(m.State, m.Defs, m.Defs.buildings.IndexOf(x))).Select(x => x.id)).ToList(), "only the three electric buildings of the core game need power");
            var magic = Put(m, 0, "conjurer");
            Run(m, 300);
            Assert.IsTrue(magic.Complete);
            Assert.AreEqual(0, StreamKinds.SchoolPercent(m.State, m.Defs, 0, "magic"), "an unpowered Magic Workshop gives nothing");
            Put(m, 0, "generator");
            Run(m, 600);
            Assert.IsTrue(magic.Powered);
            Assert.Greater(StreamKinds.SchoolPercent(m.State, m.Defs, 0, "magic"), 0, "a powered one does");
        }

        [Test]
        public void TheBotBuildsAGeneratorBeforeItsFirstElectricBuilding()
        {
            var m = New(seed: 3); var st = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, 3), new BotController(0, 3 + 7919) };
            var orders = new List<Command>();
            var seen = new HashSet<int>();
            bool powered = false;
            for (int t = 0; t < 14 * 600 && !powered && st.Winner == Winner.None; t++)
            {
                orders.Clear();
                foreach (var b in bots) b.Think(m, orders);
                foreach (var c in orders) m.Enqueue(c);
                m.Tick();
                foreach (var b in st.Buildings)
                {
                    if (!d.buildings[b.Def].requiresPower || !seen.Add(b.Id)) continue;
                    Assert.IsTrue(st.Buildings.Any(g => g.Owner == b.Owner && d.buildings[g.Def].powerRadius > 0), "player " + b.Owner + " placed " + d.buildings[b.Def].id + " with no Generator at tick " + st.Tick);
                }
                powered = st.Buildings.Any(b => d.buildings[b.Def].requiresPower && b.Powered && Stream.Works(d, b));
            }
            Assert.IsTrue(powered, "a bot's electric building runs within 14 minutes (seen " + seen.Count + ")");
        }

        // ---- The Farm and the Windmill ----

        [Test]
        public void AWindmillBoostsAFarmInTheCoreGame()
        {
            var m = New();
            Rich(m);
            int farmDef = DefIndex.Building(m.Defs, "farm"), millDef = DefIndex.Building(m.Defs, "windmill");
            Assert.IsTrue(Stream.Offered(m.State, m.Defs, farmDef) && Stream.Offered(m.State, m.Defs, millDef), "both are offered");
            var farm = Put(m, 0, "farm");
            Run(m, 300);
            Assert.IsTrue(farm.Complete);
            int before = Modifiers.Percent(m.State, m.Defs, farm, Stat.Output);
            long made = EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, farm);
            Assert.Greater(made, 0, "the farm makes food");
            var hall = m.State.Map.TownHalls[0];
            Assert.AreEqual(PlacementResult.NeedsField, Mills.CheckSite(m.State, m.Defs, 0, millDef, new TilePos(farm.Origin.X + 8, farm.Origin.Y + 8)), "a mill needs a field beside it");
            var mill = Put(m, 0, "windmill", 1);
            Run(m, 300);
            Assert.IsTrue(mill.Complete);
            Assert.AreEqual(farm.Id, Mills.FieldOf(m.State, m.Defs, mill).Id, "the mill belongs to the farm");
            Assert.Greater(Modifiers.Percent(m.State, m.Defs, farm, Stat.Output), before, "the mill boosts the farm");
            Assert.Greater(EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, farm), made);
        }

        [Test]
        public void TheNormalGameKeepsItsFarmsOffTheBadlands()
        {
            var m = New(core: false);
            Assert.IsTrue(m.Defs.gather.replaces.Contains("farm"), "the camps still replace the farm");
            Assert.AreEqual("Fertile", m.Defs.buildings[DefIndex.Building(m.Defs, "farm")].requiresTerrain);
            Assert.IsFalse(m.Defs.mills.fieldIds.Contains("farm"));
        }

        // ---- Cut in the core game ----

        [Test]
        public void TheTownPlanCountsNothingInTheCoreGame()
        {
            foreach (bool core in new[] { false, true })
            {
                var m = New(core);
                Rich(m);
                Put(m, 0, "sheriff"); Put(m, 0, "range"); Put(m, 0, "saloon");
                Run(m, 300);
                Assert.IsTrue(TownPlan.Active(m.State, m.Defs), "the plan's formations stay");
                Assert.AreEqual(!core, TownPlan.Counts(m.State, m.Defs));
                int sum = 0;
                foreach (var h in m.State.Heroes.Where(x => x.Owner == 0))
                    for (int k = 0; k < TownPlan.KindCount; k++) sum += TownPlan.HeroPercent(m.State, h, k);
                if (core) Assert.AreEqual(0, sum, "no likes, sets or sidequests in the core game");
                else Assert.Greater(sum, 0, "the normal game keeps its plan");
            }
        }

        [Test]
        public void ThereAreNoTeamCallsInTheCoreGame()
        {
            foreach (bool core in new[] { false, true })
            {
                var m = New(core, openCalls: true);
                Assert.AreEqual(!core, TeamCalls.Allowed(m.State, m.Defs, 0));
                m.Enqueue(new TeamCall { Player = 0, Call = TeamCallKind.BackOff });
                Run(m, 2);
                Assert.AreEqual(!core, TeamCalls.Running(m.State, 0, out _), core ? "a call does nothing" : "the normal game calls");
            }
        }

        [Test]
        public void ThereAreNoStormAnswersInTheCoreGame()
        {
            var thunder = New(true, "thunder");
            Assert.IsFalse(StormAnswers.RodUseful(thunder.State));
            Assert.IsFalse(FrontierSystem.Offered(thunder.State, thunder.Defs, FrontierSystem.RodDef(thunder.State, thunder.Defs)), "no Lightning Rod");
            var snow = New(true, "snow");
            Assert.IsFalse(FrontierSystem.Offered(snow.State, snow.Defs, FrontierSystem.BrazierDef(snow.State, snow.Defs)), "no Brazier");
            var ash = New(true, "ash");
            Assert.IsFalse(StormAnswers.BrigadeUseful(ash.State, ash.Defs), "no Bucket Brigade");
            Assert.AreEqual(BrigadeResult.Off, StormAnswers.CheckHire(ash.State, ash.Defs, 0));
            var normal = New(false, "thunder");
            Assert.IsTrue(StormAnswers.RodUseful(normal.State), "the normal game keeps them");
        }

        [Test]
        public void FactionsChangeNothingInTheCoreGame()
        {
            var picks = new[] { "compact", "dominion" };
            var normal = New(false, factions: picks);
            Assert.IsTrue(FactionSystem.Active(normal.State), "the normal game plays its factions");
            var m = New(true, factions: picks);
            Assert.IsFalse(FactionSystem.Active(m.State), "the core game: a name and a logo only");
            var r = JsonUtility.FromJson<FactionRules>(File.ReadAllText("Assets/Game/Data/Resources/factions.json"));
            foreach (var f in r.factions)
                if (f.unique != null) Assert.AreEqual(-1, DefIndex.Building(m.Defs, f.unique.id), "no " + f.unique.id);
            int house = DefIndex.Building(m.Defs, "house");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, house, out int wood, out int gold);
            Assert.AreEqual(m.Defs.buildings[house].costWood, wood);
            Assert.AreEqual(m.Defs.buildings[house].costGold, gold);
        }

        // ---- The owner's five cuts of 24 December ----

        [Test]
        public void HeroesTakeNoStanceAndNoFocusInTheCoreGame()
        {
            foreach (bool core in new[] { false, true })
            {
                var m = New(core);
                m.Enqueue(new SetHeroStance { Player = 0, Hero = 0, Stance = HeroStance.Bold });
                m.Enqueue(new SetHeroFocus { Player = 0, Hero = 0, Focus = HeroFocus.Guard });
                m.Tick();
                var h = Teams.At(m.State, 0, 0);
                Assert.AreEqual(core ? HeroStance.Steady : HeroStance.Bold, h.Stance);
                Assert.AreEqual(core ? HeroFocus.Push : HeroFocus.Guard, h.Focus);
            }
        }

        [Test]
        public void AnOlderSaveOfTheCoreGameLosesItsHeroOrders()
        {
            var d = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, d, houseRules: "stream");
            for (int i = 0; i < 50; i++) live.Step();
            live.Match.State.Heroes[0].Stance = HeroStance.Bold;
            live.Match.State.Heroes[0].Focus = HeroFocus.Guard;
            var today = TestWorld.LoadDefs();
            today.rules.heroRetreatPercent[1]++; // other defs than the save's: an older version
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            var h = Snapshot.Restore(save, today, new List<string>()).Match.State.Heroes[0];
            Assert.AreEqual(HeroStance.Steady, h.Stance);
            Assert.AreEqual(HeroFocus.Push, h.Focus);
        }

        [Test]
        public void EveryWeatherDoesOneThingInTheCoreGame()
        {
            var d = TestWorld.LoadDefs();
            Assert.IsEmpty(DefIndex.Validate(d));
            var ids = d.weather.weather.Where(w => w.onTicks > 0).Select(w => w.id).ToList();
            foreach (var id in ids)
            {
                var m = New(weather: id);
                var w = m.State.Weather;
                Assert.IsNotNull(w, id);
                Assert.AreEqual(w.says, WeatherSystem.Effects(w, m.Defs), id);
                Assert.IsFalse(w.says.Contains("%"), id);
                Assert.AreEqual(0, w.fighterHpPercent | w.buildingHpPercent | w.heroXpPercent, id);
                Assert.AreEqual(id, New(false, id).State.Weather.id);
                StringAssert.Contains(id == "twister" ? "tiles a second" : id == "thunder" ? "lightning" : "%", WeatherSystem.Effects(New(false, id).State.Weather, m.Defs), "the old game keeps its numbers");
            }
            d.houseRules.stream.weather[0].moveSpeedPercent = -5;
            Assert.IsTrue(DefIndex.Validate(d).Any(e => e.Contains("exactly one thing")), "a second effect is refused");
        }

        [Test]
        public void OnlyFogAndAshShortenSightInTheCoreGame()
        {
            var sight = JsonUtility.FromJson<SightDefs>(File.ReadAllText("Assets/Game/Data/Resources/sight.json"));
            foreach (var id in new[] { "fog", "ash", "dust", "rain" })
            {
                var m = New(weather: id);
                m.State.Tick = m.State.Weather.startTick + 1;
                Assert.AreEqual(100 + m.State.Weather.sightPercent, new Sight(sight, m.Defs).Percent(m.State), id);
                Assert.AreEqual(id == "fog" || id == "ash", m.State.Weather.sightPercent < 0, id);
            }
        }

        // Fog and ash: for both sides, a soldier, a hero, a hero's ability and a tower each leave alone what they pick on a clear day.
        [Test]
        public void InFogAndAshNobodyPicksATargetAsFarAway()
        {
            foreach (var id in new[] { null, "fog", "ash" })
                for (int side = 0; side < 2; side++)
                {
                    bool clear = id == null;
                    var m = New(weather: id);
                    var s = m.State;
                    s.Tick = clear ? 901 : s.Weather.startTick + 1;
                    Vec2i from = Geo.TileCenter(s.Map.Lanes[1].Waypoints[0]), to = Geo.TileCenter(s.Map.Lanes[1].Waypoints[1]); // the straight middle trail
                    long length = (long)System.Math.Sqrt(Geo.DistSq(from, to));
                    System.Func<long, Vec2i> along = far => new Vec2i((int)(from.X + (to.X - from.X) * (length / 2 + far) / length), (int)(from.Y + (to.Y - from.Y) * (length / 2 + far) / length));
                    s.Units.RemoveAll(u => !u.IsHero);
                    var soldier = Fielded(m, side, along(0));
                    var near = Fielded(m, 1 - side, along(2500));
                    m.Tick();
                    Assert.AreEqual(clear ? near.Id : 0, soldier.TargetEntityId, "a soldier, " + (id ?? "clear"));

                    s.Units.RemoveAll(u => !u.IsHero);
                    var h = s.Heroes.First(x => x.Owner == side);
                    h.Def = m.Defs.heroes.FindIndex(x => x.id == "marshal"); // range 4 tiles, and so has his ability
                    var hero = HeroSystem.HeroUnit(s, h);
                    hero.Pos = along(0);
                    var foe = Fielded(m, 1 - side, along(3800));
                    m.Tick();
                    Assert.AreEqual(clear ? foe.Id : 0, hero.TargetEntityId, "a hero, " + (id ?? "clear"));
                    Assert.AreEqual(clear, TeamSystem.Of(s, h).AbilityCooldown > 0, "its ability, " + (id ?? "clear"));

                    var tower = s.Buildings.First(b => b.Owner == side && m.Defs.buildings[b.Def].laneTier == 1);
                    Fielded(m, 1 - side, new Vec2i(tower.Origin.X * Geo.Tile - 5500, tower.Origin.Y * Geo.Tile));
                    Assert.AreEqual(clear, CombatSystem.TowerTarget(s, m.Defs, tower) >= 0, "a tower, " + (id ?? "clear"));
                }
        }

        static Unit Fielded(Match m, int owner, Vec2i at)
        {
            var u = new Unit { Id = 900000 + m.State.Units.Count, Owner = owner, Def = DefIndex.Unit(m.Defs, "deputy"), Pos = at, Hp = 500, MaxHp = 500, Damage = 1, CooldownTicks = 10, Lane = 1 };
            m.State.Units.Add(u);
            return u;
        }

        [Test]
        public void ASaveMadeInABlizzardLoads()
        {
            var live = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), weather: "snow", houseRules: "stream");
            while (!WeatherSystem.Active(live.Match.State)) live.Step();
            Assert.IsNotNull(Snapshot.Restore(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), new List<string>()));

            foreach (var b in live.Match.State.Buildings) b.Hp = b.Hp * 106 / 100; // the Blizzard before the cuts made buildings stronger
            var today = TestWorld.LoadDefs();
            today.rules.heroRetreatPercent[1]++; // other defs than the save's: an older version
            var s = Snapshot.Restore(SaveFile.Parse(SaveFile.From(live).Write()), today, new List<string>()).Match.State;
            Assert.AreEqual(live.Match.State.Tick, s.Tick);
            foreach (var b in s.Buildings) Assert.LessOrEqual(b.Hp, TownTech.MaxHp(s, today, b));
        }

        [Test]
        public void ThereAreNoFortifiedCampsAndNoEscortsInTheCoreGame()
        {
            foreach (bool core in new[] { false, true })
            {
                var m = New(core);
                Rich(m);
                m.State.Players[0].Population = 60;
                Put(m, 0, "sheriff");
                Run(m, 300);
                m.Enqueue(new SetHaulerEscort { Player = 0, On = true });
                Run(m, 2);
                Assert.AreEqual(!core, FortSystem.Side(m.State, 0).Escorts);
                Assert.AreEqual(core ? FortResult.Unavailable : FortResult.NotACamp, FortSystem.CheckFortify(m.State, m.Defs, 0, m.State.Buildings.First(b => b.Owner == 0).Id));
            }
        }
    }
}
