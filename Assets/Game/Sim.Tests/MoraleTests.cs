using System;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Personalities, morale and chat (spec section 10), the rules a player would notice.
    public class MoraleTests
    {
        const int Preacher = 1;

        static Match Badlands(int seed = 3) { return TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, seed); }

        // Loop-shop round: a town whose shop does not craft along the paths, so its heroes have to ask.
        static Match Unserved()
        {
            var m = Badlands();
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            // The Preacher on its first path, which starts with an item the town can craft at once.
            m.Enqueue(new SetBuildPath { Player = 0, Hero = Preacher, Path = 0 });
            return m;
        }

        static ChatEntry? Last(Match m, int player, int slot, ChatEvent e)
        {
            var chat = m.State.Morale.Chat;
            for (int i = chat.Count - 1; i >= 0; i--)
                if (chat[i].Player == player && chat[i].Hero == slot && chat[i].Event == e) return chat[i];
            return null;
        }

        [Test]
        public void EachBadlandsTeamHasFiveTemperamentsAndTheOldLayoutsNone()
        {
            var m = Badlands();
            Assert.IsTrue(MoraleSystem.Active(m.State));
            for (int p = 0; p < 2; p++)
            {
                var seen = new bool[5];
                for (int slot = 0; slot < 5; slot++) seen[MoraleSystem.Of(m.State, Teams.At(m.State, p, slot)).Personality] = true;
                CollectionAssert.DoesNotContain(seen, false, "player " + p);
            }
            Assert.IsFalse(MoraleSystem.Active(TestWorld.NewMatch(1, MapLayout.ThreeLanes, 1).State));
            Assert.IsFalse(MoraleSystem.Active(TestWorld.NewMatch(1, MapLayout.OneLane, 1).State));
        }

        [Test]
        public void AHeroAsksForTheItemItCanPayForAndThanksTheTownWhenItGetsIt()
        {
            var m = Unserved();
            var h = Teams.At(m.State, 0, Preacher);
            h.Purse = 1000 * 1000; // direct test write: a full purse
            for (int i = 0; i < 400 && Last(m, 0, Preacher, ChatEvent.AskItem) == null; i++) m.Tick();
            var ask = Last(m, 0, Preacher, ChatEvent.AskItem);
            Assert.IsNotNull(ask, "the Preacher asks for its next item");
            int want = ShopSystem.NextWanted(m.State, m.Defs, h, false);
            Assert.AreEqual(want, ask.Value.Item);
            StringAssert.Contains(m.Defs.shop.items[want].name, ScriptedChatVoice.Instance.Text(m.State, m.Defs, ask.Value), "the line names the item");

            int before = MoraleSystem.Of(m.State, h).Morale;
            h.Items.Add(want); // direct test write: the hero now owns it
            for (int i = 0; i < 60 && Last(m, 0, Preacher, ChatEvent.Thanks) == null; i++) m.Tick();
            Assert.IsNotNull(Last(m, 0, Preacher, ChatEvent.Thanks), "it notices and says thanks");
            Assert.Greater(MoraleSystem.Of(m.State, h).Morale, before);
            Assert.AreEqual(1, MoraleSystem.Of(m.State, h).Met);
        }

        [Test]
        public void AnIgnoredAskTurnsIntoAComplaintAndCostsMorale()
        {
            var m = Unserved();
            var h = Teams.At(m.State, 0, Preacher);
            h.Purse = 1000 * 1000;
            var mh = MoraleSystem.Of(m.State, h);
            for (int i = 0; i < 400 && mh.Ask == AskKind.None; i++) m.Tick();
            Assert.AreEqual(AskKind.Item, mh.Ask);
            int before = mh.Morale;
            for (int i = 0; i < m.Defs.morale.askPatienceTicks * 3 && mh.Ignored == 0; i++) m.Tick();
            Assert.AreEqual(1, mh.Ignored, "it complains once its patience runs out");
            Assert.IsNotNull(Last(m, 0, Preacher, ChatEvent.Complain));
            Assert.Less(mh.Morale, before + 1);
        }

        // QA 2 C1: an ask nobody answers is made at most askRepeatLimit times in a row.
        [Test]
        public void AHeroMakesTheSameRequestOnlyAFewTimes()
        {
            var m = Unserved();
            var h = Teams.At(m.State, 0, Preacher);
            int limit = m.Defs.morale.askRepeatLimit;
            Assert.Greater(limit, 0);
            var r = m.Defs.morale;
            int cycle = r.askPatienceTicks * 2 + r.askCooldownTicks + r.askCheckTicks * 2;
            int asks = 0, item = -1;
            for (int i = 0; i < cycle * (limit + 2); i++)
            {
                h.Purse = 1000 * 1000; // direct test write: a full purse, and nothing crafted
                int before = m.State.Morale.Chat.Count;
                m.Tick();
                for (int k = before; k < m.State.Morale.Chat.Count; k++)
                {
                    var c = m.State.Morale.Chat[k];
                    if (c.Player != 0 || c.Hero != Preacher || c.Event != ChatEvent.AskItem) continue;
                    if (item < 0) item = c.Item;
                    if (c.Item == item) asks++;
                }
            }
            Assert.GreaterOrEqual(item, 0, "it asked");
            Assert.AreEqual(limit, asks, "the same request, at most askRepeatLimit times");
        }

        [Test]
        public void ADeathCostsTheSideMoraleAndCheersTheOther()
        {
            var m = Badlands();
            m.Tick();
            var hero = HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, 0));
            hero.Hp = 0; // direct test write: the Marshal falls
            for (int i = 0; i < 3; i++) m.Tick();
            Assert.Less(MoraleSystem.TeamMorale(m.State, 0), 0);
            Assert.Greater(MoraleSystem.TeamMorale(m.State, 1), 0);
            Assert.IsNotNull(Last(m, 0, 0, ChatEvent.Died), "the fallen hero says so");
        }

        [Test]
        public void MoraleNudgesDamageAndRetreatWithinBounds()
        {
            var m = Badlands();
            var h = Teams.At(m.State, 0, 0);
            var unit = HeroSystem.HeroUnit(m.State, h);
            var mh = MoraleSystem.Of(m.State, h);
            var r = m.Defs.morale;
            mh.Morale = r.max;
            Assert.AreEqual(1000 * (100 + r.damagePercentAtMax) / 100, MoraleSystem.Damage(m.State, m.Defs, unit, 1000));
            mh.Morale = r.min;
            Assert.AreEqual(1000 * (100 - r.damagePercentAtMax) / 100, MoraleSystem.Damage(m.State, m.Defs, unit, 1000));
            int sulk = MoraleSystem.RetreatShift(m.State, m.Defs, h);
            mh.Morale = r.max;
            Assert.Greater(sulk, MoraleSystem.RetreatShift(m.State, m.Defs, h), "a low-morale hero pulls out earlier");
            Assert.LessOrEqual(Math.Abs(sulk), 20);
        }

        [Test]
        public void PraiseLiftsMoraleOnceACooldown()
        {
            var m = Badlands();
            var h = Teams.At(m.State, 0, 2);
            m.Enqueue(new Cheer { Player = 0, Hero = 2, Praise = true });
            m.Tick();
            int once = MoraleSystem.Of(m.State, h).Morale;
            Assert.Greater(once, 0);
            m.Enqueue(new Cheer { Player = 0, Hero = 2, Praise = true });
            m.Tick();
            Assert.LessOrEqual(MoraleSystem.Of(m.State, h).Morale, once, "the second praise waits for the cooldown");
        }

        [Test]
        public void EveryPersonalityHasALineForEveryEvent()
        {
            var m = Badlands();
            var h = Teams.At(m.State, 0, 0);
            var mh = MoraleSystem.Of(m.State, h);
            for (int p = 0; p < m.Defs.morale.personalities.Count; p++)
                foreach (ChatEvent e in Enum.GetValues(typeof(ChatEvent)))
                {
                    mh.Personality = p;
                    Assert.IsTrue(ScriptedChatVoice.Pick(m.State, m.Defs, h, e, -1, out _, out _), m.Defs.morale.personalities[p].id + " " + e);
                }
        }

        [Test]
        public void TheSameSeedSaysTheSameThings()
        {
            var a = Badlands(7);
            var b = Badlands(7);
            foreach (var x in new[] { a, b })
            {
                foreach (var h in x.State.Heroes) h.Purse = 500 * 1000;
                for (int i = 0; i < 3000; i++) x.Tick();
            }
            Assert.Greater(a.State.Morale.Chat.Count, 0);
            Assert.AreEqual(a.State.Morale.Chat.Count, b.State.Morale.Chat.Count);
            Assert.AreEqual(a.Checksum(), b.Checksum());
            for (int i = 0; i < a.State.Morale.Chat.Count; i++)
                Assert.AreEqual(ScriptedChatVoice.Instance.Text(a.State, a.Defs, a.State.Morale.Chat[i]), ScriptedChatVoice.Instance.Text(b.State, b.Defs, b.State.Morale.Chat[i]));
        }
    }
}
