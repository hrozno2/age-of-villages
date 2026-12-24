using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The match event log, one JSON object per line, each with its tick "t" and kind "e". It watches a
    /// <see cref="MatchSession"/>: the commands queued (either side), and after every tick what changed (buildings
    /// finished or destroyed, lane towers fallen, hero deaths, respawns, levels, recalls and abilities, waves, High noon
    /// steps, the end), plus a snapshot every minute of match time. It only reads the match, so play and the checksum are
    /// untouched, and a replayed save regenerates the same lines.
    /// </summary>
    public sealed class MatchLog
    {
        public const int SnapshotTicks = 600;

        /// <summary>How the match stood at every snapshot, for the short text of a sent log (the view's BugReport).</summary>
        public readonly List<MatchPoint> Run = new List<MatchPoint>();
        /// <summary>The game's last error in this match, in words fit to send; null when there was none. Set by the view.</summary>
        public string LastError;

        readonly MatchSession session;
        readonly Action<string> sink;
        readonly Dictionary<int, Building> known = new Dictionary<int, Building>();
        readonly Dictionary<int, bool> complete = new Dictionary<int, bool>();
        readonly List<int> gone = new List<int>();
        readonly HashSet<int> present = new HashSet<int>();
        HeroMode[] mode;
        int[] level, abilityCooldown, dealtAtSnapshot, countdown;
        // One column per HeroMode; sized from the enum so a new mode can never overrun it.
        static readonly int ModeCount = Enum.GetValues(typeof(HeroMode)).Length;
        int[,] modeTicks;
        readonly bool[] townOut = new bool[Sides.MaxSeats];
        int highNoon, lastUnitId, shopEvents, trainEvents, chatEvents;
        int frontierEvents; // content wave: the Night Freight, the Wheel and the storm answers
        int handEvents; // the Sheriff's Hand
        int strikeEvents, gusts; // weather mechanics round: lightning strikes and gusts already written
        bool weatherOn;
        int ruleEvents; // house rules
        int fightEvents; // objectives: big fights and the small events between them
        int[] feasts = new int[0]; // loss-feedback round: feasts held per side, as last seen
        bool ended;
        readonly GatherLog gatherLog = new GatherLog();
        readonly PlanLog planLog = new PlanLog(); // loop-town

        public MatchLog(MatchSession session, Action<string> sink)
        {
            this.session = session;
            this.sink = sink;
            var s = session.Match.State;
            int heroes = s.Heroes.Length;
            mode = new HeroMode[heroes]; level = new int[heroes]; abilityCooldown = new int[heroes]; dealtAtSnapshot = new int[heroes];
            modeTicks = new int[heroes, ModeCount];
            countdown = new int[s.Players.Length];
            for (int i = 0; i < heroes; i++) { mode[i] = s.Heroes[i].Mode; level[i] = s.Heroes[i].Level; }
            for (int p = 0; p < countdown.Length; p++) countdown[p] = s.Players[p].WaveCountdown;
            foreach (var b in s.Buildings) { known[b.Id] = b; complete[b.Id] = b.Complete; }
            lastUnitId = s.NextEntityId - 1;
            shopEvents = s.Shop != null ? s.Shop.Total : 0;
            trainEvents = s.Lane.Train.Total;
            chatEvents = s.Morale != null ? s.Morale.Chat.Count : 0;
            frontierEvents = s.Frontier.Total;
            handEvents = s.Hand.Total;
            strikeEvents = s.Storm.Total; gusts = s.Storm.Gusts; weatherOn = WeatherSystem.Active(s);
            ruleEvents = s.HouseRules.Total;
            fightEvents = s.Objective.Dropped + s.Objective.Events.Count;
            feasts = new int[s.Econ.Sides.Length];
            for (int p = 0; p < feasts.Length; p++) feasts[p] = s.Econ.Sides[p].Feasts;

            Emit(new Line(s.Tick, "start").S("layout", session.Layout.ToString()).N("seed", session.Seed)
                .N("teamSize", session.TeamSize).N("human", session.HumanPlayer));
            StartComps(s, session.Match.Defs);
            session.CommandQueued += OnCommand;
            session.Ticked += OnTicked;
        }

        // Comps: the comp drawn per side at the start; then each focus part met or lost, and each change of town focus.
        bool[][] compMet;
        int[] compFocus;

        void StartComps(MatchState s, GameDefs d)
        {
            compMet = new bool[s.Players.Length][];
            compFocus = new int[s.Players.Length];
            for (int p = 0; p < s.Players.Length; p++)
            {
                var side = TeamComps.Side(s, p);
                compMet[p] = side == null ? new bool[0] : (bool[])side.Met.Clone();
                compFocus[p] = side == null ? -1 : side.Focus;
                var comp = TeamComps.CompOf(s, d, p);
                if (comp == null) continue;
                var heroes = new List<string>();
                foreach (var h in comp.heroes) heroes.Add(h.hero);
                Emit(new Line(s.Tick, "comp").N("p", p).S("id", comp.id).S("name", comp.name).S("best", comp.best).S("worst", comp.worst)
                    .Raw("heroes", Strings(heroes)));
            }
        }

        void CompEvents(MatchState s, GameDefs d, int t)
        {
            for (int p = 0; p < s.Players.Length && p < compMet.Length; p++)
            {
                var side = TeamComps.Side(s, p);
                if (side == null || side.Comp < 0) continue;
                int k = 0;
                for (int f = 0; f < d.comps.focuses.Count; f++)
                    for (int i = 0; i < d.comps.focuses[f].parts.Count; i++, k++)
                    {
                        if (k >= side.Met.Length || k >= compMet[p].Length || side.Met[k] == compMet[p][k]) continue;
                        compMet[p][k] = side.Met[k];
                        Emit(new Line(t, side.Met[k] ? "want_met" : "want_lost").N("p", p).S("focus", d.comps.focuses[f].id)
                            .S("want", d.comps.focuses[f].parts[i].text));
                    }
                if (side.Focus != compFocus[p])
                {
                    compFocus[p] = side.Focus;
                    Emit(new Line(t, "focus").N("p", p).S("focus", side.Focus < 0 ? "none" : d.comps.focuses[side.Focus].id));
                }
            }
        }

        public void Detach()
        {
            session.CommandQueued -= OnCommand;
            session.Ticked -= OnTicked;
        }

        /// <summary>Adds a line from outside the simulation (save, load, an error); kind e, fields as given.</summary>
        public void Note(string kind, string key, string value)
        {
            Emit(new Line(session.Match.State.Tick, kind).S(key, value));
        }

        void Emit(Line l) { sink(l.ToString()); }

        void OnCommand(int tick, Command c)
        {
            bool human = c.Player == session.HumanPlayer;
            Emit(new Line(tick, "cmd").N("p", c.Player).S("by", human ? "human" : "bot").S("cmd", CommandText.Write(c)));
        }

        void OnTicked()
        {
            var m = session.Match;
            var s = m.State;
            var d = m.Defs;
            int t = s.Tick; // the tick just run ends here

            // Buildings: new ones, finished ones, destroyed ones.
            present.Clear();
            foreach (var b in s.Buildings)
            {
                present.Add(b.Id);
                if (!known.ContainsKey(b.Id)) { known[b.Id] = b; complete[b.Id] = b.Complete; if (!b.Complete) continue; }
                if (b.Complete && !complete[b.Id])
                {
                    complete[b.Id] = true;
                    Emit(new Line(t, "built").N("p", b.Owner).S("def", d.buildings[b.Def].id).N("id", b.Id));
                }
            }
            gone.Clear();
            foreach (var kv in known) if (!present.Contains(kv.Key)) gone.Add(kv.Key);
            gone.Sort();
            foreach (var id in gone)
            {
                var b = known[id];
                known.Remove(id); complete.Remove(id);
                var def = d.buildings[b.Def];
                if (def.laneTier == 1 || def.laneTier == 2)
                    Emit(new Line(t, "tower_fell").N("p", b.Owner).N("lane", b.Lane).N("tier", def.laneTier).N("id", id));
                else
                    Emit(new Line(t, "destroyed").N("p", b.Owner).S("def", def.id).N("id", id));
            }

            WallEvents(s, d, t);

            // Heroes.
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                if (h.Mode != mode[i])
                {
                    if (h.Mode == HeroMode.Dead)
                    {
                        // wiring: the hero index credited with the kill (-1: none, e.g. the train).
                        var credit = TeamSystem.Of(s, h);
                        int killer = credit != null ? credit.LastKiller : -1;
                        Emit(HeroLine(t, "hero_died", h, d).N("killer", killer));
                    }
                    else if (mode[i] == HeroMode.Dead) Emit(HeroLine(t, "hero_respawned", h, d));
                    if (h.Mode == HeroMode.Recall) Emit(HeroLine(t, "hero_recalled", h, d));
                    mode[i] = h.Mode;
                }
                if (h.Level > level[i]) { Emit(HeroLine(t, "hero_level", h, d).N("level", h.Level)); level[i] = h.Level; }
                if (i < s.Team.Heroes.Length)
                {
                    int cd = s.Team.Heroes[i].AbilityCooldown;
                    if (cd > abilityCooldown[i])
                    {
                        var def = d.heroes != null && h.Def < d.heroes.Count ? d.heroes[h.Def] : null;
                        Emit(HeroLine(t, "ability", h, d).S("kind", def != null && def.ability != null ? def.ability.kind : ""));
                    }
                    abilityCooldown[i] = cd;
                }
                modeTicks[i, (int)h.Mode]++;
            }

            SupportLines(s, d, t); // support round
            // Loss-feedback round: a feast began (food spent, heroes dead at the moment it began).
            for (int p = 0; p < feasts.Length && p < s.Econ.Sides.Length; p++)
            {
                if (s.Econ.Sides[p].Feasts <= feasts[p]) continue;
                feasts[p] = s.Econ.Sides[p].Feasts;
                int dead = 0;
                foreach (var h in s.Heroes) if (h.Owner == p && h.Mode == HeroMode.Dead) dead++;
                Emit(new Line(t, "feast").N("p", p).N("food", d.econ != null && d.econ.helps != null ? d.econ.helps.feastFood : 0).N("dead", dead));
            }

            // Waves: the countdown was reset this tick; the units are the new non-hero ones of that player.
            for (int p = 0; p < s.Players.Length; p++)
            {
                int now = s.Players[p].WaveCountdown;
                if (now > countdown[p])
                {
                    int size = 0; long food = 0, gold = 0;
                    foreach (var u in s.Units)
                    {
                        if (u.Id <= lastUnitId || u.IsHero || u.Owner != p) continue;
                        size++;
                        var ud = d.units[u.Def];
                        food += (long)ud.costFood * Board.Weight(d, u.Star);
                        gold += (long)ud.costGold * Board.Weight(d, u.Star);
                    }
                    Emit(new Line(t, "wave").N("p", p).N("size", size).L("food", food).L("gold", gold));
                }
                countdown[p] = now;
            }
            lastUnitId = s.NextEntityId - 1;

            gatherLog.Step(s, d, t, Emit);
            CompEvents(s, d, t);
            planLog.Step(s, d, t, Emit); // loop-town: likes, sidequests, sets, pairs
            // Hero Shop: crafts queued and finished, items bought (by whom, for how much), heroes who went without.
            var shopLog = s.Shop != null ? s.Shop.Events : null;
            if (shopLog != null && shopEvents < s.Shop.Dropped) shopEvents = s.Shop.Dropped;
            for (; shopLog != null && shopEvents < s.Shop.Total; shopEvents++)
            {
                var e = shopLog[shopEvents - s.Shop.Dropped];
                string item = d.shop != null && d.shop.items != null && e.Item >= 0 && e.Item < d.shop.items.Count ? d.shop.items[e.Item].id : "";
                switch (e.Kind)
                {
                    case ShopEventKind.Queued:
                        Emit(new Line(e.Tick, "craft_queued").N("p", e.Player).S("item", item).N("auto", e.Auto ? 1 : 0)); break;
                    case ShopEventKind.Finished:
                        Emit(new Line(e.Tick, "craft_finished").N("p", e.Player).S("item", item)); break;
                    case ShopEventKind.Scrapped:
                        Emit(new Line(e.Tick, "craft_scrapped").N("p", e.Player).S("item", item)); break;
                    case ShopEventKind.Bought:
                        Emit(HeroLine(e.Tick, "item_bought", Teams.At(s, e.Player, e.Hero), d).S("item", item).N("price", e.Gold)); break;
                    // Loop-shop round: batch hand-outs and the supply wagon.
                    case ShopEventKind.Delivered:
                        Emit(new Line(e.Tick, "supplies_delivered").N("p", e.Player).N("items", e.Count).N("wagon", e.ByWagon ? 1 : 0)); break;
                    case ShopEventKind.WagonSent:
                        Emit(new Line(e.Tick, "wagon_sent").N("p", e.Player).N("items", e.Count)); break;
                    case ShopEventKind.WagonLost:
                        Emit(new Line(e.Tick, "wagon_lost").N("p", e.Player)); break;
                    case ShopEventKind.WagonHome:
                        Emit(new Line(e.Tick, "wagon_home").N("p", e.Player)); break;
                    // Hero paths round: the pick and the signature's stages.
                    case ShopEventKind.PathAsked:
                        Emit(HeroLine(e.Tick, "path_asked", Teams.At(s, e.Player, e.Hero), d)); break;
                    case ShopEventKind.PathPicked:
                    case ShopEventKind.SignatureMark:
                    case ShopEventKind.SignatureFull:
                    {
                        var ph = Teams.At(s, e.Player, e.Hero);
                        var pd = ph != null ? BuildPaths.Get(d, ph.Def, e.Count) : null;
                        string kind = e.Kind == ShopEventKind.PathPicked ? "path_picked" : e.Kind == ShopEventKind.SignatureMark ? "signature_mark" : "signature_full";
                        var line = HeroLine(e.Tick, kind, ph, d).S("path", pd != null ? pd.id : "");
                        if (e.Kind == ShopEventKind.PathPicked) line.N("self", e.Auto ? 1 : 0);
                        Emit(line); break;
                    }
                    default:
                        Emit(HeroLine(e.Tick, "went_without", Teams.At(s, e.Player, e.Hero), d).S("item", item)); break;
                }
            }

            // The Badlands train: warnings, runs, and each tick's hits with their victims (no one is credited).
            var train = s.Lane.Train;
            var trainLog = train.Events;
            StringBuilder victims = null;
            int hitTick = -1;
            if (trainEvents < train.Dropped) trainEvents = train.Dropped;
            for (; trainEvents < train.Total; trainEvents++)
            {
                var e = trainLog[trainEvents - train.Dropped];
                if (e.Kind == TrainEventKind.Warning) Emit(new Line(e.Tick, "train_warning").N("dir", e.Dir).N("runAt", s.Lane.Train.NextRun));
                else if (e.Kind == TrainEventKind.Run) Emit(new Line(e.Tick, "train_run").N("dir", e.Dir));
                else if (e.Kind == TrainEventKind.Hit)
                {
                    if (victims == null) victims = new StringBuilder("[");
                    else victims.Append(',');
                    hitTick = e.Tick;
                    var hs = e.HeroIndex >= 0 && e.HeroIndex < s.Heroes.Length ? s.Heroes[e.HeroIndex] : null;
                    var v = new Line(-1, null).N("p", e.Owner).N("id", e.UnitId).N("hero", hs != null ? hs.Slot : -1)
                        .N("dmg", e.Damage).N("killed", e.Killed ? 1 : 0);
                    if (hs != null) v.S("name", d.heroes != null && hs.Def < d.heroes.Count ? d.heroes[hs.Def].name : "");
                    victims.Append(v.ToString());
                }
            }
            if (victims != null) Emit(new Line(hitTick, "train_hit").Raw("victims", victims.Append(']').ToString()));
            // Morale: every chat line, with what it was about and the hero's morale after it.
            var chat = s.Morale != null ? s.Morale.Chat : null;
            for (; chat != null && chatEvents < chat.Count; chatEvents++)
            {
                var e = chat[chatEvents];
                var h = Teams.At(s, e.Player, e.Hero);
                var mh = MoraleSystem.Of(s, h);
                Emit(HeroLine(e.Tick, "chat", h, d).S("event", e.Event.ToString()).N("morale", mh != null ? mh.Morale : 0)
                    .S("text", ScriptedChatVoice.Instance.Text(s, d, e)));
            }

            WeatherLines(s, t);
            HouseRuleLines(s);
            FightLines(s);
            FrontierLines(s, d);
            HandLines(s);

            int noon = LaneSystem.HighNoonSteps(s, d);
            if (noon > highNoon) { highNoon = noon; Emit(new Line(t, "high_noon").N("step", noon)); }

            // The final battle: every town that falls, by whichever way.
            for (int p = 0; SeatSystem.Active(s) && p < s.Players.Length; p++)
                if (!townOut[p] && SeatSystem.IsOut(s, p)) { townOut[p] = true; Emit(new Line(t, "town_out").N("player", p).S("reason", s.Players[p].Resigned ? "resigned" : "town hall fell")); }

            if (s.Winner != Winner.None && !ended)
            {
                ended = true;
                string reason = s.Lane.Sundown ? "sundown" : SeatSystem.Active(s) ? "one team left"
                    : s.Players[0].Resigned ? "p0 resigned" : s.Players[1].Resigned ? "p1 resigned" : "town hall fell";
                Snapshot(s, d, t);
                Emit(new Line(t, "end").S("winner", s.Winner.ToString()).S("reason", reason));
                return;
            }
            if (t % SnapshotTicks == 0) Snapshot(s, d, t);
        }

        // Objectives: each round announced (with how many each side sends), started and settled, its rewards, and the small events.
        void FightLines(MatchState s)
        {
            var st = s.Objective;
            var defs = ObjectiveDefs.Shipped;
            if (!st.On || defs == null) return;
            if (fightEvents < st.Dropped) fightEvents = st.Dropped;
            for (; fightEvents < st.Dropped + st.Events.Count; fightEvents++)
            {
                var e = st.Events[fightEvents - st.Dropped];
                bool small = e.Kind == ObjectiveEventKind.EventStart || e.Kind == ObjectiveEventKind.EventEnd;
                string id = small ? (e.Value >= 0 && e.Value < defs.events.kinds.Count ? defs.events.kinds[e.Value].id : "")
                    : e.Objective >= 0 && e.Objective < defs.objectives.Count ? defs.objectives[e.Objective].id : "";
                var line = new Line(e.Tick, small ? "small_event" : "big_fight").S("event", e.Kind.ToString()).S("id", id).N("round", e.Round).N("p", e.Player)
                    .N("value", e.Value).N("x", e.Pos.X / Geo.Tile).N("y", e.Pos.Y / Geo.Tile);
                if (e.Kind == ObjectiveEventKind.Start) line.N("sent0", Bits(st.Sent[0])).N("sent1", Bits(st.Sent[1]));
                Emit(line);
            }
        }

        static int Bits(int v) { int n = 0; for (; v != 0; v &= v - 1) n++; return n; }

        // The Sheriff's Hand: every use with what it did, and every blast with whom it hit.
        void HandLines(MatchState s)
        {
            var st = s.Hand;
            if (handEvents < st.Dropped) handEvents = st.Dropped;
            for (; handEvents < st.Total; handEvents++)
            {
                var e = st.Events[handEvents - st.Dropped];
                var line = e.Kind == HandEventKind.Blast
                    ? new Line(e.Tick, "hand_blast").N("p", e.Player).N("heroes", e.Heroes).N("fighters", e.Amount).N("killed", e.Killed)
                    : new Line(e.Tick, "hand").N("p", e.Player).S("power", e.Power.ToString()).N("hero", e.Hero).N("heroes", e.Heroes).N("amount", e.Amount);
                Emit(line.N("x", e.At.X / Geo.Tile).N("y", e.At.Y / Geo.Tile));
            }
        }

        // House rules: every sack dropped, picked up, banked and lost; every bounty posted, torn down and claimed; every free step used.
        void HouseRuleLines(MatchState s)
        {
            var st = s.HouseRules;
            if (ruleEvents < st.Dropped) ruleEvents = st.Dropped;
            for (; ruleEvents < st.Total; ruleEvents++)
            {
                var e = st.Events[ruleEvents - st.Dropped];
                Emit(new Line(e.Tick, "house_rule").S("event", e.Kind.ToString()).N("p", e.Player).N("hero", e.Hero).N("gold", e.Gold)
                    .N("x", e.At.X / Geo.Tile).N("y", e.At.Y / Geo.Tile));
            }
        }

        // Weather mechanics round: the weather coming on and passing, each gust's direction, and every lightning
        // strike with where it fell (tile), its radius in milli-tiles and what it hit.
        void WeatherLines(MatchState s, int t)
        {
            if (s.Weather == null) return;
            bool on = WeatherSystem.Active(s);
            if (on != weatherOn)
            {
                weatherOn = on;
                Emit(new Line(t, on ? "weather_on" : "weather_off").S("weather", s.Weather.id));
            }
            var st = s.Storm;
            if (st.Gusts != gusts)
            {
                gusts = st.Gusts;
                Emit(new Line(t, "gust").N("dir", st.WindDir).N("x", WeatherSystem.WindX(s)).N("y", WeatherSystem.WindY(s)).N("push", s.Weather.windPush));
            }
            if (strikeEvents < st.Dropped) strikeEvents = st.Dropped;
            for (; strikeEvents < st.Total; strikeEvents++)
            {
                var e = st.Events[strikeEvents - st.Dropped];
                Emit(new Line(e.Tick, "lightning").N("x", e.X / Geo.Tile).N("y", e.Y / Geo.Tile).N("radius", e.Radius)
                    .N("units", e.Units).N("killed", e.Killed).N("buildings", e.Buildings));
            }
        }

        // Content wave: one line per event ("night_freight", "switch", "wheel", "rod", ...); who it was about in p, the lane in lane.
        void FrontierLines(MatchState s, GameDefs d)
        {
            var st = s.Frontier;
            if (frontierEvents < st.Dropped) frontierEvents = st.Dropped;
            for (; frontierEvents < st.Total; frontierEvents++)
            {
                var e = st.Events[frontierEvents - st.Dropped];
                switch (e.Kind)
                {
                    case FrontierEventKind.FreightWarning: Emit(new Line(e.Tick, "freight_warning").N("lane", e.Lane).N("thrower", e.Player)); break;
                    case FrontierEventKind.FreightRun: Emit(new Line(e.Tick, "freight_run").N("lane", e.Lane).N("thrower", e.Player)); break;
                    case FrontierEventKind.FreightHit: Emit(new Line(e.Tick, "freight_hit").N("p", e.Player).N("lane", e.Lane).N("hero", e.A).N("killed", e.B)); break;
                    case FrontierEventKind.SwitchThrown: Emit(new Line(e.Tick, "switch_thrown").N("p", e.Player).N("lane", e.Lane)); break;
                    case FrontierEventKind.RodStruck: Emit(new Line(e.Tick, "rod_struck").N("p", e.Player).N("lane", e.Lane).N("x", e.A).N("y", e.B)); break;
                    case FrontierEventKind.ChargedWave: Emit(new Line(e.Tick, "charged_wave").N("p", e.Player).N("lane", e.Lane)); break;
                    case FrontierEventKind.PowderBlast: break; // one per fallen fighter: the deaths are in the log already
                    case FrontierEventKind.WellUsed: Emit(new Line(e.Tick, "well_used").N("p", e.Player).N("hero", e.Lane).S("well", d.buildings[e.B].id)); break;
                    case FrontierEventKind.BottleDrunk: Emit(new Line(e.Tick, "bottle_drunk").N("p", e.Player).N("hero", e.Lane)); break;
                    case FrontierEventKind.BrigadeHired: Emit(new Line(e.Tick, "brigade_hired").N("p", e.Player)); break;
                    default:
                        var w = WheelSystem.Words(d, e.A);
                        Emit(new Line(e.Tick, e.Kind == FrontierEventKind.WheelDrawn ? "wheel_drawn" : "wheel_ended").N("p", e.Player).S("event", w != null ? w.id : ""));
                        break;
                }
            }
        }

        // Walls round: "sealed" when a town's ring closes, "breach" when a closed ring opens (a piece fell or was lost).
        readonly bool[] ringClosed = new bool[Sides.MaxSeats];

        void WallEvents(MatchState s, GameDefs d, int t)
        {
            if (!Walls.Active(s)) return;
            for (int p = 0; p < ringClosed.Length && p < s.Players.Length; p++)
            {
                bool now = Walls.Enclosed(s, d, p);
                if (now != ringClosed[p]) Emit(new Line(t, now ? "sealed" : "breach").N("p", p));
                ringClosed[p] = now;
            }
        }

        // Support round: a support building finished (with its focus), a team call issued (with how many heroes
        // answered), a Chapel topping a hero's grit up to full.
        readonly HashSet<int> supportBuilt = new HashSet<int>();
        int[] callsSeen, refillsSeen;

        void SupportLines(MatchState s, GameDefs d, int t)
        {
            if (s.Support == null) return;
            foreach (var b in s.Buildings)
            {
                var def = d.buildings[b.Def];
                if (!b.Complete || !SupportSystem.IsSupport(d, b.Def) || !supportBuilt.Add(b.Id)) continue;
                Emit(new Line(t, "support_built").N("p", b.Owner).S("def", def.id).S("focus", def.focus).N("id", b.Id));
            }
            var sides = s.Support.Sides;
            if (callsSeen == null || callsSeen.Length != sides.Length) callsSeen = new int[sides.Length];
            for (int p = 0; p < sides.Length; p++)
            {
                if (sides[p].CallsIssued == callsSeen[p]) continue;
                callsSeen[p] = sides[p].CallsIssued;
                var kind = sides[p].Call > 0 ? ((TeamCallKind)(sides[p].Call - 1)).ToString() : "";
                Emit(new Line(t, "call").N("p", p).S("call", kind).N("lane", sides[p].CallLane).N("answered", sides[p].LastAnswered));
            }
            var heroes = s.Support.Heroes;
            if (refillsSeen == null || refillsSeen.Length != heroes.Length) refillsSeen = new int[heroes.Length];
            for (int i = 0; i < heroes.Length && i < s.Heroes.Length; i++)
            {
                if (heroes[i].Refills == refillsSeen[i]) continue;
                refillsSeen[i] = heroes[i].Refills;
                Emit(HeroLine(t, "grit_refill", s.Heroes[i], d));
            }
        }

        static Line HeroLine(int t, string kind, HeroState h, GameDefs d)
        {
            return new Line(t, kind).N("p", h.Owner).N("hero", h.Slot).S("name", d.heroes != null && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "");
        }

        void Snapshot(MatchState s, GameDefs d, int t)
        {
            Run.Add(MatchPoint.Of(s, d));
            var line = new Line(t, "snapshot");
            var players = new StringBuilder("[");
            for (int p = 0; p < s.Players.Length; p++)
            {
                var pl = s.Players[p];
                int workers = 0, buildings = 0, structure = 0;
                var towers = new int[Math.Max(1, Lanes.Count(s.Map))];
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != p) continue;
                    var def = d.buildings[b.Def];
                    workers += b.Workers;
                    if (def.laneTier > 0) structure += Math.Max(0, b.Hp);
                    if ((def.laneTier == 1 || def.laneTier == 2) && b.Hp > 0 && b.Lane >= 0 && b.Lane < towers.Length) towers[b.Lane]++;
                    if (def.laneTier == 0 && b.Complete) buildings++;
                }
                var tech = s.Tech.Players != null && p < s.Tech.Players.Length ? s.Tech.Players[p] : null;
                var research = new List<string>();
                if (tech != null && tech.Done != null && d.tech != null && d.tech.research != null)
                    for (int i = 0; i < tech.Done.Length && i < d.tech.research.Count; i++) if (tech.Done[i]) research.Add(d.tech.research[i].id);
                var board = new List<string>();
                for (int i = 0; i < pl.BoardSlots.Length; i++)
                    if (pl.BoardSlots[i] >= 0) board.Add(d.units[pl.BoardSlots[i]].id + "*" + Board.Star(s, p, i));
                var o = new Line(-1, null)
                    .N("p", p).N("food", pl.Food / 1000).N("wood", pl.Wood / 1000).N("gold", pl.Gold / 1000)
                    .L("foodRate", EconomySystem.RatePerMinute(s, d, p, "Food") / 1000)
                    .L("woodRate", EconomySystem.RatePerMinute(s, d, p, "Wood") / 1000)
                    .L("goldRate", EconomySystem.RatePerMinute(s, d, p, "Gold") / 1000)
                    .N("people", pl.Population).N("housing", pl.PopulationCap).N("workers", workers).N("enlisted", pl.Enlisted)
                    .N("buildings", buildings).N("hallTier", tech != null ? tech.HallTier : 1)
                    .Raw("research", Strings(research)).Raw("board", Strings(board)).Raw("towers", Ints(towers))
                    .N("structureHp", structure);
                if (p > 0) players.Append(',');
                players.Append(o.ToString());
            }
            players.Append(']');
            line.Raw("players", players.ToString());

            var heroes = new StringBuilder("[");
            for (int i = 0; i < s.Heroes.Length; i++)
            {
                var h = s.Heroes[i];
                var u = HeroSystem.HeroUnit(s, h);
                int dealt = i < s.Team.Heroes.Length ? s.Team.Heroes[i].Dealt : 0;
                var share = new StringBuilder("{");
                int total = 0;
                for (int k = 0; k < ModeCount; k++) total += modeTicks[i, k];
                bool first = true;
                for (int k = 0; k < ModeCount; k++)
                {
                    if (modeTicks[i, k] == 0) continue;
                    if (!first) share.Append(',');
                    first = false;
                    share.Append('"').Append(((HeroMode)k).ToString()).Append("\":").Append((modeTicks[i, k] * 100 / Math.Max(1, total)).ToString(CultureInfo.InvariantCulture));
                    modeTicks[i, k] = 0;
                }
                share.Append('}');
                var o = new Line(-1, null).N("p", h.Owner).N("hero", h.Slot).S("name", d.heroes != null && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "")
                    .N("level", h.Level).N("hp", u != null ? u.Hp : 0).N("gold", h.Purse / 1000).N("lane", h.Lane).S("mode", h.Mode.ToString())
                    .N("items", h.Items.Count)
                    .N("morale", MoraleSystem.Of(s, h) != null ? MoraleSystem.Of(s, h).Morale : 0)
                    .S("personality", MoraleSystem.PersonalityOf(s, d, h) != null ? MoraleSystem.PersonalityOf(s, d, h).name : "")
                    .N("asked", MoraleSystem.Of(s, h) != null ? MoraleSystem.Of(s, h).Asked : 0)
                    .N("met", MoraleSystem.Of(s, h) != null ? MoraleSystem.Of(s, h).Met : 0)
                    .N("ignored", MoraleSystem.Of(s, h) != null ? MoraleSystem.Of(s, h).Ignored : 0)
                    .Raw("modeShare", share.ToString()).N("dealt", dealt - dealtAtSnapshot[i]);
                dealtAtSnapshot[i] = dealt;
                if (i > 0) heroes.Append(',');
                heroes.Append(o.ToString());
            }
            heroes.Append(']');
            line.Raw("heroes", heroes.ToString());
            Emit(line);
        }

        static string Strings(List<string> list)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); sb.Append(Line.Quote(list[i])); }
            return sb.Append(']').ToString();
        }

        static string Ints(int[] a)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < a.Length; i++) { if (i > 0) sb.Append(','); sb.Append(a[i].ToString(CultureInfo.InvariantCulture)); }
            return sb.Append(']').ToString();
        }

        /// <summary>One JSON object built field by field.</summary>
        public sealed class Line
        {
            readonly StringBuilder sb = new StringBuilder("{");
            bool any;

            public Line(int tick, string kind)
            {
                if (tick >= 0) N("t", tick);
                if (kind != null) S("e", kind);
            }

            Line Key(string k) { if (any) sb.Append(','); any = true; sb.Append('"').Append(k).Append("\":"); return this; }
            public Line N(string k, int v) { Key(k).sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
            public Line L(string k, long v) { Key(k).sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
            public Line S(string k, string v) { Key(k).sb.Append(Quote(v)); return this; }
            public Line Raw(string k, string json) { Key(k).sb.Append(json); return this; }
            public override string ToString() { return sb.ToString() + "}"; }

            public static string Quote(string v)
            {
                var q = new StringBuilder("\"");
                foreach (char c in v ?? "")
                {
                    if (c == '"' || c == '\\') q.Append('\\').Append(c);
                    else if (c < ' ') q.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else q.Append(c);
                }
                return q.Append('"').ToString();
            }
        }
    }
}
