using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>
    /// A campaign to and from a string: "key=value" lines, integers separated by commas. Everything in
    /// <see cref="CampaignState"/> is written, so a loaded campaign plays on exactly as the saved one would.
    /// The checksum is FNV-1a 64 over that text.
    /// </summary>
    public sealed partial class CampaignGame
    {
        public const int SaveVersion = 2;

        public string Save()
        {
            var s = State;
            var sb = new StringBuilder();
            Line(sb, "campaign", SaveVersion);
            Line(sb, "territories", TerritoryCount);
            Line(sb, "factions", FactionCount);
            Line(sb, "turn", s.Turn);
            Line(sb, "phase", (int)s.Phase);
            Line(sb, "player", s.Player);
            Line(sb, "rng", unchecked((int)s.Rng));
            Line(sb, "aiCursor", s.AiCursor);
            Line(sb, "winner", s.Winner);
            Line(sb, "owner", s.Owner);
            Line(sb, "fort", s.Fort);
            if (s.DiscoveredBy != null) Line(sb, "discovered", s.DiscoveredBy);
            if (s.DiscoveredOrder.Count > 0) Line(sb, "discoveredOrder", s.DiscoveredOrder.ToArray());
            for (int f = 0; f < s.Factions.Length; f++)
            {
                var x = s.Factions[f];
                Line(sb, "faction", f, x.Gold, x.Food, x.Alive ? 1 : 0, x.BuyGold, x.BuyWave, x.BuyBuilding, x.Helper, x.LostLately, x.Attacks, x.DealtTurn,
                    x.Sworn ? 1 : 0, x.Unity, x.AttackedTurn);
            }
            Line(sb, "relation", s.Relation);
            var st = new int[s.Stances.Length];
            for (int i = 0; i < st.Length; i++) st[i] = (int)s.Stances[i];
            Line(sb, "stance", st);
            Line(sb, "stanceTurn", s.StanceTurn);
            foreach (var m in s.Memories) Line(sb, "memory", m.Betrayals, m.Broken, m.WarsDeclared, m.Taken, m.Trades, m.Helped, m.Refused, m.LastBetrayal);
            foreach (var o in s.Offers)
            {
                var d = o.Deal;
                if (d == null) Line(sb, "offer", (int)o.Kind, o.From, o.Expires, 0);
                else Line(sb, "offer", (int)o.Kind, o.From, o.Expires, 1, d.GiveGold, d.GiveFood, d.AskGold, d.AskFood, d.GiveSpecial, d.AskSpecial);
            }
            foreach (var l in s.Leases) Line(sb, "lease", l.Territory, l.Faction, l.Until);
            if (s.Treasure != null) Line(sb, "treasure", s.Treasure);
            Line(sb, "story", s.ElderEntered ? 1 : 0, s.Dread, s.BannerUp ? 1 : 0, (int)s.Ending);
            Line(sb, "beats", s.Beats.ToArray());
            Line(sb, "difficulty", s.Difficulty);
            if (s.OwnStyle.Length > 0) sb.Append("own=").Append(s.OwnRace).Append('|').Append(s.OwnStyle).Append('|').Append(s.OwnName).Append('\n');
            if (s.Tries != null) Line(sb, "tries", s.Tries);
            if (s.Contests.Count > 0) Line(sb, "contests", s.Contests.ToArray());
            if (s.Intent != null) Line(sb, "intent", s.Intent);
            if (s.Blight != null) Line(sb, "blight", s.Blight);
            if (s.Heroes != null) Line(sb, "heroes", s.Heroes);
            if (s.Scars != null) Line(sb, "scars", s.Scars);
            if (s.DealSteps != null) { Line(sb, "deals", s.DealSteps); Line(sb, "dealTurns", s.DealTurns); }
            if (s.Pending != null)
            {
                var b = s.Pending;
                Line(sb, "battle", b.Territory, b.Seed, b.Attacker, b.Defender, b.PlayerAttacks ? 1 : 0, b.AttackerAlly, b.DefenderAlly);
                BonusLine(sb, "battleAttacker", b.AttackerBonus);
                BonusLine(sb, "battleDefender", b.DefenderBonus);
                sb.Append("battleModifiers=").Append(string.Join(",", b.Modifiers)).Append('\n');
                sb.Append("battleLayout=").Append(b.Layout).Append('\n');
                sb.Append("battleTwist=").Append(b.Tier).Append('|').Append(b.Weather).Append("||") // two empty places, once the map objective's and the house rules'
                    .Append('|').Append(b.EnemyRace).Append('|').Append(b.BotLevel).Append('\n');
                if (b.Final) Line(sb, "battleFinal", 1);
                if (b.Bargain) Line(sb, "battleBargain", 1);
                if (b.Rescue) Line(sb, "battleRescue", 1);
                if (b.Joined.Count > 0)
                {
                    sb.Append("battleJoined=");
                    for (int i = 0; i < b.Joined.Count; i++) sb.Append(i > 0 ? "," : "").Append(b.Joined[i]).Append(b.JoinedSworn[i] ? ":1" : ":0");
                    sb.Append('\n');
                }
            }
            foreach (var e in s.Events)
            {
                sb.Append("event=").Append(e.Turn).Append(',').Append((int)e.Kind).Append(',').Append(e.Faction).Append(',')
                    .Append(e.Other).Append(',').Append(e.Territory).Append(',').Append(e.Amount).Append(',').Append(e.Speaker)
                    .Append(',').Append(e.Quote).Append('\n');
            }
            return sb.ToString();
        }

        static void BonusLine(StringBuilder sb, string key, BattleBonus b)
        {
            sb.Append(key).Append('=').Append(b.StartGold).Append(',').Append(b.WavePercent);
            if (b.StartWood > 0) sb.Append(",wood:").Append(b.StartWood);
            if (b.StartStone > 0) sb.Append(",stone:").Append(b.StartStone);
            foreach (var id in b.FreeBuildings) sb.Append(',').Append(id);
            sb.Append('\n');
        }

        static void Line(StringBuilder sb, string key, params int[] v)
        {
            sb.Append(key).Append('=');
            for (int i = 0; i < v.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(v[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append('\n');
        }

        /// <summary>Reads a save made with <see cref="Save"/> against these defs. Throws FormatException on a bad save.</summary>
        public static CampaignGame Load(CampaignDefs defs, string text)
        {
            int n = defs.Factions.Count, t = defs.Territories.Count;
            var s = new CampaignState
            {
                Owner = new int[t], Fort = new int[t], DiscoveredBy = new int[t], Factions = new FactionState[n],
                Relation = new int[n * n], Stances = new Stance[n * n], StanceTurn = new int[n * n], Memories = new Memory[n * n],
            };
            for (int i = 0; i < t; i++) s.DiscoveredBy[i] = -1;
            s.Tries = new int[t];
            // A save from before the Elder Pact has fewer factions: its pair tables are read at their own size (sn)
            // and spread into this build's; the factions it lacks start as the data says they do.
            int sn = n;
            int[] relation = null, stances = null, stanceTurn = null;
            var memoryList = new List<Memory>();
            bool hasDifficulty = false, hasTreasure = false, hasStory = false;
            int memories = 0;
            BattleSetup battle = null;
            foreach (var raw in text.Split('\n'))
            {
                if (raw.Length == 0) continue;
                int eq = raw.IndexOf('=');
                if (eq < 0) throw new FormatException("campaign save: bad line " + raw);
                string key = raw.Substring(0, eq), val = raw.Substring(eq + 1);
                switch (key)
                {
                    case "campaign": if (Ints(val)[0] > SaveVersion) throw new FormatException("campaign save: newer version"); break;
                    case "territories": if (Ints(val)[0] != t) throw new FormatException("campaign save: territory count differs"); break;
                    case "factions": sn = Ints(val)[0]; if (sn > n || sn < 1) throw new FormatException("campaign save: faction count differs"); break;
                    case "turn": s.Turn = Ints(val)[0]; break;
                    case "phase": s.Phase = (CampaignPhase)Ints(val)[0]; break;
                    case "player": s.Player = Ints(val)[0]; break;
                    case "rng": s.Rng = unchecked((uint)Ints(val)[0]); break;
                    case "aiCursor": s.AiCursor = Ints(val)[0]; break;
                    case "winner": s.Winner = Ints(val)[0]; break;
                    case "owner": Fill(s.Owner, Ints(val)); break;
                    case "fort": Fill(s.Fort, Ints(val)); break;
                    case "discovered": Fill(s.DiscoveredBy, Ints(val)); break;
                    case "discoveredOrder": s.DiscoveredOrder.Clear(); foreach (int idx in Ints(val)) s.DiscoveredOrder.Add(idx); break;
                    case "faction":
                    {
                        var v = Ints(val);
                        s.Factions[v[0]] = new FactionState
                        {
                            Gold = v[1], Food = v[2], Alive = v[3] != 0, BuyGold = v[4], BuyWave = v[5], BuyBuilding = v[6],
                            Helper = v[7], LostLately = v[8], Attacks = v[9], DealtTurn = v[10],
                            Sworn = v.Length > 11 && v[11] != 0, Unity = v.Length > 12 ? v[12] : 0, AttackedTurn = v.Length > 13 ? v[13] : 0,
                        };
                        break;
                    }
                    case "relation": relation = Ints(val); Need(relation, sn * sn); break;
                    case "stance": stances = Ints(val); Need(stances, sn * sn); break;
                    case "stanceTurn": stanceTurn = Ints(val); Need(stanceTurn, sn * sn); break;
                    case "treasure": s.Treasure = new int[t]; Fill(s.Treasure, Ints(val)); hasTreasure = true; break;
                    case "story":
                    {
                        var v = Ints(val);
                        s.ElderEntered = v[0] != 0; s.Dread = v[1]; s.BannerUp = v[2] != 0; s.Ending = (Ending)v[3];
                        hasStory = true;
                        break;
                    }
                    case "beats": s.Beats.Clear(); foreach (int b in Ints(val)) s.Beats.Add(b); break;
                    case "contests": s.Contests.Clear(); foreach (int c in Ints(val)) s.Contests.Add(c); break;
                    case "difficulty": { int x = Ints(val)[0]; s.Difficulty = x < defs.Difficulties.Count ? x : -1; hasDifficulty = true; break; }
                    case "own":
                    {
                        var v = val.Split(new[] { '|' }, 3);
                        if (v.Length < 3) throw new FormatException("campaign save: bad own faction " + val);
                        s.OwnRace = v[0]; s.OwnStyle = v[1]; s.OwnName = v[2];
                        break;
                    }
                    case "tries": Fill(s.Tries, Ints(val)); break;
                    case "battleTwist":
                        if (battle != null)
                        {
                            var v = val.Split('|');
                            if (v.Length < 6) throw new FormatException("campaign save: bad battle twist " + val);
                            battle.Tier = Int(v[0]); battle.Weather = v[1].Length > 0 ? v[1] : null; battle.EnemyRace = v[4]; battle.BotLevel = v[5];
                        }
                        break;
                    case "intent": s.Intent = Ints(val); if (s.Intent.Length != n) s.Intent = null; break;
                    case "blight": s.Blight = Ints(val); if (s.Blight.Length != t) s.Blight = null; break;
                    case "deals": s.DealSteps = new int[t]; s.DealTurns = new int[t]; Fill(s.DealSteps, Ints(val)); break;
                    case "heroes": s.Heroes = new int[t]; Fill(s.Heroes, Ints(val)); break;
                    case "scars": s.Scars = new int[t]; Fill(s.Scars, Ints(val)); break;
                    case "dealTurns": if (s.DealTurns != null) Fill(s.DealTurns, Ints(val)); break;
                    case "battleBargain": if (battle != null) battle.Bargain = Ints(val)[0] != 0; break;
                    case "battleRescue": if (battle != null) battle.Rescue = Ints(val)[0] != 0; break;
                    case "battleFinal": if (battle != null) battle.Final = Ints(val)[0] != 0; break;
                    case "battleJoined":
                        if (battle != null && val.Length > 0)
                            foreach (var part in val.Split(','))
                            {
                                int colon = part.LastIndexOf(':');
                                battle.Joined.Add(colon < 0 ? part : part.Substring(0, colon));
                                battle.JoinedSworn.Add(colon < 0 || part.Substring(colon + 1) == "1");
                            }
                        break;
                    case "memory":
                    {
                        var v = Ints(val);
                        memories++;
                        memoryList.Add(new Memory
                        {
                            Betrayals = v[0], Broken = v[1], WarsDeclared = v[2], Taken = v[3], Trades = v[4], Helped = v[5], Refused = v[6], LastBetrayal = v[7],
                        });
                        break;
                    }
                    case "offer":
                    {
                        var v = Ints(val);
                        var o = new Offer { Kind = (OfferKind)v[0], From = v[1], Expires = v[2] };
                        if (v[3] != 0) o.Deal = new TradeDeal { GiveGold = v[4], GiveFood = v[5], AskGold = v[6], AskFood = v[7], GiveSpecial = v[8], AskSpecial = v[9] };
                        s.Offers.Add(o);
                        break;
                    }
                    case "lease": { var v = Ints(val); s.Leases.Add(new Lease { Territory = v[0], Faction = v[1], Until = v[2] }); break; }
                    case "battle":
                    {
                        var v = Ints(val);
                        battle = new BattleSetup
                        {
                            Territory = v[0], TerritoryId = defs.Territories[v[0]].Id, Seed = v[1], Attacker = v[2], Defender = v[3],
                            PlayerAttacks = v[4] != 0, AttackerAlly = v[5], DefenderAlly = v[6],
                            AttackerId = defs.Factions[v[2]].Id, DefenderId = v[3] >= 0 ? defs.Factions[v[3]].Id : "",
                            Weather = defs.Terrain(defs.Territories[v[0]].Terrain).Weather,
                        };
                        s.Pending = battle;
                        break;
                    }
                    case "battleAttacker": ReadBonus(battle, val, battle?.AttackerBonus); break;
                    case "battleDefender": ReadBonus(battle, val, battle?.DefenderBonus); break;
                    case "battleModifiers": if (battle != null && val.Length > 0) battle.Modifiers.AddRange(val.Split(',')); break;
                    case "battleLayout": if (battle != null) battle.Layout = val; break;
                    case "event":
                    {
                        var parts = val.Split(new[] { ',' }, 8);
                        if (parts.Length < 8) throw new FormatException("campaign save: bad event " + val);
                        s.Events.Add(new CampaignEvent
                        {
                            Turn = Int(parts[0]), Kind = (EventKind)Int(parts[1]), Faction = Int(parts[2]), Other = Int(parts[3]),
                            Territory = Int(parts[4]), Amount = Int(parts[5]), Speaker = Int(parts[6]), Quote = parts[7],
                        });
                        break;
                    }
                    default: break; // a key from a later version
                }
            }
            if (memories != sn * sn) throw new FormatException("campaign save: memories missing");
            if (relation == null || stances == null || stanceTurn == null) throw new FormatException("campaign save: relations missing");
            for (int i = 0; i < n * n; i++) s.Memories[i] = new Memory();
            for (int a = 0; a < sn; a++)
                for (int b = 0; b < sn; b++)
                {
                    s.Relation[a * n + b] = relation[a * sn + b];
                    s.Stances[a * n + b] = (Stance)stances[a * sn + b];
                    s.StanceTurn[a * n + b] = stanceTurn[a * sn + b];
                    s.Memories[a * n + b] = memoryList[a * sn + b];
                }
            for (int f = 0; f < sn; f++) if (s.Factions[f] == null) throw new FormatException("campaign save: faction " + f + " missing");
            for (int f = sn; f < n; f++)
                s.Factions[f] = new FactionState { Gold = defs.Rules.StartGold, Food = defs.Rules.StartFood, Alive = !defs.Factions[f].Elder };
            // A save from before the story: relics go to whoever found their regions, and the beats already passed are on record.
            if (!hasTreasure)
            {
                s.Treasure = new int[t];
                for (int i = 0; i < t; i++) s.Treasure[i] = defs.TreasureAt(i) != null ? s.DiscoveredBy[i] : -1;
            }
            if (!hasDifficulty) s.Difficulty = defs.DifficultyIndex(defs.Rules.SaveDifficulty); // a save from before they could be chosen
            if (s.Heroes == null) // a save from before heroes joined: those whose land the player holds are here to stay
                foreach (var h in defs.Heroes)
                    if (s.Owner[h.Index] == s.Player) { s.Heroes = s.Heroes ?? new int[t]; s.Heroes[h.Index] = 1; }
            var g = new CampaignGame(defs, s);
            if (!hasStory && g.Story)
            {
                s.Beats.Clear();
                s.Beats.Add((int)StoryBeat.Race);
                if (defs.StoryElves >= 0 && s.DiscoveredBy[defs.StoryElves] >= 0) s.Beats.Add((int)StoryBeat.Elves);
                if (defs.StoryHags >= 0 && s.DiscoveredBy[defs.StoryHags] >= 0) s.Beats.Add((int)StoryBeat.Hags);
                if (defs.StoryGlacians >= 0 && s.DiscoveredBy[defs.StoryGlacians] >= 0) s.Beats.Add((int)StoryBeat.Glacians);
            }
            if (battle != null) g.SetMission(battle); // always today's goal and twist
            if (s.Intent == null) g.PlanMarches(); // a save from before the rivals announced their marches
            return g;
        }

        static void ReadBonus(BattleSetup battle, string val, BattleBonus b)
        {
            if (battle == null || b == null) throw new FormatException("campaign save: bonus before battle");
            var parts = val.Split(',');
            b.StartGold = Int(parts[0]);
            b.WavePercent = Int(parts[1]);
            for (int i = 2; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("wood:", StringComparison.Ordinal)) b.StartWood = Int(parts[i].Substring(5));
                else if (parts[i].StartsWith("stone:", StringComparison.Ordinal)) b.StartStone = Int(parts[i].Substring(6));
                else b.FreeBuildings.Add(parts[i]);
            }
        }

        static int Int(string s) { return int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture); }

        static int[] Ints(string val)
        {
            if (val.Length == 0) return new int[0];
            var parts = val.Split(',');
            var r = new int[parts.Length];
            for (int i = 0; i < r.Length; i++) r[i] = Int(parts[i]);
            return r;
        }

        static void Need(int[] v, int n) { if (v.Length != n) throw new FormatException("campaign save: expected " + n + " values, got " + v.Length); }

        static void Fill(int[] into, int[] v)
        {
            Need(v, into.Length);
            Array.Copy(v, into, v.Length);
        }

        /// <summary>FNV-1a 64 over the save text: equal campaigns give equal checksums.</summary>
        public ulong Checksum()
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in Save())
            {
                h ^= (byte)c;
                h *= 1099511628211UL;
                h ^= (byte)(c >> 8);
                h *= 1099511628211UL;
            }
            return h;
        }
    }
}
