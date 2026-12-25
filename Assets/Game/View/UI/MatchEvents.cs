using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // Chat: a hero's chat line (morale round; posted by ChatStrip; Sub "ask" for a request).
    // Supplies: loop-shop round, items handed out in one batch (posted by SupplyMoment).
    // Signature: hero paths round, a hero reached its signature's first mark or full stage (posted by SupplyMoment).
    // From TowerHit on: only in the core game (what is said of them: Voice).
    public enum MatchEventKind { HeroDied, HeroLevel, TowerFell, BossRisen, BossTaken, HighNoon, Sundown, TownAttack, Call, Chat, Supplies, Signature,
        TowerHit, TowerHeld, HallHit, HallGrown, TownHit, CampLost, WagonLost, HelpNeeded, Goal, Charge, Stopped, InTheirTown, OwnWill }

    /// <summary>One thing worth telling the player: who it is about (Side: a player, or -1 for neutral) and the words.</summary>
    public struct MatchEvent
    {
        public MatchEventKind Kind;
        public int Side;
        public int HeroDef;
        public string Text, Sub;
        public Vector3 At;
        /// <summary>wiring: a request to the viewer's own town, and what it names (-1 for none): the shop item, the
        /// building, the unit for the board; Tier asks name the item that needs the next hall tier.</summary>
        public bool Ask, AskTier;
        /// <summary>Land round: a click on the line moves the view to At.</summary>
        public bool Jump;
        public int AskItem, AskBuilding, AskUnit;
        /// <summary>The trail it is about, for a tower and a trail in need.</summary>
        public int Lane;
        /// <summary>For what the core game says in its one row: whether it is still true.</summary>
        public Func<bool> Still;
    }

    /// <summary>A lane tower as the HUD remembers it: where it stood and whether it still does.</summary>
    public sealed class TowerMark
    {
        public int Id, Owner, Lane, Tier;
        public Vector3 At;
        public bool Standing = true;
        /// <summary>Its health at the last look and before this attack, when it was last hit, and whether that was told.</summary>
        public int Hp, HpBefore, HitAt = int.MinValue / 2;
        public bool Attacked;
    }

    /// <summary>
    /// The HUD's view-side diff of the match, like Sim's MatchLog but for the screen: after each tick it compares what
    /// it saw last (heroes alive and their levels, lane towers, the Thunderbird, High noon and Sundown, the town
    /// alert) and raises a <see cref="MatchEvent"/> for each change, for the feed and the announcer. It also keeps
    /// the deaths per hero and the kills per side (the enemy's deaths: the Sim has no killer attribution yet) and the
    /// towers for the minimap. Counts start from the sim's death counts when a match (re)starts or loads. Read-only over the match.
    /// The first part in <see cref="HudController"/>'s list, so it refreshes before the parts that listen.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MatchEvents : IHudPart
    {
        /// <summary>The live instance, for the parts that read the counts.</summary>
        public static MatchEvents Current { get; private set; }

        public event Action<MatchEvent> Raised;

        MatchRunner runner;
        VisualElement townAlert;
        Match boundTo;
        int seenTick = -1;
        bool[] alive = new bool[0];
        int[] level = new int[0];
        int[] deaths = new int[0];
        readonly int[] kills = new int[2];
        readonly List<TowerMark> towers = new List<TowerMark>();
        bool bossUp, sundown, alertOn, townHit;
        int noonSteps, hallTier, weatherPercent;
        readonly int[] bossKills = new int[Sides.MaxSeats];

        /// <summary>The core game: your soldiers on each trail and at its front.</summary>
        public readonly TrailFront Front = new TrailFront();

        public IReadOnlyList<TowerMark> Towers { get { return towers; } }

        public int Deaths(int heroIndex) { return heroIndex >= 0 && heroIndex < deaths.Length ? deaths[heroIndex] : 0; }

        /// <summary>The side's kills: the other side's hero deaths seen since the match started.</summary>
        public int Kills(int side) { return side == 0 || side == 1 ? kills[side] : 0; }

        /// <summary>The side's standing towers (the player's side counts its allies').</summary>
        public int TowersStanding(int owner)
        {
            int n = 0;
            for (int i = 0; i < towers.Count; i++) if (HudArt.Team(towers[i].Owner) == owner && towers[i].Standing) n++;
            return n;
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            townAlert = root.Q("town-alert");
            Current = this;
            boundTo = null;
        }

        /// <summary>Raises an event from the view (a team call).</summary>
        public void Post(MatchEvent e)
        {
            if (Raised != null) Raised(e);
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            if (boundTo != m || s.Tick < seenTick) { Reset(m); return; }
            if (s.Tick == seenTick) { CheckAlert(m); return; }
            seenTick = s.Tick;
            var d = m.Defs;

            for (int i = 0; i < s.Heroes.Length && i < alive.Length; i++)
            {
                var h = s.Heroes[i];
                bool now = h.UnitId != 0 && HeroSystem.HeroUnit(s, h) != null;
                if (alive[i] && !now && SeatSystem.IsOut(s, h.Owner)) { alive[i] = false; continue; } // its town fell: one poster says so (SiegeHud), not five
                if (alive[i] && !now)
                {
                    deaths[i]++;
                    int other = 1 - HudArt.Team(h.Owner);
                    if (other == 0 || other == 1) kills[other]++;
                    Raise(MatchEventKind.HeroDied, h.Owner, h.Def, Whose(d, h.Def, h.Owner, runner.HumanPlayer) + " is down", "", Vector3.zero);
                }
                alive[i] = now;
                if (h.Level > level[i])
                {
                    if (h.Owner == runner.HumanPlayer)
                        Raise(MatchEventKind.HeroLevel, h.Owner, h.Def, Whose(d, h.Def, h.Owner, h.Owner) + " reached level " + h.Level, "", Vector3.zero);
                    level[i] = h.Level;
                }
            }

            bool core = Stream.On(s);
            int percent = WeatherSystem.BuildingHpPercent(s);
            bool rescaled = percent != weatherPercent; // the weather turning is no attack
            weatherPercent = percent;
            for (int i = 0; i < towers.Count; i++)
            {
                var t = towers[i];
                if (!t.Standing) continue;
                var b = Find(s, t.Id);
                if (b != null && b.Hp > 0)
                {
                    if (core && t.Owner == runner.HumanPlayer) Guard(s, t, b, rescaled);
                    else if (core && t.Tier == 3 && !t.Attacked && Sides.Hostile(s, t.Owner, runner.HumanPlayer) && b.Hp * 2 < TownTech.MaxHp(s, d, b)) // theirs, half down: the match is nearly won
                    {
                        t.Attacked = true;
                        Post(new MatchEvent { Kind = MatchEventKind.HallHit, Side = t.Owner, HeroDef = -1, At = t.At });
                    }
                    continue;
                }
                t.Standing = false;
                if (t.Tier == 3 || SeatSystem.IsOut(s, t.Owner)) continue; // the Town Hall, which is no tower, or gone with its town
                if (core)
                {
                    bool more = towers.Exists(o => o.Standing && o.Owner == t.Owner && o.Lane == t.Lane && o.Tier < 3);
                    Post(new MatchEvent { Kind = MatchEventKind.TowerFell, Side = t.Owner, HeroDef = -1, Lane = t.Lane, At = t.At, Text = TowerName(s, t), Sub = more ? "The next one stands behind it." : "Nothing else guards that way to your town." });
                    continue;
                }
                string lane = HeroNames.Lane(s.Map, t.Lane, false);
                bool ours = t.Owner == runner.HumanPlayer, friend = HudArt.Friend(t.Owner, runner.HumanPlayer);
                Raise(MatchEventKind.TowerFell, t.Owner, -1, ours ? "Tower lost" : friend ? "Allied tower lost" : "Tower destroyed", lane + (ours ? ": your tower fell" : friend ? ": an ally's tower fell" : ": their tower fell"), t.At);
            }

            if (core) Front.Look(m, runner.HumanPlayer);

            int tier = core ? TownTech.HallTier(s, runner.HumanPlayer) : 0;
            if (tier > hallTier) Raise(MatchEventKind.HallGrown, runner.HumanPlayer, -1, "Town Hall " + tier, "", Vector3.zero);
            hallTier = tier;

            if (s.Lane != null)
            {
                int boss = BossCamp(s, d);
                bool up = boss >= 0 && s.Lane.Camps[boss].Up;
                if (up && !bossUp) Raise(MatchEventKind.BossRisen, -1, -1, "The Thunderbird has risen", "Over the arroyo", Vector3.zero);
                bossUp = up;
                for (int side = 0; side < bossKills.Length && side < s.Lane.BossKills.Length; side++)
                {
                    if (s.Lane.BossKills[side] > bossKills[side])
                        Raise(MatchEventKind.BossTaken, side, -1, "The Thunderbird is down", HudArt.SideName(side, runner.HumanPlayer) + " carry its storm", Vector3.zero);
                    bossKills[side] = s.Lane.BossKills[side];
                }
                if (LaneSystem.EndingRulesApply(s))
                {
                    int steps = LaneSystem.HighNoonSteps(s, d);
                    if (steps > 0 && noonSteps == 0)
                        Raise(MatchEventKind.HighNoon, -1, -1, "High noon", "Creeps hit harder by the step", Vector3.zero);
                    noonSteps = steps;
                    if (s.Lane.Sundown && !sundown) Raise(MatchEventKind.Sundown, -1, -1, "Sundown", "The towns are open", Vector3.zero);
                    sundown = s.Lane.Sundown;
                }
            }
            CheckAlert(m);
        }

        void CheckAlert(Match m)
        {
            bool on = townAlert != null && !townAlert.ClassListContains("hidden");
            if (Stream.On(m.State)) townHit = on && (townHit || TownHit(m));
            else if (on && !alertOn) Raise(MatchEventKind.TownAttack, runner.HumanPlayer, -1, "Town under attack", "Enemies in your build zone", Vector3.zero);
            alertOn = on;
        }

        // The core game: enemies near the town, by the side they come from.
        bool TownHit(Match m)
        {
            int me = runner.HumanPlayer;
            if (!Defence.EnemyInZone(m.State, m.Defs, me, out var at)) return false;
            var hall = Defence.HallCentre(m.State, m.Defs, me);
            int x = at.X - hall.X, y = at.Y - hall.Y;
            string side = Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "east" : "west") : y > 0 ? "north" : "south";
            Post(new MatchEvent { Kind = MatchEventKind.TownHit, Side = me, HeroDef = -1, Text = side, Lane = CameOn(m, me), At = WorldSpace.FromMilli(at), Still = () => townHit });
            return true;
        }

        // The trail most of the enemies in the town came on.
        static int CameOn(Match m, int me)
        {
            var on = new int[Lanes.Count(m.State.Map)];
            int best = 0;
            foreach (var u in m.State.Units)
                if (u.Hp > 0 && u.Owner != Camps.Neutral && Sides.Hostile(m.State, u.Owner, me) && Defence.InZone(m.State, m.Defs, me, u.Pos) && ++on[u.Lane] > on[best]) best = u.Lane;
            return best;
        }

        // The core game: a trail tower of ours is attacked once it has lost a twentieth of its health, and held when nothing
        // has hit it for five seconds. The Town Hall's first hit counts, and the next one after a minute without any.
        void Guard(MatchState s, TowerMark t, Building b, bool rescaled)
        {
            bool hall = t.Tier == 3;
            int quiet = hall ? 600 : 50, tick = s.Tick;
            if (b.Hp < t.Hp && !rescaled)
            {
                if (tick - t.HitAt > quiet) t.HpBefore = t.Hp;
                t.HitAt = tick;
                if (!t.Attacked && t.HpBefore - b.Hp >= (hall ? 1 : TownTech.MaxHp(s, runner.Match.Defs, b) / 20))
                {
                    t.Attacked = true;
                    Post(new MatchEvent { Kind = hall ? MatchEventKind.HallHit : MatchEventKind.TowerHit, Side = t.Owner, HeroDef = -1, Lane = hall ? CameOn(runner.Match, t.Owner) : t.Lane, At = t.At, Text = TowerName(s, t), Still = () => t.Attacked && t.Standing && (!hall || s.Tick - t.HitAt < 50) });
                }
            }
            else if (t.Attacked && tick - t.HitAt > quiet)
            {
                t.Attacked = false;
                if (!hall) Post(new MatchEvent { Kind = MatchEventKind.TowerHeld, Side = t.Owner, HeroDef = -1, Lane = t.Lane, Text = TowerName(s, t), Still = () => s.Tick - tick < 50 && !t.Attacked && t.Standing });
            }
            t.Hp = b.Hp;
        }

        static string TowerName(MatchState s, TowerMark t) { return Lanes.Count(s.Map) > 1 ? LaneColours.Name(s.Map, t.Lane) + " tower" : "tower"; }

        void Reset(Match m)
        {
            boundTo = m;
            var s = m.State;
            seenTick = s.Tick;
            int n = s.Heroes.Length;
            alive = new bool[n]; level = new int[n]; deaths = new int[n];
            kills[0] = kills[1] = 0;
            for (int i = 0; i < n; i++)
            {
                var h = s.Heroes[i];
                alive[i] = HeroSystem.HeroUnit(s, h) != null;
                level[i] = h.Level;
                // QA 2 M5: deaths so far come from the sim, so a loaded match (or one joined late) counts on from them.
                deaths[i] = KillCredit.Deaths(s, h);
                int other = 1 - HudArt.Team(h.Owner);
                if (other == 0 || other == 1) kills[other] += deaths[i];
            }
            towers.Clear();
            var d = m.Defs;
            Front.Reset(s.Tick);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var def = d.buildings[b.Def];
                if (def.laneTier <= 0) continue;
                towers.Add(new TowerMark
                {
                    Id = b.Id, Owner = b.Owner, Lane = b.Lane, Tier = def.laneTier,
                    At = WorldSpace.FootprintCenter(b.Origin, def.width, def.height), Standing = b.Hp > 0, Hp = b.Hp,
                });
            }
            // A loaded match: the towers that fell before.
            foreach (var site in s.Map.LaneTowers)
            {
                int def = DefIndex.LaneTower(d, site.Tier);
                if (def < 0 || towers.Exists(t => t.Owner == site.Owner && t.Lane == site.Lane && t.Tier == site.Tier)) continue;
                towers.Add(new TowerMark { Owner = site.Owner, Lane = site.Lane, Tier = site.Tier, At = WorldSpace.FootprintCenter(site.Origin, d.buildings[def].width, d.buildings[def].height), Standing = false });
            }
            hallTier = Stream.On(s) ? TownTech.HallTier(s, runner.HumanPlayer) : 0;
            weatherPercent = WeatherSystem.BuildingHpPercent(s);
            bossUp = false; sundown = false; noonSteps = 0;
            if (s.Lane != null)
            {
                int boss = BossCamp(s, d);
                bossUp = boss >= 0 && s.Lane.Camps[boss].Up;
                sundown = s.Lane.Sundown;
                noonSteps = LaneSystem.EndingRulesApply(s) ? LaneSystem.HighNoonSteps(s, d) : 0;
                for (int side = 0; side < bossKills.Length && side < s.Lane.BossKills.Length; side++) bossKills[side] = s.Lane.BossKills[side];
            }
            alertOn = townAlert != null && !townAlert.ClassListContains("hidden");
        }

        /// <summary>The Thunderbird's camp index, or -1 on a map without one.</summary>
        public static int BossCamp(MatchState s, GameDefs d)
        {
            if (s.Lane == null) return -1;
            for (int i = 0; i < s.Lane.Camps.Length; i++) if (Camps.IsBoss(s, d, i)) return i;
            return -1;
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        /// <summary>"Your Sapper" or "Their Sapper": both sides may have one, so a line always says whose.</summary>
        public static string Whose(GameDefs d, int def, int side, int me)
        {
            return (side == me ? "Your " : HudArt.Friend(side, me) ? "An ally's " : "Their ") + HudArt.ShortName(HeroName(d, def));
        }

        public static string HeroName(GameDefs d, int def)
        {
            return d.heroes != null && def >= 0 && def < d.heroes.Count ? d.heroes[def].name : "A hero";
        }

        void Raise(MatchEventKind kind, int side, int heroDef, string text, string sub, Vector3 at)
        {
            if (Raised != null) Raised(new MatchEvent { Kind = kind, Side = side, HeroDef = heroDef, Text = text, Sub = sub, At = at });
        }
    }
}
