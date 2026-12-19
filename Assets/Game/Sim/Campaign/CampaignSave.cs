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
        public const int SaveVersion = 1;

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
                Line(sb, "faction", f, x.Gold, x.Food, x.Alive ? 1 : 0, x.BuyGold, x.BuyWave, x.BuyBuilding, x.Helper, x.LostLately, x.Attacks, x.DealtTurn);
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
            if (s.Pending != null)
            {
                var b = s.Pending;
                Line(sb, "battle", b.Territory, b.Seed, b.Attacker, b.Defender, b.PlayerAttacks ? 1 : 0, b.AttackerAlly, b.DefenderAlly);
                BonusLine(sb, "battleAttacker", b.AttackerBonus);
                BonusLine(sb, "battleDefender", b.DefenderBonus);
                sb.Append("battleModifiers=").Append(string.Join(",", b.Modifiers)).Append('\n');
                sb.Append("battleLayout=").Append(b.Layout).Append('\n');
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
                    case "factions": if (Ints(val)[0] != n) throw new FormatException("campaign save: faction count differs"); break;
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
                        };
                        break;
                    }
                    case "relation": Fill(s.Relation, Ints(val)); break;
                    case "stance": { var v = Ints(val); Need(v, s.Stances.Length); for (int i = 0; i < v.Length; i++) s.Stances[i] = (Stance)v[i]; break; }
                    case "stanceTurn": Fill(s.StanceTurn, Ints(val)); break;
                    case "memory":
                    {
                        var v = Ints(val);
                        s.Memories[memories++] = new Memory
                        {
                            Betrayals = v[0], Broken = v[1], WarsDeclared = v[2], Taken = v[3], Trades = v[4], Helped = v[5], Refused = v[6], LastBetrayal = v[7],
                        };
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
            if (memories != n * n) throw new FormatException("campaign save: memories missing");
            for (int f = 0; f < n; f++) if (s.Factions[f] == null) throw new FormatException("campaign save: faction " + f + " missing");
            return new CampaignGame(defs, s);
        }

        static void ReadBonus(BattleSetup battle, string val, BattleBonus b)
        {
            if (battle == null || b == null) throw new FormatException("campaign save: bonus before battle");
            var parts = val.Split(',');
            b.StartGold = Int(parts[0]);
            b.WavePercent = Int(parts[1]);
            for (int i = 2; i < parts.Length; i++) b.FreeBuildings.Add(parts[i]);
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
