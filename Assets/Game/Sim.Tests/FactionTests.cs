using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    // Factions round: the four factions in the simulation (Resources/factions.json), what each changes, that a match
    // without one plays exactly as before, and (explicit) a bot-against-bot batch over every pairing on Badlands.
    public class FactionTests
    {
        const string FactionsPath = "Assets/Game/Data/Resources/factions.json";

        static FactionRules LoadRules() { return JsonUtility.FromJson<FactionRules>(File.ReadAllText(FactionsPath)); }

        static GameDefs Defs()
        {
            var d = TestWorld.LoadDefs();
            d.factions = LoadRules();
            return d;
        }

        static Match NewMatch(string f0, string f1, MapLayout layout = MapLayout.Badlands, int seed = 1, GameDefs defs = null)
        {
            defs = defs ?? Defs();
            return new Match(new MatchSetup
            {
                Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = layout == MapLayout.Badlands ? 5 : 1,
                Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Factions = new[] { f0, f1 },
            }, defs);
        }

        static int Building(Match m, string id) { return DefIndex.Building(m.Defs, id); }

        // A building of the player's, complete, at the first free spot in its zone (bypassing cost and the builder).
        static Building Put(Match m, int player, string id)
        {
            int def = Building(m, id);
            var b = m.Defs.buildings[def];
            var s = m.State;
            for (int y = 0; y < s.Map.Height - b.height; y++)
                for (int x = 0; x < s.Map.Width - b.width; x++)
                {
                    bool free = true;
                    for (int dy = 0; dy < b.height && free; dy++)
                        for (int dx = 0; dx < b.width && free; dx++)
                            free = s.Occupancy.BuildingAt(new TilePos(x + dx, y + dy)) == 0 && Placement.InZone(s, m.Defs, player, new TilePos(x + dx, y + dy));
                    if (free) return TestWorld.CompleteBuilding(m, player, id, x, y);
                }
            throw new System.InvalidOperationException("no room for " + id);
        }

        [Test]
        public void TheFactionsFileHoldsTogether()
        {
            var d = TestWorld.LoadDefs();
            var r = LoadRules();
            var errors = FactionDefs.Validate(r, d);
            Assert.IsEmpty(errors, string.Join("; ", errors));
            Assert.AreEqual(4, r.factions.Count);
            foreach (var id in new[] { "compact", "saints", "kin", "dominion" }) Assert.GreaterOrEqual(FactionDefs.Index(r, id), 0, id);
        }

        [Test]
        public void AMatchWithoutFactionsPlaysExactlyAsBefore()
        {
            // The same bot match with no faction rules at all, with the rules loaded but nobody picking, and with an
            // all-empty pick: every checksum along the way agrees, and no building is added to the defs.
            ulong[] Run(GameDefs d, string[] factions)
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 3), Seed = 3, TeamSize = 5,
                    Comps = new[] { TeamComps.Classic, TeamComps.Classic }, Factions = factions }, d);
                var bots = new[] { new BotController(0, 3), new BotController(1, 4) };
                var buffer = new List<Command>();
                var sums = new List<ulong>();
                for (int t = 0; t < 3000; t++)
                {
                    if (m.State.Tick % 10 == 0) foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                    if (t % 500 == 499) sums.Add(m.Checksum());
                }
                return sums.ToArray();
            }
            var plain = TestWorld.LoadDefs();
            var a = Run(plain, null);
            var withRules = Defs();
            var b2 = Run(withRules, null);
            var c2 = Run(Defs(), new string[] { null, null });
            CollectionAssert.AreEqual(a, b2);
            CollectionAssert.AreEqual(a, c2);
            foreach (var f in withRules.factions.factions) Assert.Less(DefIndex.Building(withRules, f.unique.id), 0, "no faction building added");
        }

        [Test]
        public void BuildingCostsFollowTheFaction()
        {
            var m = NewMatch("compact", "dominion");
            int house = Building(m, "house"), watch = Building(m, "watchtower");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, house, out int w0, out _);
            FactionSystem.BuildingCost(m.State, m.Defs, 1, watch, out int w1, out int g1);
            Assert.AreEqual(m.Defs.buildings[house].costWood * 70 / 100, w0, "Compact houses 30% cheaper");
            Assert.AreEqual(m.Defs.buildings[watch].costWood * 115 / 100, w1, "Dominion builds dearer");
            Assert.AreEqual(m.Defs.buildings[watch].costGold * 115 / 100, g1);

            // Placing asks the faction's price, no more.
            TestWorld.Give(m, 0, 500, 500, 500);
            var spot = FreeSpot(m, 0, house);
            TestWorld.Give(m, 0, 500, w0, 500);
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, house, spot));
            TestWorld.Give(m, 0, 500, w0 - 1, 500);
            Assert.AreEqual(PlacementResult.CannotAfford, Placement.Validate(m.State, m.Defs, 0, house, spot));
        }

        static TilePos FreeSpot(Match m, int player, int def)
        {
            var s = m.State;
            for (int y = 0; y < s.Map.Height; y++)
                for (int x = 0; x < s.Map.Width; x++)
                    if (Placement.Validate(s, m.Defs, player, def, new TilePos(x, y)) == PlacementResult.Ok) return new TilePos(x, y);
            throw new System.InvalidOperationException("nowhere to place");
        }

        [Test]
        public void ACompactHouseGoesUpFaster()
        {
            var m = NewMatch("compact", null);
            int house = Building(m, "house");
            TestWorld.Give(m, 0, 500, 500, 500);
            TestWorld.Give(m, 1, 500, 500, 500);
            var s0 = FreeSpot(m, 0, house);
            var s1 = FreeSpot(m, 1, house);
            m.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = s0 });
            m.Enqueue(new PlaceBuilding { Player = 1, Def = house, Origin = s1 });
            m.Tick();
            Building b0 = null, b1 = null;
            foreach (var b in m.State.Buildings) if (b.Def == house) { if (b.Owner == 0) b0 = b; else b1 = b; }
            Assert.Greater(b0.BuildProgress, b1.BuildProgress + 20);
            Assert.Greater(b0.Hp, 1);
        }

        [Test]
        public void HealthAndTowerDamageFollowTheFaction()
        {
            var m = NewMatch("kin", "dominion");
            var kinHouse = Put(m, 0, "house");
            var domHouse = Put(m, 1, "house");
            int hp = m.Defs.buildings[kinHouse.Def].hp;
            Assert.AreEqual(hp * 80 / 100, TownTech.MaxHp(m.State, m.Defs, kinHouse));
            Assert.AreEqual(hp * 140 / 100, TownTech.MaxHp(m.State, m.Defs, domHouse));
            // The hall and the lane towers keep their health; Dominion towers hit harder.
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (def.laneTier > 0) Assert.AreEqual(def.hp, TownTech.MaxHp(m.State, m.Defs, b), def.id);
            }
            var tower = Put(m, 1, "watchtower");
            var creep = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(tower.Origin.X + 1, tower.Origin.Y));
            m.State.Faction.Of[1] = -1;
            int plain = TownTech.TowerDamage(m.State, m.Defs, tower, creep);
            m.State.Faction.Of[1] = FactionDefs.Index(m.Defs.factions, "dominion");
            int with = TownTech.TowerDamage(m.State, m.Defs, tower, creep);
            Assert.Greater(with, plain, "Dominion towers hit harder");
            // A Boiler House beside it adds 30% more.
            Put(m, 1, "boilerhouse");
            Assert.Greater(TownTech.TowerDamage(m.State, m.Defs, tower, creep), with);
        }

        [Test]
        public void WaveUnitsFollowTheFaction()
        {
            var m = NewMatch("kin", "dominion");
            var rider = TestWorld.SpawnUnit(m, 0, "rider", new TilePos(10, 10));
            var gun = TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(12, 10));
            var plainRider = m.Defs.units[rider.Def];
            Assert.AreEqual(plainRider.speed * 122 / 100, UnitStats.Of(m.State, m.Defs, rider).speed, "Kin: +12% all, +10% riders");
            Assert.AreEqual(m.Defs.units[gun.Def].speed * 90 / 100, UnitStats.Of(m.State, m.Defs, gun).speed);
            // The same def object comes back each call (no allocation per lookup).
            Assert.AreSame(UnitStats.Of(m.State, m.Defs, rider), UnitStats.Of(m.State, m.Defs, rider));
            int cost = m.Defs.units[gun.Def].costGold * 1000;
            Assert.AreEqual(cost * 110 / 100, FactionSystem.UnitCost(m.State, m.Defs, 1, gun.Def, cost));
            var u = new Unit { Owner = 1, Def = gun.Def, Hp = 100, MaxHp = 100, PlainMaxHp = 100, Damage = 10, PlainDamage = 10 };
            FactionSystem.Spawned(m.State, m.Defs, u);
            Assert.AreEqual(125, u.MaxHp);
            Assert.AreEqual(125, u.Hp);
        }

        [Test]
        public void AnotherFactionsOwnBuildingCannotBePlaced()
        {
            var m = NewMatch("compact", "saints");
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            int reliquary = Building(m, "reliquary"), courthouse = Building(m, "courthouse");
            Assert.GreaterOrEqual(reliquary, 0);
            Assert.AreEqual(PlacementResult.UnknownBuilding, Placement.Validate(m.State, m.Defs, 0, reliquary, new TilePos(0, 0)));
            FreeSpot(m, 0, courthouse); // throws when it cannot be placed anywhere
            Assert.IsFalse(FactionSystem.Offered(m.State, m.Defs, 0, reliquary));
            Assert.IsTrue(FactionSystem.Offered(m.State, m.Defs, 1, reliquary));
        }

        [Test]
        public void SaintsScrapWhatFallsNearTheirTown()
        {
            var m = NewMatch("saints", null);
            TestWorld.NoHeroes(m);
            var hall = Defence.HallCentre(m.State, m.Defs, 0);
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(hall.X / Geo.Tile + 3, hall.Y / Geo.Tile + 3));
            int gold = m.State.Players[0].Gold;
            enemy.Hp = 0;
            m.Tick();
            Assert.GreaterOrEqual(m.State.Players[0].Gold - gold, 3000 - 600, "3 gold of scrap (less any upkeep this tick)");
            Assert.AreEqual(3, m.State.Faction.Scrap[0]);
        }

        [Test]
        public void TheCourthousePaysForEnemyHeroes()
        {
            var m = NewMatch("compact", null);
            Put(m, 0, "courthouse");
            var enemyHero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 1, 0));
            var ours = Teams.At(m.State, 0, 0);
            int purse = ours.Purse;
            int gold = m.State.Players[0].Gold;
            HeroRewards.UnitDied(m.State, m.Defs, enemyHero);
            Assert.AreEqual(60 * 1000, m.State.Players[0].Gold - gold);
            Assert.AreEqual(40 * 1000, ours.Purse - purse);
            // Posse Law: a Compact hero is back 20% sooner.
            var ourHero = HeroSystem.HeroUnit(m.State, ours);
            HeroRewards.UnitDied(m.State, m.Defs, ourHero);
            Assert.AreEqual(HeroSystem.RespawnTicksFor(m.Defs, ours.Level) * 80 / 100, ours.RespawnTicks);
        }

        [Test]
        public void TheReliquaryChargesAbilities()
        {
            var m = NewMatch("saints", "saints");
            Put(m, 0, "reliquary");
            m.State.Team.Heroes[0].AbilityCooldown = 1000;
            int other = Teams.First(m.State, 1);
            m.State.Team.Heroes[other].AbilityCooldown = 1000;
            for (int i = 0; i < 100; i++) FactionSystem.Step(m.State, m.Defs);
            Assert.AreEqual(1000 - 30, m.State.Team.Heroes[0].AbilityCooldown, "30% faster away from it: 30 extra ticks in 100");
            Assert.AreEqual(1000, m.State.Team.Heroes[other].AbilityCooldown, "no Reliquary, no charge");
        }

        [Test]
        public void AWaystationSpeedsAHeroRidingPast()
        {
            var m = NewMatch("kin", null);
            var h = Teams.At(m.State, 0, 0);
            var u = HeroSystem.HeroUnit(m.State, h);
            int before = UnitStats.Of(m.State, m.Defs, u).speed;
            var w = Put(m, 0, "waystation");
            u.Pos = Geo.TileCenter(new TilePos(w.Origin.X - 1, w.Origin.Y));
            FactionSystem.Step(m.State, m.Defs);
            Assert.AreEqual(300, m.State.Faction.Haste[h.Index]);
            Assert.AreEqual(before * 125 / 100, UnitStats.Of(m.State, m.Defs, u).speed);
        }

        [Test]
        public void FavouredHeroesLearnFaster()
        {
            var m = NewMatch("compact", null, MapLayout.Badlands);
            var r = m.Defs.factions.factions[FactionDefs.Index(m.Defs.factions, "compact")];
            HeroState fav = null, plain = null;
            foreach (var h in m.State.Heroes)
            {
                if (h.Owner != 0) continue;
                if (r.favoured.Contains(m.Defs.heroes[h.Def].id)) fav = h; else plain = h;
            }
            Assert.IsNotNull(fav, "the classic five field the Marshal and the Preacher");
            Assert.AreEqual(115, FactionSystem.Xp(m.State, m.Defs, fav, 100));
            Assert.AreEqual(100, FactionSystem.Xp(m.State, m.Defs, plain, 100));
        }

        [Test]
        public void AFactionMatchSavesAndLoadsExactly()
        {
            var d = Defs();
            var live = new MatchSession(MapLayout.Badlands, 5, 5, 0, d, new[] { TeamComps.Classic, TeamComps.Classic }, factions: new[] { "kin", "dominion" });
            live.BotPlaysHuman = true;
            for (int i = 0; i < 2500; i++) live.Step();
            var text = SaveFile.From(live).Write();
            var parsed = SaveFile.Parse(text);
            CollectionAssert.AreEqual(new[] { "kin", "dominion" }, parsed.Factions);
            var loaded = SaveFile.Load(parsed, Defs(), null, out var error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            for (int i = 0; i < 300; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }

        [Test]
        public void EachBotPutsDownItsFactionsBuilding()
        {
            foreach (var pair in new[] { new[] { "compact", "saints" }, new[] { "kin", "dominion" } })
            {
                var m = NewMatch(pair[0], pair[1], MapLayout.Splitwater, 2); // the Badlands are laid out for the core game since 25 December
                var bots = new[] { new BotController(0, 2), new BotController(1, 3) };
                var buffer = new List<Command>();
                for (int t = 0; t < 9000 && m.State.Winner == Winner.None; t++)
                {
                    if (m.State.Tick % 10 == 0) foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                    m.Tick();
                }
                for (int p = 0; p < 2; p++)
                {
                    var f = FactionSystem.Def(m.State, m.Defs, p);
                    Assert.Greater(FactionSystem.CountUnique(m.State, m.Defs, p, f, true), 0, f.id + " bot built its " + f.unique.name);
                }
            }
        }

        // ---------------- The batch ----------------

        static readonly string[] Ids = { "compact", "saints", "kin", "dominion" };
        static readonly string[] Comps = { "hardriders", "powdergang", "revival" };
        static readonly int Seeds = int.TryParse(System.Environment.GetEnvironmentVariable("FACTION_SEEDS"), out var n) && n > 0 ? n : 12;

        /// <summary>One Badlands bot match: winner and minutes. Both sides field the same comp (cycled by seed).</summary>
        public static Winner Play(string f0, string f1, int seed, out int minutes)
        {
            var d = Defs();
            string comp = Comps[seed % Comps.Length];
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5,
                Comps = new[] { comp, comp }, Factions = new[] { f0, f1 } }, d);
            var bots = new[] { new BotController(0, seed), new BotController(1, seed + 1) };
            var buffer = new List<Command>();
            int sundown = d.lane.sundownTicks;
            while (m.State.Winner == Winner.None && m.State.Tick <= sundown + 10)
            {
                if (m.State.Tick % 10 == 0) foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
            }
            minutes = m.State.Tick / 600;
            return m.State.Winner;
        }

        [Test, Explicit("long: run with --filter FactionBatch")]
        public void FactionBatch()
        {
            // Every pairing of two different factions (and each against no faction), Seeds seeds each; the row faction
            // takes seat 0 on odd seeds and seat 1 on even ones, so seat bias cancels out.
            var rows = new List<string>(Ids) { null };
            var sb = new StringBuilder("\nrow faction vs column faction on Badlands: row wins/games (mean minutes)\n");
            sb.Append("".PadRight(10));
            foreach (var c in rows) sb.Append((c ?? "none").PadRight(16));
            sb.Append('\n');
            var totals = new int[Ids.Length, 2];
            for (int i = 0; i < Ids.Length; i++)
            {
                sb.Append(Ids[i].PadRight(10));
                for (int j = 0; j < rows.Count; j++)
                {
                    if (j <= i && j < Ids.Length) { sb.Append((j == i ? "-" : "").PadRight(16)); continue; }
                    var wins = new int[Seeds + 1];
                    var mins = new int[Seeds + 1];
                    string a = Ids[i], b = rows[j];
                    System.Threading.Tasks.Parallel.For(1, Seeds + 1, seed =>
                    {
                        bool first = seed % 2 == 1;
                        var w = first ? Play(a, b, seed, out mins[seed]) : Play(b, a, seed, out mins[seed]);
                        wins[seed] = w == (first ? Winner.Player0 : Winner.Player1) ? 1 : w == Winner.Draw || w == Winner.None ? 0 : -1;
                    });
                    int won = 0, games = 0, minutes = 0;
                    for (int seed = 1; seed <= Seeds; seed++) { games++; if (wins[seed] > 0) won++; minutes += mins[seed]; }
                    sb.Append((won + "/" + games + " (" + minutes / games + "m)").PadRight(16));
                    totals[i, 0] += won; totals[i, 1] += games;
                    if (j < Ids.Length) { totals[j, 0] += games - won; totals[j, 1] += games; }
                }
                sb.Append('\n');
            }
            sb.Append("overall (all games incl. vs none): ");
            for (int i = 0; i < Ids.Length; i++) sb.Append(Ids[i] + " " + totals[i, 0] + "/" + totals[i, 1] + "  ");
            sb.Append('\n');
            TestContext.Out.Write(sb.ToString());
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "faction-batch.txt"), sb.ToString());
        }
    }
}
