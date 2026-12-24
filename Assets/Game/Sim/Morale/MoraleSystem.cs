using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a chat line is about. Numbers are stable (saved in logs by name, not number).</summary>
    public enum ChatEvent : byte
    {
        AskItem, AskBuilding, AskTier, AskBond, LaneCall, Thanks, Complain, WentWithout,
        Died, MateDied, Kill, TowerTaken, TowerLost, BossTaken, BossLost, Praised, Flamed,
        /// <summary>Hero paths round: the hero wants a build path picked; nobody picked, so it chose ({path}).</summary>
        AskPath, PickedPath,
    }

    /// <summary>What a hero is waiting on from its town.</summary>
    public enum AskKind : byte { None, Item, Building, Tier, Bond }

    /// <summary>Personalities, morale and chat (spec section 10). Empty arrays when the match has no morale (only Badlands with a morale block has it).</summary>
    public sealed class MoraleState
    {
        public MoraleHero[] Heroes = new MoraleHero[0];
        /// <summary>Per player x lane: standing lane towers; per player: Thunderbirds killed; both at the last step.</summary>
        public int[] Towers = new int[0], Bosses = new int[0];
        /// <summary>Per player: ticks until the side may chat again, and until the player may praise or flame again.</summary>
        public int[] SideChat = new int[0], CheerCooldown = new int[0];
        /// <summary>Per player x lane: ticks until that lane may be called out again.</summary>
        public int[] LaneCall = new int[0];
        /// <summary>How many Hero Shop events morale has read.</summary>
        public int ShopCursor;
        /// <summary>Every chat line said, in order. Append-only history that never feeds back into play, so it is left
        /// out of the checksum (as the shop's event list is).</summary>
        public List<ChatEntry> Chat = new List<ChatEntry>();
    }

    /// <summary>One hero's temperament, mood and open request. All in the checksum.</summary>
    public sealed class MoraleHero
    {
        /// <summary>Index into morale.personalities.</summary>
        [SaveDef(DefList.Personality)] public int Personality;
        /// <summary>morale.min..morale.max (−100..100 by default).</summary>
        public int Morale, DecayRemainder;
        public HeroMode LastMode;
        public AskKind Ask;
        /// <summary>Item index (Item, Tier), building def (Building) or unit def (Bond); AskItem is the item a Building
        /// or Tier ask is for (-1 if none); AskLane the lane a Bond ask names (-1 any).</summary>
        [SaveDef(DefList.Item, When = nameof(Ask), Is = (int)AskKind.Item), SaveDef(DefList.Building, When = nameof(Ask), Is = (int)AskKind.Building),
         SaveDef(DefList.Item, When = nameof(Ask), Is = (int)AskKind.Tier), SaveDef(DefList.Unit, When = nameof(Ask), Is = (int)AskKind.Bond)]
        public int AskSubject;
        [SaveDef(DefList.Item)] public int AskItem;
        public int AskLane, AskAge, AskCooldown;
        public int ChatCooldown, LastLine = -1;
        /// <summary>Requests made, met and complained about (for the report).</summary>
        public int Asked, Met, Ignored;
        /// <summary>QA 2 C1: the last few distinct requests made (see MoraleSystem.AskKey) and how often each was made
        /// since it was last met; a ring, the next entry to replace at AskNext.</summary>
        public int[] AskKeys = { -1, -1, -1, -1 }, AskCounts = new int[4];
        public int AskNext;
        /// <summary>Balance3: the hero has said its one creep-type ask of the match (the creep board and its Town plan
        /// lines carry the wish from then on; a Bond ask is otherwise silent, its thanks and complaint too).</summary>
        public bool BondSaid;
    }

    /// <summary>
    /// One chat line: who said it, about what, and which scripted line was picked (Group, Line into morale.lines).
    /// Slots hold what the line names; -1 when unused. The text is made by <see cref="IChatVoice"/>.
    /// </summary>
    public struct ChatEntry
    {
        public int Tick, Player, Hero, Group, Line;
        public ChatEvent Event;
        [SaveDef(DefList.Item)] public int Item;
        [SaveDef(DefList.Building)] public int Building;
        [SaveDef(DefList.Unit)] public int Unit;
        public int Lane, Other, Number;
    }

    [Serializable]
    public class PersonalityDef
    {
        public string id, name;
        /// <summary>Percent points added to the hero's retreat health threshold (negative: stays in longer).</summary>
        public int retreatShift;
        /// <summary>Added to the lane need the hero waits for before rotating to help (negative: helps sooner).</summary>
        public int rotateNeedShift;
        /// <summary>Percent of every morale gain and loss it feels; percent of a flame (negative: a flame spurs it on).</summary>
        public int gainPercent = 100, lossPercent = 100, flamePercent = 100;
        /// <summary>Percent of morale.askPatienceTicks it waits before complaining, and of the chat gap between its lines.</summary>
        public int patiencePercent = 100, chatGapPercent = 100;
    }

    [Serializable]
    public class ChatLineGroup
    {
        /// <summary>A <see cref="ChatEvent"/> name; personality an id or "" for any; when "", "winning" or "losing".</summary>
        public string @event, personality, when;
        public List<string> lines;
    }

    /// <summary>The "morale" block of defs.json. A missing block (or no personalities) means no morale in any match.</summary>
    [Serializable]
    public class MoraleRules
    {
        public int min = -100, max = 100, decayPerMinute;
        /// <summary>A hero's basic attacks deal this many percent more at max morale (less at min), scaled linearly.</summary>
        public int damagePercentAtMax;
        /// <summary>Retreat threshold shift (percent points) at min morale and at max morale, scaled linearly from 0.</summary>
        public int retreatShiftAtMin, retreatShiftAtMax;
        // Morale changes. Side events touch every hero of the side; the others only the hero named.
        public int kill, ownDeath, mateDeath, towerTaken, towerLost, bossTaken, bossLost;
        public int itemDelivered, itemDeliveredTeam, wentWithout, askMet, askIgnored, praise, praiseTeam, flame, flameTeam;
        /// <summary>Every askCheckTicks a hero looks at what it needs; it complains after askPatienceTicks unanswered and
        /// waits askCooldownTicks after an ask ends before the next one.</summary>
        public int askCheckTicks, askPatienceTicks, askCooldownTicks;
        /// <summary>QA 2 C1: a hero makes the same request at most this many times in a row (0: no limit).</summary>
        public int askRepeatLimit;
        /// <summary>A lane with at least laneCallNeed (see LanePressure) is called out, at most once per laneCallTicks.</summary>
        public int laneCallNeed, laneCallTicks;
        /// <summary>Gaps: between any two lines of a side, between two lines of one hero; the praise/flame cooldown.</summary>
        public int chatGapTicks, heroChatGapTicks, cheerCooldownTicks;
        /// <summary>wiring: after a non-urgent line the side stays quiet this long (urgent lines keep chatGapTicks).</summary>
        public int sideChatGapTicks;
        /// <summary>wiring: from this tick a bot holds its build order to save for a building its heroes ask for.</summary>
        public int botAnswerFromTicks;
        public List<string> laneNames;
        public List<PersonalityDef> personalities;
        public List<ChatLineGroup> lines;
    }

    /// <summary>
    /// Personalities, morale and chat. Watches the match after combat each tick (deaths, towers, the Thunderbird, the
    /// shop's sales, what each hero still needs) and moves morale; heroes say scripted lines about it, rate limited.
    /// Morale nudges a hero's basic damage and retreat threshold; the personality nudges retreat and rotation. Only
    /// Badlands matches have it, so the old layouts play as before.
    /// </summary>
    public static class MoraleSystem
    {
        public static bool Active(MatchState s) { return s.Morale != null && s.Morale.Heroes.Length > 0; }

        /// <summary>Whether moods move and count: never in the core game (owner: "cut morale altogether"), where heroes
        /// still have temperaments and chat but their morale stays 0.</summary>
        public static bool Moody(MatchState s) { return Active(s) && !Stream.On(s); }

        public static MoraleHero Of(MatchState s, HeroState h)
        {
            if (h == null || !Active(s) || h.Index < 0 || h.Index >= s.Morale.Heroes.Length) return null;
            return s.Morale.Heroes[h.Index];
        }

        public static PersonalityDef PersonalityOf(MatchState s, GameDefs d, HeroState h)
        {
            var m = Of(s, h);
            if (m == null || d.morale == null || d.morale.personalities == null) return null;
            var list = d.morale.personalities;
            return m.Personality >= 0 && m.Personality < list.Count ? list[m.Personality] : null;
        }

        /// <summary>The side's morale: the mean of its heroes' (0 without morale).</summary>
        public static int TeamMorale(MatchState s, int player)
        {
            if (!Active(s)) return 0;
            int first = Teams.First(s, player), sum = 0;
            for (int i = 0; i < s.TeamSize; i++) sum += s.Morale.Heroes[first + i].Morale;
            return sum / Math.Max(1, s.TeamSize);
        }

        static bool Configured(GameDefs d)
        {
            return d.morale != null && d.morale.personalities != null && d.morale.personalities.Count > 0;
        }

        internal static void Init(MatchState s, GameDefs d)
        {
            var st = s.Morale;
            if (!Configured(d) || s.Map.Layout != MapLayout.Badlands) return;
            int n = s.Heroes.Length, players = s.Players.Length;
            st.Heroes = new MoraleHero[n];
            // Personalities come from the seed without touching the match's generator: each side deals the list out in
            // its own shuffled order, so a team of five has five different temperaments.
            int count = d.morale.personalities.Count;
            for (int p = 0; p < players; p++)
            {
                var deck = new int[Math.Max(count, s.TeamSize)];
                for (int i = 0; i < deck.Length; i++) deck[i] = i % count;
                var rng = new SimRandom(Mix(s.Rng.State, (uint)(p + 1) * 0x9E3779B9u));
                for (int i = deck.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = deck[i]; deck[i] = deck[j]; deck[j] = t; }
                int first = Teams.First(s, p);
                for (int slot = 0; slot < s.TeamSize; slot++)
                    st.Heroes[first + slot] = new MoraleHero { Personality = deck[slot], LastMode = s.Heroes[first + slot].Mode, AskSubject = -1, AskItem = -1, AskLane = -1 };
            }
            int lanes = Math.Max(1, s.Map.Lanes.Length);
            st.Towers = new int[players * lanes];
            st.Bosses = new int[players];
            st.SideChat = new int[players];
            st.CheerCooldown = new int[players];
            st.LaneCall = new int[players * lanes];
            for (int p = 0; p < players; p++)
                for (int lane = 0; lane < lanes; lane++) st.Towers[p * lanes + lane] = Towers(s, d, p, lane);
            st.ShopCursor = s.Shop != null ? s.Shop.Total : 0;
        }

        // ---------------- Effects on play ----------------

        /// <summary>A hero's basic attack damage after morale; everything else unchanged.</summary>
        public static int Damage(MatchState s, GameDefs d, Unit attacker, int damage)
        {
            if (!attacker.IsHero || damage <= 0 || !Moody(s)) return damage;
            var m = Of(s, Teams.Of(s, attacker));
            if (m == null || d.morale.damagePercentAtMax == 0) return damage;
            long percent = 100L * 100 + (long)m.Morale * d.morale.damagePercentAtMax; // in 1/100 percent
            return (int)((long)damage * percent / (100L * 100));
        }

        /// <summary>Percent points added to the hero's retreat threshold: its personality, plus its mood.</summary>
        public static int RetreatShift(MatchState s, GameDefs d, HeroState h)
        {
            var m = Of(s, h);
            if (m == null) return 0;
            var p = PersonalityOf(s, d, h);
            int mood = !Moody(s) ? 0 : m.Morale < 0 ? -m.Morale * d.morale.retreatShiftAtMin / 100 : m.Morale * d.morale.retreatShiftAtMax / 100;
            // Never below the stance's own threshold: a temperament or a mood can make a hero pull out sooner, never
            // stay in longer than its stance allows (so stance stays the player's guarantee).
            return Math.Max(0, (p != null ? p.retreatShift : 0) + mood);
        }

        /// <summary>Added to the lane need this hero waits for before it rotates to help.</summary>
        public static int RotateNeedShift(MatchState s, GameDefs d, HeroState h)
        {
            var p = PersonalityOf(s, d, h);
            // Never above 0: a temperament can make a hero answer a lane sooner, never ignore one it would have answered.
            return p != null ? Math.Min(0, p.rotateNeedShift) : 0;
        }

        // ---------------- Commands ----------------

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is Cheer cheer)) return false;
            if (!Moody(s) || c.Player < 0 || c.Player >= s.Players.Length || s.Morale.CheerCooldown[c.Player] > 0) return true;
            var r = d.morale;
            if (cheer.Hero < -1 || cheer.Hero >= s.TeamSize) return true;
            s.Morale.CheerCooldown[c.Player] = r.cheerCooldownTicks;
            s.Morale.SideChat[c.Player] = 0; // the answer to the player is never crowded out
            int first = Teams.First(s, c.Player);
            if (cheer.Hero >= 0)
            {
                var h = s.Heroes[first + cheer.Hero];
                Change(s, d, h, cheer.Praise ? r.praise : FlameFor(s, d, h, r.flame));
                Say(s, d, h, cheer.Praise ? ChatEvent.Praised : ChatEvent.Flamed, true, -1, -1, -1, -1, -1, 0);
                return true;
            }
            for (int i = 0; i < s.TeamSize; i++)
            {
                var h = s.Heroes[first + i];
                Change(s, d, h, cheer.Praise ? r.praiseTeam : FlameFor(s, d, h, r.flameTeam));
            }
            var speaker = Speaker(s, c.Player, -1, s.Tick);
            if (speaker != null) Say(s, d, speaker, cheer.Praise ? ChatEvent.Praised : ChatEvent.Flamed, true, -1, -1, -1, -1, -1, 0);
            return true;
        }

        static int FlameFor(MatchState s, GameDefs d, HeroState h, int flame)
        {
            var p = PersonalityOf(s, d, h);
            return p == null ? flame : flame * p.flamePercent / 100;
        }

        // ---------------- Step ----------------

        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s)) return;
            var st = s.Morale;
            var r = d.morale;
            for (int p = 0; p < st.SideChat.Length; p++) { if (st.SideChat[p] > 0) st.SideChat[p]--; if (st.CheerCooldown[p] > 0) st.CheerCooldown[p]--; }
            for (int i = 0; i < st.LaneCall.Length; i++) if (st.LaneCall[i] > 0) st.LaneCall[i]--;
            foreach (var m in st.Heroes) { if (m.ChatCooldown > 0) m.ChatCooldown--; if (m.AskCooldown > 0) m.AskCooldown--; }

            Deaths(s, d);
            TowersAndBoss(s, d);
            ShopNews(s, d);
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var m = st.Heroes[i];
                if (Moody(s)) Decay(r, m);
                if (r.askCheckTicks > 0 && (s.Tick + i * 7) % r.askCheckTicks == 0 && !SeatSystem.IsOut(s, h.Owner)) Needs(s, d, h, m);
            }
            if (r.laneCallTicks > 0 && s.Map.Lanes.Length > 0) LaneCalls(s, d);
        }

        static void Decay(MoraleRules r, MoraleHero m)
        {
            if (m.Morale == 0 || r.decayPerMinute <= 0) { m.DecayRemainder = 0; return; }
            m.DecayRemainder += r.decayPerMinute;
            int step = m.DecayRemainder / 600;
            m.DecayRemainder %= 600;
            if (step == 0) return;
            m.Morale = m.Morale > 0 ? Math.Max(0, m.Morale - step) : Math.Min(0, m.Morale + step);
        }

        // A hero who has just died: it and its mates lose heart, the other side gains it; one of each side speaks.
        static void Deaths(MatchState s, GameDefs d)
        {
            var st = s.Morale;
            var r = d.morale;
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var m = st.Heroes[i];
                bool died = h.Mode == HeroMode.Dead && m.LastMode != HeroMode.Dead;
                m.LastMode = h.Mode;
                if (!died) continue;
                Change(s, d, h, r.ownDeath);
                ForSide(s, d, h.Owner, r.mateDeath, h);
                Foes(s, d, h.Owner, r.kill);
                Say(s, d, h, ChatEvent.Died, true, -1, -1, -1, h.Lane, -1, 0);
                var mate = Speaker(s, h.Owner, h.Index, s.Tick + 1);
                if (mate != null) Say(s, d, mate, ChatEvent.MateDied, false, -1, -1, -1, h.Lane, h.Index, 0);
                var killer = Speaker(s, KillerSide(s, h), -1, s.Tick + i);
                if (killer != null) Say(s, d, killer, ChatEvent.Kill, true, -1, -1, -1, h.Lane, h.Index, 0);
            }
        }

        static void TowersAndBoss(MatchState s, GameDefs d)
        {
            var st = s.Morale;
            var r = d.morale;
            int lanes = Math.Max(1, s.Map.Lanes.Length);
            for (int p = 0; p < s.Players.Length; p++)
            {
                for (int lane = 0; lane < lanes; lane++)
                {
                    int k = p * lanes + lane, now = Towers(s, d, p, lane);
                    if (now < st.Towers[k])
                    {
                        ForSide(s, d, p, r.towerLost, null);
                        Foes(s, d, p, r.towerTaken);
                        var loser = Speaker(s, p, -1, s.Tick);
                        if (loser != null) Say(s, d, loser, ChatEvent.TowerLost, true, -1, -1, -1, lane, -1, 0);
                        var taker = Speaker(s, LaneFoe(s, p, lane), -1, s.Tick + 3);
                        if (taker != null) Say(s, d, taker, ChatEvent.TowerTaken, true, -1, -1, -1, lane, -1, 0);
                    }
                    st.Towers[k] = now;
                }
                int bosses = s.Lane.BossKills != null && p < s.Lane.BossKills.Length ? s.Lane.BossKills[p] : 0;
                if (bosses > st.Bosses[p])
                {
                    ForSide(s, d, p, r.bossTaken, null);
                    Foes(s, d, p, r.bossLost);
                    var winner = Speaker(s, p, -1, s.Tick);
                    if (winner != null) Say(s, d, winner, ChatEvent.BossTaken, true, -1, -1, -1, -1, -1, 0);
                    var other = Speaker(s, Sides.Rival(s, p), -1, s.Tick + 5);
                    if (other != null) Say(s, d, other, ChatEvent.BossLost, true, -1, -1, -1, -1, -1, 0);
                }
                st.Bosses[p] = bosses;
            }
        }

        // The town served (or failed) a hero at the shop.
        static void ShopNews(MatchState s, GameDefs d)
        {
            var st = s.Morale;
            var r = d.morale;
            var shop = s.Shop;
            if (shop == null) return;
            var events = shop.Events;
            if (st.ShopCursor < shop.Dropped) st.ShopCursor = shop.Dropped;
            for (; st.ShopCursor < shop.Total; st.ShopCursor++)
            {
                var e = events[st.ShopCursor - shop.Dropped];
                if (e.Kind != ShopEventKind.Bought && e.Kind != ShopEventKind.WentWithout) continue;
                var h = Teams.At(s, e.Player, e.Hero);
                var m = Of(s, h);
                if (m == null) continue;
                if (e.Kind == ShopEventKind.WentWithout)
                {
                    Change(s, d, h, r.wentWithout);
                    Say(s, d, h, ChatEvent.WentWithout, false, e.Item, -1, -1, -1, -1, 0);
                    continue;
                }
                Change(s, d, h, r.itemDelivered);
                ForSide(s, d, h.Owner, r.itemDeliveredTeam, h);
                bool asked = m.Ask == AskKind.Item && m.AskSubject == e.Item;
                if (asked) MetAsk(s, d, h, m);
                else Say(s, d, h, ChatEvent.Thanks, false, e.Item, -1, -1, -1, -1, 0);
            }
        }

        // ---------------- Needs: asking the town, noticing when it answers ----------------

        static void Needs(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            var r = d.morale;
            if (m.Ask != AskKind.None)
            {
                if (IsMet(s, d, h, m)) { MetAsk(s, d, h, m); return; }
                if (!StillWanted(s, d, h, m)) { ClearAsk(r, m); return; }
                if (!TownIsOnIt(s, d, h, m)) m.AskAge += r.askCheckTicks;
                var p = PersonalityOf(s, d, h);
                int patience = r.askPatienceTicks * (p != null ? p.patiencePercent : 100) / 100;
                if (m.AskAge >= patience && CanSpeak(s, d, h, false))
                {
                    m.Ignored++;
                    Change(s, d, h, r.askIgnored);
                    SayAsk(s, d, h, m, ChatEvent.Complain);
                    // One complaint per ask: the hero lets it drop and asks again (maybe for the same thing) later.
                    ClearAsk(r, m);
                }
                return;
            }
            if (m.AskCooldown > 0 || !CanSpeak(s, d, h, false)) return;
            if (!FindNeed(s, d, h, m)) return;
            Remember(m, AskKey(m.Ask, m.AskSubject, m.AskItem));
            m.Asked++;
            m.AskAge = 0;
            ChatEvent e = m.Ask == AskKind.Item ? ChatEvent.AskItem : m.Ask == AskKind.Building ? ChatEvent.AskBuilding
                : m.Ask == AskKind.Tier ? ChatEvent.AskTier : ChatEvent.AskBond;
            SayAsk(s, d, h, m, e);
        }

        static void SayAsk(MatchState s, GameDefs d, HeroState h, MoraleHero m, ChatEvent e)
        {
            // Balance3: a creep-type ask is spoken once per match per hero, never complained about.
            if (m.Ask == AskKind.Bond)
            {
                if (m.BondSaid || e != ChatEvent.AskBond) return;
                int before = s.Morale.Chat.Count;
                SayAskLine(s, d, h, m, e);
                if (s.Morale.Chat.Count > before) m.BondSaid = true;
                return;
            }
            SayAskLine(s, d, h, m, e);
        }

        static void SayAskLine(MatchState s, GameDefs d, HeroState h, MoraleHero m, ChatEvent e)
        {
            int item = m.Ask == AskKind.Item ? m.AskSubject : m.AskItem;
            int building = m.Ask == AskKind.Building ? m.AskSubject : -1;
            int unit = m.Ask == AskKind.Bond ? m.AskSubject : -1;
            int number = m.Ask == AskKind.Tier && item >= 0 ? d.shop.items[item].tier : 0;
            Say(s, d, h, e, false, item, building, unit, m.Ask == AskKind.Bond ? m.AskLane : -1, -1, number);
        }

        static void MetAsk(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            m.Met++;
            Forget(m, AskKey(m.Ask, m.AskSubject, m.AskItem));
            Change(s, d, h, d.morale.askMet);
            int item = m.Ask == AskKind.Item ? m.AskSubject : m.AskItem;
            int building = m.Ask == AskKind.Building ? m.AskSubject : -1;
            int unit = m.Ask == AskKind.Bond ? m.AskSubject : -1;
            if (m.Ask != AskKind.Bond) // Balance3: no thanks line for creeps put on the board
                Say(s, d, h, ChatEvent.Thanks, true, m.Ask == AskKind.Building ? -1 : item, building, unit, m.Ask == AskKind.Bond ? m.AskLane : -1, -1, 0);
            ClearAsk(d.morale, m);
        }

        static void ClearAsk(MoraleRules r, MoraleHero m)
        {
            m.Ask = AskKind.None;
            m.AskSubject = m.AskItem = m.AskLane = -1;
            m.AskAge = 0;
            m.AskCooldown = r.askCooldownTicks;
        }

        // The first thing the hero is missing that the player can give it: the next item on its wish list (when its
        // purse covers it and the town has none made or coming), what unlocks that item (or the part of its recipe that
        // is locked), then its bonded creeps. A request already made askRepeatLimit times in a row is passed over.
        static bool FindNeed(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            int next = ShopSystem.NextWanted(s, d, h, false);
            var sp = ShopSystem.Of(s, h.Owner);
            // Hero paths round: the capstone waits for the path's home building: ask for that.
            int home = Signatures.Blocks(s, d, h, next) ? Signatures.MissingHome(s, d, h) : -1;
            if (home >= 0 && sp != null)
            {
                if (!Placed(s, h.Owner, home) && PaceSystem.IsOpen(s, d, h.Owner, home) && Fresh(d, m, AskKind.Building, home, next)) { Set(m, AskKind.Building, home, next, -1); return true; }
            }
            else if (next >= 0 && sp != null && ShopSystem.BuildingOf(s, h.Owner) != null)
            {
                var it = d.shop.items[next];
                int blocker = sp.Shelf.Contains(next) ? -1 : ShopSystem.Blocker(s, d, h.Owner, next);
                var locked = blocker < 0 ? ShopResult.Ok : ShopSystem.Locked(s, d, h.Owner, blocker);
                if (locked == ShopResult.NeedsBuilding)
                {
                    int b = DefIndex.Building(d, ShopSystem.FamilyBuilding(d, d.shop.items[blocker].family));
                    if (b >= 0 && !Placed(s, h.Owner, b) && PaceSystem.IsOpen(s, d, h.Owner, b) && Fresh(d, m, AskKind.Building, b, next)) { Set(m, AskKind.Building, b, next, -1); return true; }
                }
                else if (locked == ShopResult.NeedsTier)
                {
                    if ((long)h.Purse >= ShopSystem.Price(d, sp, next) && Fresh(d, m, AskKind.Tier, blocker, next)) { Set(m, AskKind.Tier, blocker, next, -1); return true; }
                }
                else if (blocker < 0 && (long)h.Purse >= ShopSystem.Price(d, sp, next) && !sp.Shelf.Contains(next) && !sp.Queue.Contains(next) && Fresh(d, m, AskKind.Item, next, -1))
                {
                    Set(m, AskKind.Item, next, -1, -1); return true;
                }
            }
            if (s.Map.Lanes.Length == 0 || Stream.On(s) || BondOnBoard(s, d, h)) return false; // the core game has no board
            int lane = Roams(s, h) ? -1 : h.Lane;
            int unit = BondUnit(s, d, h, out bool owned);
            if (unit < 0) return false;
            if (owned) { if (!Fresh(d, m, AskKind.Bond, unit, -1)) return false; Set(m, AskKind.Bond, unit, -1, lane); return true; }
            int maker = Unlocks(d, d.units[unit].id);
            if (maker >= 0 && !Placed(s, h.Owner, maker) && PaceSystem.IsOpen(s, d, h.Owner, maker) && Fresh(d, m, AskKind.Building, maker, -1)) { Set(m, AskKind.Building, maker, -1, -1); return true; }
            return false;
        }

        // False when the hero has already made this request askRepeatLimit times without it being met.
        static bool Fresh(GameDefs d, MoraleHero m, AskKind kind, int subject, int item)
        {
            int limit = d.morale.askRepeatLimit;
            if (limit <= 0) return true;
            int at = Array.IndexOf(m.AskKeys, AskKey(kind, subject, item));
            return at < 0 || m.AskCounts[at] < limit;
        }

        /// <summary>One number for a request: its kind, subject and item.</summary>
        public static int AskKey(AskKind kind, int subject, int item) { return ((int)kind << 24) | ((subject + 1) & 0xFFF) << 12 | ((item + 1) & 0xFFF); }

        static void Remember(MoraleHero m, int key)
        {
            int at = Array.IndexOf(m.AskKeys, key);
            if (at < 0)
            {
                at = m.AskNext;
                m.AskNext = (m.AskNext + 1) % m.AskKeys.Length;
                m.AskKeys[at] = key;
                m.AskCounts[at] = 0;
            }
            m.AskCounts[at]++;
        }

        static void Forget(MoraleHero m, int key)
        {
            int at = Array.IndexOf(m.AskKeys, key);
            if (at >= 0) { m.AskKeys[at] = -1; m.AskCounts[at] = 0; }
        }

        static void Set(MoraleHero m, AskKind kind, int subject, int item, int lane)
        {
            m.Ask = kind; m.AskSubject = subject; m.AskItem = item; m.AskLane = lane;
        }

        static bool IsMet(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            switch (m.Ask)
            {
                case AskKind.Item: return h.Items.Contains(m.AskSubject);
                case AskKind.Building: return Complete(s, h.Owner, m.AskSubject);
                case AskKind.Tier: return ShopSystem.Locked(s, d, h.Owner, m.AskSubject) != ShopResult.NeedsTier;
                case AskKind.Bond: return BondOnBoard(s, d, h);
                default: return false;
            }
        }

        // An ask lapses when the hero no longer wants it (bought something else, the list moved on, lane changed).
        static bool StillWanted(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            int next = ShopSystem.NextWanted(s, d, h, false);
            switch (m.Ask)
            {
                case AskKind.Item: return next == m.AskSubject;
                case AskKind.Tier: return next == m.AskItem;
                case AskKind.Building: return m.AskItem < 0 || next == m.AskItem;
                case AskKind.Bond: return Roams(s, h) ? m.AskLane < 0 : m.AskLane == h.Lane;
                default: return false;
            }
        }

        // The town has started on it: the item is on the shelf or queued, the building is placed. No complaint then.
        static bool TownIsOnIt(MatchState s, GameDefs d, HeroState h, MoraleHero m)
        {
            var sp = ShopSystem.Of(s, h.Owner);
            switch (m.Ask)
            {
                case AskKind.Item: return sp != null && (sp.Shelf.Contains(m.AskSubject) || sp.Queue.Contains(m.AskSubject));
                case AskKind.Building: return Placed(s, h.Owner, m.AskSubject);
                case AskKind.Tier: return TierStarted(s, h.Owner);
                default: return false;
            }
        }

        // The player's hall is working on its next tier.
        static bool TierStarted(MatchState s, int player)
        {
            if (s.Tech == null || s.Tech.Buildings == null) return false;
            foreach (var bt in s.Tech.Buildings)
            {
                if (bt.Job != TechJob.Tier) continue;
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (s.Buildings[i].Id == bt.BuildingId && s.Buildings[i].Owner == player) return true;
            }
            return false;
        }

        static bool Roams(MatchState s, HeroState h)
        {
            var t = TeamSystem.Of(s, h);
            return t != null && t.Roams;
        }

        /// <summary>Whether the board has a token bonded to the hero in its lane's columns (any lane for a roamer).</summary>
        public static bool BondOnBoard(MatchState s, GameDefs d, HeroState h)
        {
            var hero = d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def] : null;
            if (hero == null || hero.bond == null) return true;
            var board = s.Players[h.Owner].BoardSlots;
            bool any = Roams(s, h);
            for (int slot = 0; slot < board.Length; slot++)
            {
                if (board[slot] < 0) continue;
                if (!any && Lanes.OfSlot(s, d, h.Owner, slot) != h.Lane) continue;
                if (SlotBonded(d, hero, board[slot], slot)) return true;
            }
            return false;
        }

        static bool SlotBonded(GameDefs d, HeroDef hero, int unitDef, int slot)
        {
            var probe = new Unit { Def = unitDef, Slot = slot };
            return Bonds.IsBonded(d, hero, probe);
        }

        // A unit def the hero is bonded to: one the town has tokens of if any (owned true), else the first in the defs.
        static int BondUnit(MatchState s, GameDefs d, HeroState h, out bool owned)
        {
            owned = false;
            var hero = d.heroes[h.Def];
            int first = -1;
            for (int u = 0; u < d.units.Count; u++)
            {
                if (!SlotBonded(d, hero, u, hero.bond.kind == "Row" ? RowSlot(d, hero.bond.id) : -1)) continue;
                if (first < 0) first = u;
                if (Board.TokensOwned(s, d, h.Owner, u) > 0) { owned = true; return u; }
            }
            return first;
        }

        static int RowSlot(GameDefs d, string row)
        {
            int r = row == "Front" ? 0 : row == "Middle" ? d.rules.boardRows / 2 : d.rules.boardRows - 1;
            return r * d.rules.boardCols;
        }

        static int Unlocks(GameDefs d, string unit)
        {
            for (int i = 0; i < d.buildings.Count; i++) if (d.buildings[i].unlocksUnit == unit) return i;
            return -1;
        }

        static bool Placed(MatchState s, int player, int def)
        {
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Def == def && b.Hp > 0) return true; }
            return false;
        }

        static bool Complete(MatchState s, int player, int def)
        {
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Owner == player && b.Def == def && b.Complete && b.Hp > 0) return true; }
            return false;
        }

        // A lane pressed hard is called out by a hero of that lane (or any), naming it.
        static void LaneCalls(MatchState s, GameDefs d)
        {
            var st = s.Morale;
            var r = d.morale;
            int lanes = s.Map.Lanes.Length;
            for (int p = 0; p < s.Players.Length; p++)
                for (int lane = 0; lane < lanes; lane++)
                {
                    int k = p * lanes + lane;
                    if (st.LaneCall[k] > 0 || TeamSystem.LaneNeed(s, p, lane) < r.laneCallNeed) continue;
                    var speaker = LaneSpeaker(s, p, lane);
                    if (speaker == null || !CanSpeak(s, d, speaker, false)) continue;
                    st.LaneCall[k] = r.laneCallTicks;
                    Say(s, d, speaker, ChatEvent.LaneCall, false, -1, -1, -1, lane, -1, TeamSystem.LaneNeed(s, p, lane));
                }
        }

        static HeroState LaneSpeaker(MatchState s, int player, int lane)
        {
            int first = Teams.First(s, player);
            HeroState any = null;
            for (int i = 0; i < s.TeamSize; i++)
            {
                var h = s.Heroes[first + i];
                if (h.Mode == HeroMode.Dead) continue;
                if (h.Lane == lane) return h;
                if (any == null) any = h;
            }
            return any;
        }

        // ---------------- Morale and speech ----------------

        static void Change(MatchState s, GameDefs d, HeroState h, int delta)
        {
            var m = Of(s, h);
            if (m == null || delta == 0 || !Moody(s)) return;
            var p = PersonalityOf(s, d, h);
            int scaled = delta * (p == null ? 100 : delta > 0 ? p.gainPercent : p.lossPercent) / 100;
            m.Morale = Math.Max(d.morale.min, Math.Min(d.morale.max, m.Morale + scaled));
        }

        // Every town against the player's.
        static void Foes(MatchState s, GameDefs d, int player, int delta)
        {
            for (int p = 0; p < s.Players.Length; p++) if (Sides.Hostile(s, player, p)) ForSide(s, d, p, delta, null);
        }

        // Who boasts of a kill: the other town, and with more than two the one whose hero is credited with it.
        static int KillerSide(MatchState s, HeroState dead)
        {
            var t = SeatSystem.Active(s) ? TeamSystem.Of(s, dead) : null;
            int by = t != null && t.LastKiller >= 0 && t.LastKiller < s.Heroes.Length ? s.Heroes[t.LastKiller].Owner : -1;
            return by >= 0 && Sides.Hostile(s, by, dead.Owner) ? by : Sides.Rival(s, dead.Owner);
        }

        // Who boasts of a tower: the other town, and with more than two the one at the lane's other end.
        static int LaneFoe(MatchState s, int player, int lane)
        {
            if (!SeatSystem.Active(s) || lane >= s.Map.Lanes.Length) return Sides.Rival(s, player);
            var l = s.Map.Lanes[lane];
            int foe = Sides.Hostile(s, player, l.A) ? l.A : l.B;
            return Sides.Hostile(s, player, foe) && !SeatSystem.IsOut(s, foe) ? foe : Sides.Rival(s, player);
        }

        static void ForSide(MatchState s, GameDefs d, int player, int delta, HeroState except)
        {
            if (player < 0 || player >= s.Players.Length) return;
            int first = Teams.First(s, player);
            for (int i = 0; i < s.TeamSize; i++) if (s.Heroes[first + i] != except) Change(s, d, s.Heroes[first + i], delta);
        }

        static bool CanSpeak(MatchState s, GameDefs d, HeroState h, bool urgent)
        {
            var m = Of(s, h);
            // Urgent lines (deaths, towers, the Thunderbird, thanks, answers to the player) skip both gaps.
            if (m == null) return false;
            if (urgent) return true;
            // wiring: a hero's first request waits only the short side gap, never the longer sideChatGapTicks.
            int side = s.Morale.SideChat[h.Owner];
            if (m.Asked == 0) side -= Math.Max(0, d.morale.sideChatGapTicks - d.morale.chatGapTicks);
            return side <= 0 && m.ChatCooldown <= 0;
        }

        // A living hero of the side other than `except` (by hero index), picked by the hash of `salt`; null if none.
        static HeroState Speaker(MatchState s, int player, int except, int salt)
        {
            if (player < 0 || player >= s.Players.Length) return null;
            int first = Teams.First(s, player);
            int start = (int)(Mix((uint)salt, (uint)player + 17u) % (uint)Math.Max(1, s.TeamSize));
            for (int k = 0; k < s.TeamSize; k++)
            {
                var h = s.Heroes[first + (start + k) % s.TeamSize];
                if (h.Index != except && h.Mode != HeroMode.Dead) return h;
            }
            return null;
        }

        /// <summary>Says a line if the side and hero may speak (urgent lines skip the hero's own gap); picks it deterministically.</summary>
        /// <summary>Hero paths round: the hero asks for a path (picked false) or says which it chose for itself (path k).</summary>
        internal static void PathSaid(MatchState s, GameDefs d, HeroState h, bool picked, int k)
        {
            if (!Active(s) || h == null) return;
            Say(s, d, h, picked ? ChatEvent.PickedPath : ChatEvent.AskPath, picked, -1, -1, -1, -1, -1, k);
        }

        static void Say(MatchState s, GameDefs d, HeroState h, ChatEvent e, bool urgent, int item, int building, int unit, int lane, int other, int number)
        {
            var m = Of(s, h);
            if (m == null || !CanSpeak(s, d, h, urgent)) return;
            var p = PersonalityOf(s, d, h);
            if (!ScriptedChatVoice.Pick(s, d, h, e, m.LastLine, out int group, out int line)) return;
            var r = d.morale;
            m.LastLine = group * 256 + line;
            m.ChatCooldown = r.heroChatGapTicks * (p != null ? p.chatGapPercent : 100) / 100;
            s.Morale.SideChat[h.Owner] = urgent ? r.chatGapTicks : Math.Max(r.chatGapTicks, r.sideChatGapTicks);
            s.Morale.Chat.Add(new ChatEntry
            {
                Tick = s.Tick, Player = h.Owner, Hero = h.Slot, Event = e, Group = group, Line = line,
                Item = item, Building = building, Unit = unit, Lane = lane, Other = other, Number = number,
            });
        }

        // Standing outer and inner lane towers of the player in the lane.
        static int Towers(MatchState s, GameDefs d, int player, int lane)
        {
            int n = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                int tier = d.buildings[b.Def].laneTier;
                if (b.Owner == player && b.Hp > 0 && b.Lane == lane && (tier == 1 || tier == 2)) n++;
            }
            return n;
        }

        internal static uint Mix(uint a, uint b)
        {
            uint x = a * 0x85EBCA6Bu ^ b * 0xC2B2AE35u;
            x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
            return x;
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.Morale;
            h.Add(st.Heroes.Length);
            foreach (var m in st.Heroes)
            {
                h.Add(m.Personality); h.Add(m.Morale); h.Add(m.DecayRemainder); h.Add((int)m.LastMode);
                h.Add((int)m.Ask); h.Add(m.AskSubject); h.Add(m.AskItem); h.Add(m.AskLane); h.Add(m.AskAge); h.Add(m.AskCooldown);
                h.Add(m.ChatCooldown); h.Add(m.LastLine); h.Add(m.Asked); h.Add(m.Met); h.Add(m.Ignored);
                for (int k = 0; k < m.AskKeys.Length; k++) { h.Add(m.AskKeys[k]); h.Add(m.AskCounts[k]); }
                h.Add(m.AskNext); h.Add(m.BondSaid);
            }
            foreach (var v in st.Towers) h.Add(v);
            foreach (var v in st.Bosses) h.Add(v);
            foreach (var v in st.SideChat) h.Add(v);
            foreach (var v in st.CheerCooldown) h.Add(v);
            foreach (var v in st.LaneCall) h.Add(v);
            h.Add(st.ShopCursor);
            h.Add(st.Chat.Count);
        }
    }
}
