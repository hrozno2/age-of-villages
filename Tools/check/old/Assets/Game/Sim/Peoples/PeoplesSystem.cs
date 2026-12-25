using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Which signature mechanic a player's people has.</summary>
    public enum PeopleKind : byte { None, Supply, Ruckus }

    /// <summary>Why a town ability cannot be used now.</summary>
    public enum PeoplesResult : byte { Ok, Off, NoDepot, Cooldown, CannotAfford, NoLane }

    /// <summary>Humans' town ability: send the Armoured Freight down lane Lane (see <see cref="SupplyLine.CheckFreight"/>).</summary>
    public sealed class CallFreight : Command
    {
        public int Lane;
    }

    /// <summary>The peoples round's mutable state. Nothing of it is in the checksum until a mechanic is in use.</summary>
    public sealed class PeoplesState
    {
        /// <summary>Per player, its people's mechanic (a <see cref="PeopleKind"/>); empty without a peoples block.</summary>
        public int[] Kind = new int[0];
        /// <summary>Per player, whether the setup named its race (a bot builds the Depot only then, so a match set up without races plays as before).</summary>
        public bool[] Named = new bool[0];
        public RuckusState Ruckus = new RuckusState();
        public SupplyState Supply = new SupplyState();
        // The defs' indexes of the Depot and the slung post; -2 until looked up.
        [NotSaved] internal int DepotDef = -2, SlingDef = -2;
    }

    /// <summary>
    /// Peoples round: one signature mechanic per people, on top of the race's small trait. Humans (and players with
    /// no race): the Supply Line (<see cref="SupplyLine"/>), which does nothing until a Freight Depot is placed.
    /// Orcs: the Ruckus (<see cref="RuckusSystem"/>), always on for an orc town. A match with no orc and no Depot
    /// plays exactly as before and adds nothing to the checksum.
    /// </summary>
    public static class PeoplesSystem
    {
        /// <summary>Called at the end of CreateState, after the races are known.</summary>
        public static void Init(MatchState s, GameDefs d, MatchSetup setup)
        {
            var st = s.Peoples = new PeoplesState();
            var r = d.peoples;
            if (r == null) return;
            if (r.supply != null && r.supply.building != null && DefIndex.Building(d, r.supply.building.id) < 0) d.buildings.Add(r.supply.building);
            if (r.ruckus != null && r.ruckus.sling != null && r.ruckus.sling.building != null && DefIndex.Building(d, r.ruckus.sling.building.id) < 0)
                d.buildings.Add(r.ruckus.sling.building);
            // The town plan counted the building defs before these two were added; a save is read back over a new match
            // array for array, so its tally must have the full length from the start.
            if (s.Plan != null && s.Plan.Owned != null && s.Plan.Owned.Length > 0 && s.Plan.Owned.Length != d.buildings.Count) s.Plan.Owned = new int[d.buildings.Count];
            int n = s.Players.Length;
            st.Kind = new int[n];
            st.Named = new bool[n];
            for (int p = 0; p < n; p++)
            {
                string id = setup != null && setup.Races != null && p < setup.Races.Length ? setup.Races[p] : null;
                st.Named[p] = !string.IsNullOrEmpty(id);
                if (r.ruckus != null && st.Named[p] && id == r.ruckus.race) st.Kind[p] = (int)PeopleKind.Ruckus;
                else if (r.supply != null && (!st.Named[p] || id == r.supply.race)) st.Kind[p] = (int)PeopleKind.Supply;
            }
            RuckusSystem.Init(s, d);
            SupplyLine.Init(s, d);
        }

        /// <summary>The player's mechanic.</summary>
        public static PeopleKind Kind(MatchState s, int player)
        {
            var k = s.Peoples.Kind;
            return player >= 0 && player < k.Length ? (PeopleKind)k[player] : PeopleKind.None;
        }

        /// <summary>Whether the setup named the player's race.</summary>
        public static bool Named(MatchState s, int player)
        {
            var n = s.Peoples.Named;
            return player >= 0 && player < n.Length && n[player];
        }

        /// <summary>The defs' index of the Freight Depot, or -1.</summary>
        public static int DepotDef(MatchState s, GameDefs d)
        {
            var st = s.Peoples;
            if (st.DepotDef == -2) st.DepotDef = d.peoples != null && d.peoples.supply != null && d.peoples.supply.building != null ? DefIndex.Building(d, d.peoples.supply.building.id) : -1;
            return st.DepotDef;
        }

        /// <summary>The defs' index of the slung post, or -1.</summary>
        public static int SlingDef(MatchState s, GameDefs d)
        {
            var st = s.Peoples;
            if (st.SlingDef == -2)
                st.SlingDef = d.peoples != null && d.peoples.ruckus != null && d.peoples.ruckus.sling != null && d.peoples.ruckus.sling.building != null
                    ? DefIndex.Building(d, d.peoples.ruckus.sling.building.id) : -1;
            return st.SlingDef;
        }

        /// <summary>Whether the build bar offers this building to the player: the Depot to Supply Line towns, the sling to Ruckus towns, everything else to all.</summary>
        public static bool Offered(MatchState s, GameDefs d, int player, int def)
        {
            if (def == DepotDef(s, d)) return Kind(s, player) == PeopleKind.Supply;
            if (def == Bargains.LedgerDef(s, d)) return Bargains.Plays(s, player); // Hag Covens
            if (def == SlingDef(s, d)) return Kind(s, player) == PeopleKind.Ruckus && s.Lane.Camps.Length > 0;
            return true;
        }

        /// <summary>Placement's question, asked once the site is known to lie on the map.</summary>
        internal static PlacementResult CheckPlace(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            if (!Offered(s, d, player, def)) return PlacementResult.UnknownBuilding;
            if (def == Bargains.LedgerDef(s, d) && Bargains.HasLedger(s, d, player)) return PlacementResult.LedgerCap; // Hag Covens
            return def == SlingDef(s, d) ? RuckusSystem.CheckSling(s, d, player, origin) : PlacementResult.Ok;
        }

        /// <summary>A slung post lands outside the town: no build zone, and the builder never walks to it.</summary>
        internal static bool SkipsZone(MatchState s, GameDefs d, int def) { return def >= 0 && def == SlingDef(s, d); }

        /// <summary>
        /// A building was just paid for and made (not yet in the list). A Depot is counted, which turns the Supply
        /// Line on; a slung post is finished on the spot. True when the building needs no builder.
        /// </summary>
        internal static bool Placed(MatchState s, GameDefs d, Building b)
        {
            if (b.Def == DepotDef(s, d)) { s.Peoples.Supply.Depots++; return false; }
            if (b.Def != SlingDef(s, d)) return false;
            RuckusSystem.Slung(s, d, b);
            return true;
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (c is CallFreight f) { SupplyLine.Call(s, d, c.Player, f.Lane); return true; }
            return false;
        }

        public static void Step(MatchState s, GameDefs d)
        {
            RuckusSystem.Step(s, d);
            SupplyLine.Step(s, d);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            RuckusSystem.Checksum(s, ref h);
            SupplyLine.Checksum(s, ref h);
        }

        /// <summary>The mechanic's name and what it does, with the data's numbers, for the race's card and the HUD; false for a race without one.</summary>
        public static bool Describe(GameDefs d, string raceId, out string name, out string text)
        {
            name = text = "";
            var r = d != null ? d.peoples : null;
            if (r == null) return false;
            if (r.ruckus != null && raceId == r.ruckus.race)
            {
                var k = r.ruckus;
                name = k.name;
                text = "Fighting fills a town meter. From " + k.buildAt + ": builder +" + k.buildPercent + "%. At " + k.roarAt
                    + " the town roars: fighters attack " + k.attackSpeedPercent + "% faster and heroes "
                    + (k.roarRetreatPercent == 0 ? "fight on at low health" : "turn back later") + "."
                    + (k.sling != null ? " Ability: " + k.sling.name + ", a ready-built guard post thrown beside a camp." : "");
                return true;
            }
            if (r.supply != null && (string.IsNullOrEmpty(raceId) || raceId == r.supply.race))
            {
                var k = r.supply;
                name = k.name;
                text = "A " + (k.building != null ? k.building.name : "Depot") + " lays roads to training and hero buildings within " + k.roadReach
                    + " tiles: their fighters get +" + k.fighterPercent + "% health and damage, heroes come back " + k.respawnPercent
                    + "% sooner. An enemy on a road cuts it."
                    + (k.freight != null ? " Ability: " + k.freight.name + ", a freight run down a lane." : "");
                return true;
            }
            return false;
        }

        /// <summary>The building with this id, or null.</summary>
        internal static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        internal static void Add(ref Match.Fnv h, List<int> list)
        {
            h.Add(list.Count);
            for (int i = 0; i < list.Count; i++) h.Add(list[i]);
        }
    }
}
