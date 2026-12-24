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
    }
}
