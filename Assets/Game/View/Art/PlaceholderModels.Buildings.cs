using UnityEngine;

namespace AgeOfVillages.View
{
    public static partial class PlaceholderModels
    {
        static Spec BuildBuilding(string id, int owner) { return BuildBuilding(id, owner, null); }

        // Buildings lane: with a skin (FactionLook), the skin may draw its own shape and adds its dressing; with none
        // the model is the plain shared one (placement ghosts, menu shots).
        static Spec BuildBuilding(string id, int owner, string skin)
        {
            if (id.StartsWith(Sim.Lattice.EchoPrefix, System.StringComparison.Ordinal)) return EchoBuilding(id, owner, skin); // Ancient Elves: a recalled tower
            body.Clear();
            glow.Clear();
            lit.Clear();
            life = new LifeSpec();
            side = owner;
            doorX = 0f;
            var s = new Spec();
            var team = Swatches.Team(owner);
            var fp = new Vector2(2, 2);
            float h = 1.3f;
            // Races round: the owner's people repaint the shape's materials while it is built, then reshape and crown it.
            string race = RaceLooks(id) ? BuildingRace(owner) : "";
            body.Remap = RaceRemap(race);
            BeginLook(id, owner, skin); // the build board (BoardLooks): its paint, and its roofs from here on
            if (SkinShape(s, id, skin, team, ref fp, ref h))
            {
                Ground(fp, Seed(id));
                SkinDressing(s, id, skin, fp, h, team);
                RaceLook(s, race, fp, ref h);
                DressByLook(s, id, owner, fp, race, ref h);
                return Finish(s, id, fp, h, true);
            }
            switch (id)
            {
                // Art direction: three halls, one per tier (PlaceholderModels.Hall.cs).
                case "townhall": case "townhall2": case "townhall3": fp = new Vector2(3, 3); h = TownHall(s, team, HallTierOf(id)); break;
                case "house": House(s, team); h = 2.2f; break;
                case "farm": Farm(s, team); h = 1.2f; break;
                case "homestead": Homestead(s, team); h = 1.5f; break;
                case "windmill": Windmill(s, team); fp = new Vector2(1, 1); h = 3.5f; break;
                case "sawmill": Sawmill(s, team); h = 2.0f; break;
                case "lumbercamp": LumberCamp(s, team); h = 1.5f; break;
                case "goldmine": GoldMine(s, team); h = 2.3f; break;
                case "mine": MineCamp(s, team); h = 1.7f; break;
                // the core game's stone and its camps' helpers (PlaceholderModels.Stone.cs)
                case "quarry": QuarryCamp(s, team); h = 2.9f; break;
                case "timbermill": HelperSaw(s, team); fp = new Vector2(1, 1); h = 1.6f; break;
                case "oremill": HelperStamps(s, team); fp = new Vector2(1, 1); h = 1.6f; break;
                case "stonecutter": HelperStone(s, team); fp = new Vector2(1, 1); h = 1.6f; break;
                case "saloon": Saloon(s, team); h = 2.5f; break;
                case "generator": Generator(s, team); h = 2.7f; break;
                case "smithy": Smithy(s, team); h = 2.1f; break;
                case "sheriff": Sheriff(s, team); h = 2.3f; break;
                case "range": ShootingRange(s, team); h = 1.5f; break;
                case "stable": Stable(s, team); fp = new Vector2(3, 2); h = 2.1f; break;
                case "teslaworkshop": TeslaWorkshop(s, team); h = 2.1f; break;
                case "watchtower": Watchtower(s, team); RifleTurret(1.95f, 0.75f); fp = new Vector2(1, 1); h = 3.3f; break;
                case "gatlingtower": GatlingTower(s, team); fp = new Vector2(1, 1); h = 2.9f; break;
                case "sharpshootertower": SharpshooterTower(s, team); fp = new Vector2(1, 1); h = 3.9f; break;
                case "outertower": LaneTower(s, team, 2.7f, false); h = 3.7f; break;
                case "innertower": LaneTower(s, team, 3.2f, true); h = 4.3f; break;
                case "market": Market(s, team); h = 2.0f; break;
                case "wall": WallPiece(team); fp = new Vector2(1, 1); h = 1.2f; break;
                case "gate": GatePiece(team); fp = new Vector2(1, 1); h = 2.3f; break;
                // Town-wall round: a fortified camp's guard post and the Outpost by the resource points.
                case "guardpost": GuardPost(s, team); fp = new Vector2(1, 1); h = 1.9f; break;
                case "outpost": Outpost(s, team); fp = new Vector2(1, 1); h = 3.0f; break;
                case "meetinghouse": MeetingHouse(s, team); fp = new Vector2(3, 3); h = 4.0f; break;
                case "depot": Depot(s, team); h = 1.9f; break;
                case "gallerymouth": GalleryMouth(team); fp = new Vector2(1, 1); h = 0.9f; break; // peoples round, Glacians
                case "latticespire": LatticeSpire(team); fp = new Vector2(1, 1); h = 2.2f; break; // Ancient Elves
                // content wave: the Switch House, the Croupier's Post and the storm answers
                case "switchhouse": SwitchHouse(team); fp = new Vector2(2, 1); h = 1.9f; break;
                case "croupierspost": CroupiersPost(s, team); h = 2.2f; break;
                case "lightningrod": LightningRod(team); fp = new Vector2(1, 1); h = 3.1f; break;
                case "brazier": Brazier(team); fp = new Vector2(1, 1); h = 1.0f; break;
                // wells (PlaceholderModels.Wells.cs)
                case "bathhouse": Bathhouse(team); h = 1.8f; break;
                case "apothecary": Apothecary(team); h = 2.6f; break;
                case "clocktower": ClockTowerModel(team); h = 3.6f; break;
                case "livery": Livery(team); h = 1.7f; break;
                case "powderhouse": PowderHouse(team); h = 1.4f; break;
                case "waterwagon": WaterWagon(team); fp = new Vector2(1, 1); h = 1.2f; break;
                case "ammocrate": AmmoCrate(team); fp = new Vector2(1, 1); h = 0.8f; break;
                case "hitchingpost": HitchingPost(team); fp = new Vector2(1, 1); h = 1.2f; break;
                // main street (PlaceholderModels.Street.cs)
                case "heroshop": TradingPost(s, team); h = 2.0f; break;
                case "freightdepot": FreightDepot(s, team); h = 2.0f; break;
                case "scrappost": ScrapPost(team); fp = new Vector2(1, 1); h = 1.9f; break;
                case "grove": Grove(team); h = 2.4f; break;
                case "campfire": Campfire(team); h = 0.9f; break; // a frozen battle's (PlaceholderModels.Street.cs)
                case "docsoffice": DocsOffice(s, team); h = 2.2f; break;
                case "chapel": Chapel(s, team); h = 2.9f; break;
                case "trainingyard": TrainingYard(s, team); h = 1.5f; break;
                case "stagecoach": StageStation(s, team); h = 2.1f; break;
                case "telegraph": TelegraphOffice(s, team); h = 2.7f; break;
                case "bank": Bank(s, team); h = 2.1f; break;
                case "ledgerhouse": LedgerHouse(s, team, Swatch.Cedar); fp = new Vector2(2, 2); h = 2.7f; break; // Hag Covens
                default:
                    if (PeopleHouse(s, id, race, team, ref h)) break; // PlaceholderModels.PeopleHouses.cs
                    if (buildHouses.TryGetValue(id, out var house)) { house.Make(s, team); h = house.Height; break; } // PlaceholderModels.BuildHouses.cs
                    if (OutpostShape(s, id, team, ref fp, ref h)) break; // PlaceholderModels.Outposts.cs
                    // An unknown id (a building added on another branch) still gets a readable frontier building: a
                    // flat-roofed adobe with timber vigas, a team awning over the door and a pennant.
                    DefaultBuilding(s, team);
                    h = 1.4f; break;
            }
            if (id != "wall" && id != "gate" && id != "latticespire") Ground(fp, Seed(id));
            if (id != "wall" && id != "gate" && id != "latticespire") s.Door = float.IsNaN(doorX) ? NoDoor : doorX;
            SkinDressing(s, id, skin, fp, h, team);
            RaceLook(s, race, fp, ref h);
            DressByLook(s, id, owner, fp, race, ref h);
            return Finish(s, id, fp, h, true);
        }

        // A long low freight shed: a dock at wagon height with a ramp, two sliding doors, a tall pair of posts with a hoist
        // over the dock, goods waiting on it.
        static void Depot(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.2f, 0.1f);
            const float b = 0.1f, fz = -0.12f;
            body.Block(new Vector3(0, b, 0.4f), new Vector3(1.72f, 0.98f, 1.04f), Swatch.Plank);
            Frame(new Vector3(0, b, 0.4f), 1.72f, 0.98f, 1.04f, Swatch.TimberDark);
            Roof(new Vector3(0, b + 0.98f, 0.4f), 1.72f, 1.04f, 0.44f, 0.16f, Swatch.Tin, Swatch.Plank, true, Swatch.TimberDark, 21);
            // The dock on its posts, a ramp at the left end.
            body.Block(new Vector3(0.12f, 0.02f, -0.5f), new Vector3(1.6f, 0.3f, 0.72f), Swatch.TimberDark);
            Deck(0.12f, -0.52f, 1.66f, 0.76f, 0.37f, 8);
            Slab(new Vector3(-0.98f, 0.0f, -0.82f), new Vector3(-0.7f, 0.32f, -0.82f), new Vector3(-0.7f, 0.32f, -0.3f), new Vector3(-0.98f, 0.0f, -0.3f), 0.04f, Swatch.Plank);
            Opening(-0.34f, 0.37f, fz, 0.62f, 0.58f, Swatch.TimberDark, Swatch.Timber);
            body.Beam(new Vector3(-0.62f, 0.4f, fz - 0.05f), new Vector3(-0.06f, 0.92f, fz - 0.05f), 0.04f, Swatch.Timber);
            body.Block(new Vector3(0.1f, 1.0f, fz - 0.05f), new Vector3(1.5f, 0.035f, 0.05f), Swatch.Iron);
            Opening(0.52f, 0.5f, fz, 0.3f, 0.3f);
            Sign(new Vector3(-0.2f, b + 1.02f, -0.36f), 1.0f, 0.22f, "DEPOT", team);
            // The hoist: a leaning mast with a boom, its hook over the stacked goods.
            body.Beam(new Vector3(0.84f, 0.3f, -0.3f), new Vector3(0.84f, 1.86f, -0.3f), 0.08f, Swatch.TimberDark);
            body.Beam(new Vector3(0.84f, 1.8f, -0.24f), new Vector3(0.5f, 1.62f, -0.86f), 0.06f, Swatch.Timber);
            body.Beam(new Vector3(0.84f, 1.3f, -0.3f), new Vector3(0.62f, 1.68f, -0.64f), 0.04f, Swatch.Timber);
            body.Beam(new Vector3(0.51f, 1.62f, -0.84f), new Vector3(0.51f, 1.05f, -0.84f), 0.015f, Swatch.Iron);
            body.Block(new Vector3(0.51f, 0.84f, -0.84f), new Vector3(0.2f, 0.2f, 0.2f), Swatch.Plank);
            body.Block(new Vector3(0.51f, 0.83f, -0.84f), new Vector3(0.22f, 0.22f, 0.05f), Swatch.TimberDark);
            Crate(new Vector3(0.36f, 0.37f, -0.5f), 0.26f, 12f);
            Crate(new Vector3(0.62f, 0.37f, -0.46f), 0.2f, -20f);
            Barrel(new Vector3(-0.56f, 0.37f, -0.62f), 0.85f);
            Sack(new Vector3(-0.14f, 0.36f, -0.66f), 0.11f, 4);
            Sack(new Vector3(0.06f, 0.36f, -0.7f), 0.1f, 7);
            body.Block(new Vector3(-0.82f, b + 0.78f, -0.18f), new Vector3(0.035f, 0.035f, 0.22f), Swatch.TimberDark);
            LampBox(new Vector3(-0.82f, b + 0.62f, -0.28f));
            doorX = -0.84f;
        }

        // A number of its own for each kind, so no two have the same wear.
        static int Seed(string id)
        {
            int h = 7;
            for (int i = 0; i < id.Length; i++) h = h * 31 + id[i];
            return h & 0x3FF;
        }

        static void DefaultBuilding(Spec s, Swatch team)
        {
            Foundation(1.7f, 1.6f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.1f), new Vector3(1.5f, 1.0f, 1.2f), Swatch.Adobe, Swatch.TimberDark);
            // Parapets round a flat roof, and the ends of the roof beams poking out of the wall.
            for (int sx = -1; sx <= 1; sx += 2) body.Block(new Vector3(sx * 0.71f, b + 1.0f, 0.1f), new Vector3(0.12f, 0.16f, 1.24f), Swatch.Adobe);
            body.Block(new Vector3(0, b + 1.0f, 0.65f), new Vector3(1.54f, 0.16f, 0.12f), Swatch.Adobe);
            body.Block(new Vector3(0, b + 1.0f, -0.46f), new Vector3(1.54f, 0.24f, 0.12f), Swatch.Adobe);
            for (int i = 0; i < 5; i++) body.Beam(new Vector3(-0.6f + i * 0.3f, b + 0.92f, -0.5f), new Vector3(-0.6f + i * 0.3f, b + 0.92f, -0.72f), 0.06f, Swatch.TimberDark);
            Opening(-0.3f, b, -0.51f, 0.36f, 0.62f, team, Swatch.Timber);
            Opening(0.38f, b + 0.36f, -0.51f, 0.3f, 0.28f, Swatch.Window, Swatch.Timber);
            Awning(new Vector3(-0.3f, b + 0.84f, -0.52f), 0.62f, 0.34f, 0.1f, team, 3);
            Deck(0, -0.78f, 1.5f, 0.34f, b, 6);
            Barrel(new Vector3(0.62f, b, -0.74f), 0.85f);
            StovePipe(s, new Vector3(0.4f, b + 1.0f, 0.3f), 0.4f, true);
            FlagPole(s, new Vector3(-0.6f, b + 1.0f, 0.5f), 0.66f);
            doorX = -0.3f;
        }

        // ---------------------------------------------------------------- shared details

        static void Foundation(float w, float d, float h = 0.1f)
        {
            body.Block(Vector3.zero, new Vector3(w, h, d), Swatch.Stone, Swatch.Stone);
        }

        /// <summary>A window or door on a wall facing -z whose surface is at z: a frame round a dark pane set under a lintel
        /// that throws a shadow, with a sill (a window) or a threshold (a door) below.</summary>
        static void Opening(float x, float y, float z, float w, float h, Swatch pane = Swatch.Window, Swatch frame = Swatch.Paint)
        {
            if (body.Fine) { DeepOpening(x, y, z, w, h, pane, frame); return; }
            body.Block(new Vector3(x, y - 0.03f, z - 0.01f), new Vector3(w + 0.07f, h + 0.06f, 0.03f), frame);
            body.Block(new Vector3(x, y, z - 0.02f), new Vector3(w, h, 0.03f), pane);
            body.Block(new Vector3(x, y + h, z - 0.04f), new Vector3(w + 0.13f, 0.055f, 0.1f), frame);
            bool glass = pane == Swatch.Window;
            body.Block(new Vector3(x, y - 0.05f, z - 0.045f), new Vector3(w + 0.1f, 0.045f, glass ? 0.1f : 0.14f), glass ? frame : Swatch.Stone);
            // Glass panes get a lamp-lit copy just in front, which lights up at dusk.
            if (!glass) return;
            lit.Block(new Vector3(x, y + 0.02f, z - 0.045f), new Vector3(w - 0.04f, h - 0.04f, 0.012f), Swatch.Hay);
            life.Lamps.Add(new Vector3(x, y + h * 0.5f, z - 0.1f));
            // Glazing bars over the pane: one upright and one across.
            const float bar = 0.014f;
            float f = z - 0.056f, ym = y + h * 0.52f;
            body.Quad(new Vector3(x - bar, y, f), new Vector3(x - bar, y + h, f), new Vector3(x + bar, y + h, f), new Vector3(x + bar, y, f), frame);
            body.Quad(new Vector3(x - w * 0.5f, ym - bar, f), new Vector3(x - w * 0.5f, ym + bar, f), new Vector3(x + w * 0.5f, ym + bar, f), new Vector3(x + w * 0.5f, ym - bar, f), frame);
        }

        // The close-up window or door: casings standing out from the boards, the sash or the door's planks set back between
        // them, a drip board above and a sill or a worn step below.
        static void DeepOpening(float x, float y, float z, float w, float h, Swatch pane, Swatch frame)
        {
            const float casing = 0.052f, back = 0.026f;
            for (int s = -1; s <= 1; s += 2)
                body.Block(new Vector3(x + s * (w * 0.5f + casing * 0.5f), y - 0.02f, z - 0.035f), new Vector3(casing, h + 0.03f, 0.075f), frame);
            body.Block(new Vector3(x, y + h, z - 0.04f), new Vector3(w + casing * 2f + 0.03f, 0.06f, 0.085f), frame);
            body.Block(new Vector3(x, y + h + 0.06f, z - 0.05f), new Vector3(w + casing * 2f + 0.07f, 0.022f, 0.12f), frame);
            if (pane != Swatch.Window)
            {
                int planks = Mathf.Max(2, Mathf.RoundToInt(w / 0.085f));
                for (int i = 0; i < planks; i++)
                {
                    float p = w / planks;
                    body.Block(new Vector3(x - w * 0.5f + (i + 0.5f) * p, y, z - back + 0.004f * (i % 2)), new Vector3(p - 0.005f, h, 0.034f), pane);
                }
                for (int i = 0; i < 2; i++)
                    body.Block(new Vector3(x - w * 0.08f, y + h * (i == 0 ? 0.16f : 0.76f), z - back - 0.02f), new Vector3(w * 0.8f, 0.035f, 0.012f), Swatch.Iron);
                body.Blob(new Vector3(x + w * 0.36f, y + h * 0.46f, z - back - 0.03f), new Vector3(0.018f, 0.018f, 0.018f), 6, 4, Swatch.Brass);
                body.Block(new Vector3(x, y - 0.05f, z - 0.06f), new Vector3(w + 0.12f, 0.05f, 0.16f), Swatch.Stone);
                return;
            }
            body.Quad(new Vector3(x - w * 0.5f, y, z - back), new Vector3(x - w * 0.5f, y + h, z - back), new Vector3(x + w * 0.5f, y + h, z - back), new Vector3(x + w * 0.5f, y, z - back), pane);
            lit.Quad(new Vector3(x - w * 0.5f, y, z - back - 0.003f), new Vector3(x - w * 0.5f, y + h, z - back - 0.003f), new Vector3(x + w * 0.5f, y + h, z - back - 0.003f), new Vector3(x + w * 0.5f, y, z - back - 0.003f), Swatch.Hay);
            life.Lamps.Add(new Vector3(x, y + h * 0.5f, z - 0.1f));
            // The sash: its rails and stiles, and the bars between the panes.
            float f = z - back - 0.01f;
            for (int s = -1; s <= 1; s += 2)
            {
                body.Block(new Vector3(x + s * (w * 0.5f - 0.012f), y, f), new Vector3(0.026f, h, 0.022f), frame);
                body.Block(new Vector3(x, s < 0 ? y : y + h - 0.026f, f), new Vector3(w, 0.026f, 0.022f), frame);
            }
            body.Block(new Vector3(x, y, f), new Vector3(0.02f, h, 0.02f), frame);
            body.Block(new Vector3(x, y + h * 0.5f - 0.012f, f - 0.004f), new Vector3(w, 0.026f, 0.026f), frame);
            body.Block(new Vector3(x, y - 0.055f, z - 0.055f), new Vector3(w + casing * 2f + 0.05f, 0.04f, 0.13f), frame);
        }

        static void Barrel(Vector3 at, float scale = 1f)
        {
            float r = 0.12f * scale, h = 0.32f * scale;
            if (body.Fine)
            {
                // Staves that swell to the middle, under four hoops, the lid let in below the rim.
                var up = Vector3.up * h;
                float[] ys = { 0f, 0.28f, 0.72f, 1f }, rs = { 0.82f, 0.99f, 0.99f, 0.82f };
                for (int i = 0; i < 3; i++) body.Cylinder(at + up * ys[i], r * rs[i], r * rs[i + 1], h * (ys[i + 1] - ys[i]), 14, Swatch.Timber, Swatch.Plank, false);
                body.Cylinder(at + up * 0.9f, r * 0.84f, r * 0.8f, h * 0.02f, 14, Swatch.Plank, Swatch.Plank);
                body.Cylinder(at + up * 0.04f, r * 0.88f, r * 0.91f, h * 0.08f, 14, Swatch.Iron, Swatch.Iron, false);
                body.Cylinder(at + up * 0.25f, r * 1.01f, r * 1.03f, h * 0.07f, 14, Swatch.Iron, Swatch.Iron, false);
                body.Cylinder(at + up * 0.68f, r * 1.03f, r * 1.01f, h * 0.07f, 14, Swatch.Iron, Swatch.Iron, false);
                body.Cylinder(at + up * 0.88f, r * 0.91f, r * 0.88f, h * 0.08f, 14, Swatch.Iron, Swatch.Iron, false);
                return;
            }
            body.Cylinder(at, r * 0.92f, r * 0.92f, h, 8, Swatch.Timber, Swatch.Plank);
            body.Cylinder(at + Vector3.up * (h * 0.2f), r, r, h * 0.12f, 8, Swatch.Iron, Swatch.Iron, false);
            body.Cylinder(at + Vector3.up * (h * 0.68f), r, r, h * 0.12f, 8, Swatch.Iron, Swatch.Iron, false);
        }

        static void Crate(Vector3 at, float size, float yaw)
        {
            body.Push(at, yaw);
            body.Block(Vector3.zero, new Vector3(size, size, size), Swatch.Plank, Swatch.Plank);
            body.Beam(new Vector3(-size * 0.5f, 0.02f, -size * 0.51f), new Vector3(size * 0.5f, size - 0.02f, -size * 0.51f), 0.03f, Swatch.Timber);
            body.Pop();
        }

        /// <summary>A post-and-two-rail fence from a to b.</summary>
        static void Fence(Vector3 a, Vector3 b, Swatch wood = Swatch.Weathered, float height = 0.3f)
        {
            float len = Vector3.Distance(a, b);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 0.45f));
            for (int i = 0; i <= posts; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)posts);
                body.Beam(p, p + Vector3.up * (height + 0.05f), 0.05f, wood);
            }
            body.Beam(a + Vector3.up * (height * 0.45f), b + Vector3.up * (height * 0.45f), 0.03f, wood);
            body.Beam(a + Vector3.up * height, b + Vector3.up * height, 0.03f, wood);
        }

        static void Logs(Vector3 at, float length, int bottom)
        {
            const float r = 0.08f;
            for (int row = 0; row < bottom; row++)
                for (int i = 0; i < bottom - row; i++)
                {
                    float x = (i - (bottom - row - 1) * 0.5f) * r * 2.05f;
                    body.Push(Matrix4x4.TRS(at + new Vector3(-length * 0.5f, r + row * r * 1.75f, x), Quaternion.Euler(0, 0, -90), Vector3.one));
                    body.Cylinder(Vector3.zero, r, r, length, 7, Swatch.Bark, Swatch.Plank, true, i * 20f);
                    body.Pop();
                }
        }

        /// <summary>A five-pointed star badge on a wall facing -z.</summary>
        static void Star(MeshKit k, Vector3 center, float radius, float depth, Swatch s)
        {
            var front = new Vector3[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                float r = i % 2 == 0 ? radius : radius * 0.45f;
                front[i] = center + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -depth);
            }
            var c = center + new Vector3(0, 0, -depth);
            for (int i = 0; i < 10; i++)
            {
                var a = front[i];
                var b = front[(i + 1) % 10];
                k.Tri(c, b, a, s, 0.6f, 1f);
                var a0 = a + new Vector3(0, 0, depth);
                var b0 = b + new Vector3(0, 0, depth);
                k.Quad(a0, a, b, b0, s, 0.2f, 0.6f);
            }
        }

        /// <summary>Alternating team and canvas stripes: a sloped awning over a door or porch, its front edge cut the side's way.</summary>
        // Where stripe i of an awning starts (0 to 1): the side's stripes are narrow ones on broad plain canvas.
        static float Stripe(int i, int stripes)
        {
            return ((i + 1) / 2 * 0.3f + i / 2 * 0.7f) / ((stripes + 1) / 2 * 0.3f + stripes / 2 * 0.7f);
        }

        static void Awning(Vector3 backTop, float width, float depth, float drop, Swatch team, int stripes)
        {
            var p = new Vector3[8];
            float foot = side == 1 ? 0.36f : 0.1f, head = side == 1 ? 0.36f : 0.5f;
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -width * 0.5f + width * Stripe(i, stripes), x1 = -width * 0.5f + width * Stripe(i + 1, stripes), xc = (x0 + x1) * 0.5f, w = x1 - x0;
                var o = backTop;
                p[0] = o + new Vector3(x0, -drop - 0.03f, -depth); p[1] = o + new Vector3(x1, -drop - 0.03f, -depth);
                p[2] = o + new Vector3(x1, -0.03f, 0); p[3] = o + new Vector3(x0, -0.03f, 0);
                p[4] = o + new Vector3(x0, -drop, -depth); p[5] = o + new Vector3(x1, -drop, -depth);
                p[6] = o + new Vector3(x1, 0, 0); p[7] = o + new Vector3(x0, 0, 0);
                var cloth = i % 2 == 0 ? team : Swatch.Canvas;
                body.Hexa(p, cloth, cloth, true);
                var f = o + new Vector3(0, -drop - 0.01f, -depth - 0.005f);
                body.Quad(f + new Vector3(xc - foot * w, -0.12f, 0), f + new Vector3(xc - head * w, 0, 0), f + new Vector3(xc + head * w, 0, 0), f + new Vector3(xc + foot * w, -0.12f, 0), cloth, 0.2f, 1f, true);
            }
        }

        /// <summary>A flagpole on top of `at` with a pennant registered for animation.</summary>
        static void FlagPole(Spec s, Vector3 at, float height)
        {
            body.Cylinder(at, 0.025f, 0.02f, height, 5, Swatch.Iron, Swatch.Brass);
            body.Blob(at + Vector3.up * height, new Vector3(0.04f, 0.04f, 0.04f), 5, 3, Swatch.Brass);
            s.Flags.Add(at + Vector3.up * (height - 0.4f));
        }

        static void Coil(Vector3 at, float height, float radius)
        {
            body.Cylinder(at, radius, radius * 0.8f, height, 8, Swatch.TimberDark, Swatch.Copper);
            for (float y = 0.15f; y < height - 0.05f; y += 0.16f)
                body.Cylinder(at + Vector3.up * y, radius * 1.18f, radius * 1.15f, 0.05f, 8, Swatch.Copper, Swatch.Copper);
            body.Blob(at + Vector3.up * (height + 0.02f), new Vector3(radius * 1.9f, radius * 0.55f, radius * 1.9f), 8, 3, Swatch.Copper);
            // The powered look: an electric orb crowning the coil and glowing bands between the windings.
            glow.Blob(at + Vector3.up * (height + 0.14f), Vector3.one * radius * 1.05f, 8, 4, Swatch.Electric);
            for (float y = 0.23f; y < height - 0.05f; y += 0.16f)
                glow.Cylinder(at + Vector3.up * y, radius * 1.02f, radius * 1.0f, 0.03f, 9, Swatch.Electric, Swatch.Electric, false);
        }

        // ---------------------------------------------------------------- buildings

        // A long white clapboard meeting hall under a steep silvered shake roof (ridge front to back, so both slopes read
        // from above), a square bell tower on its front gable with an open belfry, a brass bell and a pointed spire, a
        // team double door, tall side windows, a plank porch with steps, a hitching rail and a notice board.
        static void MeetingHouse(Spec s, Swatch team)
        {
            Foundation(2.75f, 2.75f, 0.18f);
            const float b = 0.18f, wallH = 1.2f, hw = 0.95f, z0 = -0.75f, z1 = 1.15f;
            float zc = (z0 + z1) * 0.5f, depth = z1 - z0;
            body.Block(new Vector3(0, b, zc), new Vector3(hw * 2f, wallH, depth), Swatch.Sage, Swatch.Sage);
            // Clapboard lines along the long walls.
            for (float y = b + 0.18f; y < b + wallH - 0.05f; y += 0.2f)
            {
                body.Block(new Vector3(-hw - 0.012f, y, zc), new Vector3(0.02f, 0.025f, depth), Swatch.Weathered);
                body.Block(new Vector3(hw + 0.012f, y, zc), new Vector3(0.02f, 0.025f, depth), Swatch.Weathered);
            }
            Roof(new Vector3(0, b + wallH, zc), hw * 2f, depth, 0.95f, 0.14f, Swatch.Cedar, Swatch.Sage, false, Swatch.TimberDark, 31);
            // Tall shuttered windows on both long sides.
            for (int i = 0; i < 3; i++)
            {
                float z = z0 + 0.4f + i * 0.58f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (hw + 0.02f);
                    body.Block(new Vector3(x, b + 0.3f, z), new Vector3(0.03f, 0.7f, 0.3f), Swatch.Window);
                    lit.Block(new Vector3(x + side * 0.02f, b + 0.33f, z), new Vector3(0.012f, 0.64f, 0.26f), Swatch.Hay);
                    body.Block(new Vector3(x + side * 0.01f, b + 0.3f, z - 0.21f), new Vector3(0.03f, 0.7f, 0.1f), Swatch.Weathered);
                    body.Block(new Vector3(x + side * 0.01f, b + 0.3f, z + 0.21f), new Vector3(0.03f, 0.7f, 0.1f), Swatch.Weathered);
                }
            }
            // The bell tower on the front gable: a square shaft, an open belfry on four posts, the bell, the spire.
            const float tz = -0.72f, tw = 0.62f, shaft = 2.05f;
            body.Block(new Vector3(0, b, tz), new Vector3(tw, shaft, tw), Swatch.Sage, Swatch.Plank);
            body.Block(new Vector3(0, b + shaft - 0.06f, tz), new Vector3(tw + 0.1f, 0.08f, tw + 0.1f), Swatch.TimberDark);
            const float bel = b + shaft, belH = 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (tw * 0.5f - 0.05f), z = tz + (i < 2 ? -1 : 1) * (tw * 0.5f - 0.05f);
                body.Beam(new Vector3(x, bel, z), new Vector3(x, bel + belH, z), 0.07f, Swatch.Paint);
            }
            body.Block(new Vector3(0, bel + belH, tz), new Vector3(tw + 0.12f, 0.1f, tw + 0.12f), Swatch.Paint, Swatch.Paint);
            body.Beam(new Vector3(-tw * 0.4f, bel + belH - 0.08f, tz), new Vector3(tw * 0.4f, bel + belH - 0.08f, tz), 0.04f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0, bel + 0.12f, tz), 0.17f, 0.08f, 0.3f, 8, Swatch.Brass, Swatch.Brass);
            body.Blob(new Vector3(0, bel + 0.1f, tz), new Vector3(0.05f, 0.05f, 0.05f), 5, 3, Swatch.Iron);
            body.Cylinder(new Vector3(0, bel + belH + 0.1f, tz), tw * 0.62f, 0f, 0.8f, 4, Swatch.Shingle, Swatch.Shingle, false, 45f);
            body.Cylinder(new Vector3(0, bel + belH + 0.88f, tz), 0.03f, 0.02f, 0.22f, 5, Swatch.Brass, Swatch.Brass);
            body.Blob(new Vector3(0, bel + belH + 1.12f, tz), new Vector3(0.06f, 0.06f, 0.06f), 6, 3, Swatch.Brass);
            // Team double door, a round window over it, a plank porch with posts and steps.
            const float fz = tz - tw * 0.5f;
            Opening(0, b, fz, 0.42f, 0.72f, team, Swatch.TimberDark);
            body.Beam(new Vector3(0, b, fz - 0.05f), new Vector3(0, b + 0.72f, fz - 0.05f), 0.025f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0, b + 1.2f, fz - 0.02f), 0.13f, 0.13f, 0.001f, 10, Swatch.TimberDark, Swatch.TimberDark);
            Opening(0, b + 1.1f, fz - 0.03f, 0.16f, 0.2f);
            body.Block(new Vector3(0, b - 0.03f, fz - 0.28f), new Vector3(1.3f, 0.07f, 0.56f), Swatch.Plank);
            body.Block(new Vector3(0, 0, fz - 0.66f), new Vector3(0.6f, 0.1f, 0.22f), Swatch.Stone);
            var p = new Vector3[8];
            p[0] = new Vector3(-0.66f, b + 0.9f, fz - 0.56f); p[1] = new Vector3(0.66f, b + 0.9f, fz - 0.56f);
            p[2] = new Vector3(0.66f, b + 1.0f, fz - 0.02f); p[3] = new Vector3(-0.66f, b + 1.0f, fz - 0.02f);
            for (int i = 0; i < 4; i++) p[i + 4] = p[i] + Vector3.up * 0.05f;
            body.Hexa(p, Swatch.Cedar, Swatch.Cedar, true);
            Banner(new Vector3(0, b + 2.0f, fz - 0.03f), 0.32f, 0.62f, team);
            LampBox(new Vector3(-0.6f, b + 0.5f, fz - 0.6f));
            body.Beam(new Vector3(-0.6f, b, fz - 0.52f), new Vector3(-0.6f, b + 0.92f, fz - 0.52f), 0.06f, Swatch.Paint);
            body.Beam(new Vector3(0.6f, b, fz - 0.52f), new Vector3(0.6f, b + 0.92f, fz - 0.52f), 0.06f, Swatch.Paint);
            // A hitching rail on the left, a notice board on two posts on the right.
            body.Beam(new Vector3(-1.2f, 0, -1.05f), new Vector3(-1.2f, 0.42f, -1.05f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.78f, 0, -1.05f), new Vector3(-0.78f, 0.42f, -1.05f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-1.24f, 0.38f, -1.05f), new Vector3(-0.74f, 0.38f, -1.05f), 0.045f, Swatch.Timber);
            body.Beam(new Vector3(0.82f, 0, -1.1f), new Vector3(0.82f, 0.72f, -1.1f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(1.24f, 0, -1.1f), new Vector3(1.24f, 0.72f, -1.1f), 0.05f, Swatch.TimberDark);
            body.Block(new Vector3(1.03f, 0.36f, -1.12f), new Vector3(0.5f, 0.36f, 0.04f), Swatch.Plank);
            for (int i = 0; i < 3; i++)
                body.Block(new Vector3(0.88f + i * 0.15f, 0.44f, -1.15f), new Vector3(0.1f, 0.14f, 0.015f), Swatch.Canvas);
            Barrel(new Vector3(1.15f, 0.02f, 0.9f), 0.85f);
            FlagPole(s, new Vector3(0.8f, b + wallH, 1.05f), 0.7f);
        }

        // A family house with a porch, a kitchen lean-to on one side, a chimney on the other, washing on a line. Four bodies,
        // so a street of houses is not one house four times: a gabled cabin, a long roof with a dormer, a false front with
        // a shed roof behind it, and a narrow house of two storeys. The same number of vertices for either side.
        static void House(Spec s, Swatch team)
        {
            const float b = 0.1f, fz = -0.36f, d = 1.16f, zc = fz + d * 0.5f;
            int look = variant & 3;
            float m = (look & 1) == 1 ? -1f : 1f, x0 = -0.12f * m, w = look == 3 ? 1.04f : 1.14f, wall = look == 3 ? 1.36f : 0.88f;
            var walls = look == 1 ? Swatch.Timber : look == 3 ? Swatch.Plank : Swatch.Weathered;
            var roof = look == 1 ? Swatch.Cedar : look == 3 ? Swatch.Tin : Swatch.Shingle; var low = look == 1 || look == 2 ? Swatch.Tin : look == 3 ? Swatch.Shingle : Swatch.Cedar;
            body.Block(new Vector3(0.06f * m, 0, 0.2f), new Vector3(1.66f, b, 1.3f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(x0, b, zc), new Vector3(w, wall, d), walls);
            Frame(new Vector3(x0, b, zc), w, wall, d, Swatch.TimberDark);
            float top = b + wall;
            if (look == 1)
            {
                Roof(new Vector3(x0, top, zc), w, d, 0.74f, 0.16f, roof, walls, true, Swatch.TimberDark, 2);
                // A dormer over the porch.
                body.Block(new Vector3(x0, top + 0.12f, fz + 0.26f), new Vector3(0.44f, 0.36f, 0.4f), walls);
                body.Gable(new Vector3(x0, top + 0.48f, fz + 0.28f), 0.44f, 0.46f, 0.2f, 0.07f, roof, walls, false);
                Opening(x0, top + 0.17f, fz + 0.055f, 0.25f, 0.26f);
            }
            else if (look == 2)
            {
                // A shed roof falling to the back, and the front boards carried up past it with a cornice and a sign.
                bool plain = !RoofByLook(new Vector3(x0, top, zc + 0.05f), w, d - 0.1f, 0.42f, 0.12f, walls, true, 4);
                if (plain) Slab(new Vector3(x0 - w * 0.5f - 0.07f, top + 0.34f, fz), new Vector3(x0 + w * 0.5f + 0.07f, top + 0.34f, fz), new Vector3(x0 + w * 0.5f + 0.07f, top - 0.02f, fz + d + 0.16f), new Vector3(x0 - w * 0.5f - 0.07f, top - 0.02f, fz + d + 0.16f), 0.06f, roof);
                for (int e = -1; plain && e <= 1; e += 2)
                {
                    var q0 = new Vector3(x0 + e * w * 0.5f, top, fz); var q1 = new Vector3(q0.x, top + 0.34f, fz); var q2 = new Vector3(q0.x, top, fz + d);
                    if (e < 0) body.Tri(q2, q1, q0, walls); else body.Tri(q0, q1, q2, walls);
                }
                body.Block(new Vector3(x0, top, fz - 0.02f), new Vector3(w + 0.1f, 0.5f, 0.07f), walls, walls);
                body.Block(new Vector3(x0, top + 0.5f, fz - 0.02f), new Vector3(w * 0.56f, 0.17f, 0.07f), walls, walls);
                body.Block(new Vector3(x0, top + 0.48f, fz - 0.05f), new Vector3(w + 0.16f, 0.055f, 0.14f), Swatch.TimberDark, Swatch.Timber);
                body.Block(new Vector3(x0, top + 0.66f, fz - 0.05f), new Vector3(w * 0.6f, 0.05f, 0.14f), Swatch.TimberDark, Swatch.Timber);
                Opening(x0 - 0.3f, top + 0.06f, fz - 0.06f, 0.22f, 0.3f);
                Opening(x0 + 0.3f, top + 0.06f, fz - 0.06f, 0.22f, 0.3f);
                Crest(new Vector3(x0, top + 0.55f, fz - 0.07f), 0.1f, team);
            }
            else
            {
                Roof(new Vector3(x0, top, zc), w, d, look == 3 ? 0.5f : 0.82f, 0.17f, roof, walls, false, Swatch.TimberDark, 2 + look * 5);
                if (look == 0) Opening(x0, top + 0.1f, fz, 0.27f, 0.3f);
                else for (int e = -1; e <= 1; e += 2) Opening(x0 + e * 0.25f, b + 0.93f, fz, 0.25f, 0.34f);
            }
            Deck(x0, -0.62f, 1.22f, 0.5f, b, 5);
            Lean(x0 - 0.62f, x0 + 0.62f, -0.9f, b + 0.68f, fz, b + 0.84f, low);
            // The side's colour is the door, and one small thing more: a quilt on the rail, or the crest on a board.
            if (look == 0)
            {
                for (int e = -1; e <= 1; e += 2) body.Block(new Vector3(x0 + e * 0.24f, top + 0.1f, fz - 0.02f), new Vector3(0.13f, 0.3f, 0.03f), Swatch.Sage, Swatch.Sage);
                Banner(new Vector3(x0 + 0.3f * m, b + 0.64f, -0.87f), 0.34f, 0.36f, team);
            }
            else if (look == 1) Crest(new Vector3(x0, b + 0.76f, -0.925f), 0.1f, team);
            else if (look == 3)
            {
                for (int e = -1; e <= 1; e += 2) body.Block(new Vector3(x0 + e * 0.46f, b + 0.93f, fz - 0.02f), new Vector3(0.1f, 0.34f, 0.03f), Swatch.BarnRed, Swatch.BarnRed);
                Crest(new Vector3(x0, b + 0.78f, -0.925f), 0.1f, team);
            }
            Post(x0 - 0.55f, -0.83f, b, b + 0.7f, 0.06f, Swatch.TimberDark);
            Post(x0 + 0.55f, -0.83f, b, b + 0.7f, 0.06f, Swatch.TimberDark);
            Opening(x0 - 0.24f * m, b, fz, 0.32f, 0.6f, team, Swatch.Paint);
            Opening(x0 + 0.26f * m, b + 0.24f, fz, 0.3f, 0.32f);
            body.Block(new Vector3(0.68f * m, b, 0.3f), new Vector3(0.46f, 0.56f, 0.86f), look == 2 ? Swatch.Timber : Swatch.Plank);
            float near = b + (m > 0f ? 0.8f : 0.52f), far = b + (m > 0f ? 0.52f : 0.8f), lo = m > 0f ? 0.43f : -0.98f, hi = m > 0f ? 0.98f : -0.43f;
            Slab(new Vector3(lo, near, -0.2f), new Vector3(hi, far, -0.2f), new Vector3(hi, far, 0.8f), new Vector3(lo, near, 0.8f), 0.05f, low);
            Opening(0.68f * m, b + 0.18f, -0.13f, 0.24f, 0.26f);
            if (look == 2) StovePipe(s, new Vector3(x0 - 0.3f, top, 0.4f), 0.72f, true);
            else Chimney(s, new Vector3(-0.82f * m, 0, 0.3f), 0.23f, 2.02f, look == 3 ? Swatch.Brick : Swatch.Stone, look == 3 ? Swatch.Stone : Swatch.Brick);
            // The washing: a quilt in the side's colour between two sheets.
            var p0 = new Vector3(0.5f * m, 0.6f, -0.84f); var p1 = new Vector3(0.98f * m, 0.6f, -0.6f);
            Post(p0.x, p0.z, 0, 0.62f, 0.035f, Swatch.TimberDark);
            Post(p1.x, p1.z, 0, 0.62f, 0.035f, Swatch.TimberDark);
            body.Beam(p0, p1, 0.012f, Swatch.Canvas);
            for (int i = 0; i < 3; i++)
            {
                body.Push(Vector3.Lerp(p0, p1, 0.22f + i * 0.28f), -26.5f * m);
                body.Block(new Vector3(0, i == 1 ? -0.32f : -0.24f, 0), new Vector3(0.14f, i == 1 ? 0.32f : 0.24f, 0.015f), Swatch.Canvas);
                body.Pop();
            }
            Barrel(new Vector3(0.56f * m, 0.02f, -0.32f), 0.75f);
            WoodPile(new Vector3(-0.84f * m, 0, -0.14f), 0.24f, 3);
            doorX = x0 - 0.24f * m;
        }

        // One plant of a field: maize (leaves arching out of a tall stalk with a golden tassel) or a head of greens.
        static void Plant(Vector3 at, bool maize, int seed)
        {
            float q = Noise.Hash(seed, 3, 57), turn = Noise.Hash(seed, 5, 57) * 6.3f, h = maize ? 0.3f + 0.1f * q : 0.1f + 0.03f * q, r = maize ? 0.16f + 0.02f * q : 0.15f;
            at += new Vector3((q - 0.5f) * 0.05f, 0f, (Noise.Hash(seed, 7, 57) - 0.5f) * 0.05f);
            int leaves = maize ? 4 : 5;
            for (int k = 0; k < leaves; k++)
            {
                float a = turn + k * Mathf.PI * 2f / leaves;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var across = new Vector3(-dir.z, 0f, dir.x) * (maize ? 0.06f : 0.1f);
                var heart = at + Vector3.up * (h * (maize ? 0.25f + 0.12f * k : 0.35f)) + dir * (maize ? 0.02f : 0.03f);
                var tip = at + dir * r + Vector3.up * (h * (maize ? 0.5f + 0.12f * k : 1f));
                body.Tri(heart + across, heart - across, tip, maize ? k % 2 == 0 ? Swatch.Crop : Swatch.PineLight : Swatch.PineLight, 0.5f, 1f);
                body.Tri(heart - across, heart + across, tip, maize ? Swatch.Crop : Swatch.PineLight, 0.1f, 0.5f);
            }
            if (maize) body.Cylinder(at + Vector3.up * (h * 0.3f), 0.022f, 0f, h * 0.95f, 3, Swatch.Hay, Swatch.Hay, false);
        }

        static void Farm(Spec spec, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.94f, 0.05f, 1.94f), Swatch.Soil, Swatch.Furrow);
            // Crop rows running towards the camera, wheat-tipped.
            // Every plant stands on its own: two rows of maize, then one of greens.
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                {
                    var at = new Vector3(-0.74f + i * 0.296f, 0.05f, -0.72f + j * 0.285f);
                    if ((i == 5 && j >= 4) || (i == 0 && j >= 4)) continue; // the haystack and the wind pump
                    Plant(at, i % 3 != 2, i * 11 + j);
                }
            Fence(new Vector3(-0.95f, 0, -0.95f), new Vector3(0.95f, 0, -0.95f));
            Fence(new Vector3(-0.95f, 0, 0.95f), new Vector3(0.95f, 0, 0.95f));
            Fence(new Vector3(-0.95f, 0, -0.95f), new Vector3(-0.95f, 0, 0.95f));
            Fence(new Vector3(0.95f, 0, -0.95f), new Vector3(0.95f, 0, 0.2f));
            doorX = float.NaN;
            // Haystack and a scarecrow in the owner's shirt.
            body.Blob(new Vector3(0.72f, 0f, 0.62f), new Vector3(0.24f, 0.32f, 0.24f), 7, 4, Swatch.Hay, 0.08f, 3);
            body.Beam(new Vector3(0, 0, -0.62f), new Vector3(0, 0.75f, -0.62f), 0.04f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.22f, 0.55f, -0.62f), new Vector3(0.22f, 0.55f, -0.62f), 0.035f, Swatch.TimberDark);
            body.Taper(new Vector3(0, 0.32f, -0.62f), new Vector2(0.2f, 0.1f), new Vector2(0.24f, 0.11f), 0.28f, team, team);
            body.Blob(new Vector3(0, 0.68f, -0.62f), new Vector3(0.08f, 0.09f, 0.08f), 6, 3, Swatch.Canvas);
            body.Cylinder(new Vector3(0, 0.74f, -0.62f), 0.15f, 0.15f, 0.02f, 8, Swatch.Hay, Swatch.Hay);
            body.Cylinder(new Vector3(0, 0.75f, -0.62f), 0.07f, 0.05f, 0.08f, 6, Swatch.Hay, Swatch.Hay);
            // Buildings lane: a little wind pump at the back corner, its fan turning and its pump rod rocking.
            var wp = new Vector3(-0.72f, 0f, 0.72f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.12f : 0.12f, z = i < 2 ? -0.12f : 0.12f;
                body.Beam(wp + new Vector3(x, 0, z), wp + new Vector3(x * 0.25f, 1.25f, z * 0.25f), 0.03f, Swatch.Weathered);
            }
            body.Block(wp + new Vector3(0, 1.25f, 0.03f), new Vector3(0.08f, 0.08f, 0.2f), Swatch.Iron, Swatch.Iron);
            body.Block(wp + new Vector3(0.25f, 0f, -0.05f), new Vector3(0.22f, 0.12f, 0.36f), Swatch.TimberDark, Swatch.Denim);
            var k = part.Clear();
            for (int i = 0; i < 8; i++)
            {
                k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 45f)));
                k.Quad(new Vector3(-0.02f, 0.05f, 0f), new Vector3(-0.045f, 0.3f, 0.01f), new Vector3(0.045f, 0.3f, -0.01f), new Vector3(0.02f, 0.05f, 0f), i % 2 == 0 ? Swatch.Paint : Swatch.Weathered, 0f, 1f, true);
                k.Pop();
            }
            AddSpinner(spec, wp + new Vector3(0, 1.29f, -0.1f), Vector3.zero, Vector3.forward, 120f, "Wind pump fan");
            k = part.Clear();
            k.Beam(new Vector3(0, 0f, -0.18f), new Vector3(0, 0f, 0.18f), 0.03f, Swatch.Iron);
            k.Beam(new Vector3(0, 0f, -0.18f), new Vector3(0, -0.3f, -0.18f), 0.02f, Swatch.Iron);
            AddRocker(wp + new Vector3(0.2f, 0.45f, -0.05f), "Pump rod");
        }

        static void Windmill(Spec s, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(0.84f, 0.06f, 0.84f), Swatch.Stone);
            const float top = 2.8f, w0 = 0.34f, w1 = 0.1f;
            var legs = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(legs[i].x * w0, 0.05f, legs[i].y * w0), new Vector3(legs[i].x * w1, top, legs[i].y * w1), 0.05f, Swatch.Weathered);
            float[] rings = { 0.8f, 1.6f, 2.3f };
            for (int r = 0; r < rings.Length; r++)
            {
                float y = rings[r], w = Mathf.Lerp(w0, w1, y / top);
                for (int i = 0; i < 4; i++)
                {
                    var a = legs[i] * w; var b = legs[(i + 1) % 4] * w;
                    body.Beam(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), 0.03f, Swatch.Weathered);
                    float y2 = r == 0 ? 0.05f : rings[r - 1], wl = Mathf.Lerp(w0, w1, y2 / top);
                    var c = legs[(i + 1) % 4] * wl;
                    body.Beam(new Vector3(a.x, y, a.y), new Vector3(c.x, y2, c.y), 0.022f, Swatch.Weathered);
                }
            }
            body.Block(new Vector3(0, top, 0), new Vector3(0.36f, 0.05f, 0.36f), Swatch.Plank);
            body.Block(new Vector3(0, top + 0.05f, 0.02f), new Vector3(0.14f, 0.16f, 0.34f), Swatch.Iron, Swatch.Iron);
            body.Beam(new Vector3(0, 0.06f, 0), new Vector3(0, top, 0), 0.025f, Swatch.Iron);
            // Tail vane in the team colour.
            body.Beam(new Vector3(0, top + 0.13f, 0.1f), new Vector3(0, top + 0.13f, 0.48f), 0.03f, Swatch.Iron);
            body.Push(new Vector3(0, top + 0.02f, 0.48f), 90f);
            body.Panel(Vector3.zero, 0.42f, 0.26f, team);
            body.Pop();
            body.Block(new Vector3(0, top + 0.1f, 0.54f), new Vector3(0.03f, 0.1f, 0.26f), Swatch.Canvas);
            Banner(new Vector3(0, 1.56f, -0.25f), 0.3f, 0.62f, team);
            // Trough beside the tower.
            body.Block(new Vector3(0.22f, 0.06f, -0.3f), new Vector3(0.36f, 0.14f, 0.16f), Swatch.TimberDark, Swatch.Denim);
            // Buildings lane: the pump head at the foot of the tower, its handle rocking with the fan.
            body.Block(new Vector3(0, 0.06f, 0f), new Vector3(0.1f, 0.45f, 0.1f), Swatch.Iron, Swatch.Iron);
            var rk = part.Clear();
            rk.Beam(new Vector3(0, 0f, -0.05f), new Vector3(0, 0f, -0.32f), 0.03f, Swatch.Iron);
            rk.Beam(new Vector3(0, 0f, -0.3f), new Vector3(0, -0.2f, -0.3f), 0.02f, Swatch.Iron);
            AddRocker(new Vector3(0, 0.5f, 0f), "Pump handle");

            // The multi-blade fan, turning about its hub, facing the street.
            var k = part.Clear();
            const int blades = 14;
            for (int i = 0; i < blades; i++)
            {
                k.Push(Matrix4x4.Rotate(Quaternion.Euler(0, 0, i * 360f / blades)));
                var sw = i % 2 == 0 ? Swatch.Paint : Swatch.Weathered;
                k.Quad(new Vector3(-0.035f, 0.12f, 0.01f), new Vector3(-0.07f, 0.72f, 0.03f), new Vector3(0.07f, 0.72f, -0.03f),
                    new Vector3(0.035f, 0.12f, -0.01f), sw, 0f, 1f, true);
                k.Pop();
            }
            // Hub and rim are built on the ground plane, then stood up into the fan's plane.
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            k.Cylinder(new Vector3(0, -0.04f, 0), 0.1f, 0.08f, 0.1f, 8, Swatch.Iron, Swatch.Iron);
            k.Ring(Vector3.zero, 0.6f, 0.65f, 16, Swatch.Iron);
            k.Ring(Vector3.zero, 0.65f, 0.6f, 16, Swatch.Iron);
            k.Pop();
            AddSpinner(s, new Vector3(0, top + 0.13f, -0.2f), Vector3.zero, Vector3.forward, 95f, "Windmill fan");
        }

        // An open mill under a long roof of fresh boards: the saw at the front where it shows, a log ramp up to it, a
        // derrick with a log in its tongs, stacks of lumber and a heap of sawdust.
        static void Sawmill(Spec s, Swatch team)
        {
            const float b = 0.12f;
            body.Block(new Vector3(0.1f, 0, 0.2f), new Vector3(1.7f, b, 1.4f), Swatch.TimberDark, Swatch.Plank);
            body.Block(new Vector3(0.16f, b, 0.82f), new Vector3(1.5f, 1.1f, 0.07f), Swatch.Weathered);
            body.Block(new Vector3(0.88f, b, 0.5f), new Vector3(0.06f, 0.7f, 0.6f), Swatch.Weathered);
            for (int i = 0; i < 3; i++) Post(-0.56f + i * 0.72f, -0.22f, b, b + 1.1f, 0.08f, Swatch.TimberDark);
            Roof(new Vector3(0.16f, b + 1.1f, 0.3f), 1.5f, 1.06f, 0.46f, 0.14f, Swatch.Tin, Swatch.Weathered, true, Swatch.TimberDark, 12);
            body.Block(new Vector3(0.16f, b + 1.48f, 0.3f), new Vector3(0.7f, 0.2f, 0.26f), Swatch.TimberDark, Swatch.Plank);
            Sign(new Vector3(0.16f, b + 1.06f, -0.4f), 0.9f, 0.2f, "MILL", team);
            body.Block(new Vector3(0.28f, b, -0.42f), new Vector3(1.1f, 0.34f, 0.32f), Swatch.TimberDark, Swatch.Plank);
            body.Push(Matrix4x4.TRS(new Vector3(-0.1f, b + 0.42f, -0.34f), Quaternion.Euler(0, 0, -90), Vector3.one));
            body.Cylinder(Vector3.zero, 0.09f, 0.09f, 0.62f, 8, Swatch.Bark, Swatch.Plank);
            body.Pop();
            Logs(new Vector3(-0.46f, 0, -0.78f), 0.8f, 3);
            for (int i = 0; i < 5; i++) body.Block(new Vector3(0.55f, b + i * 0.07f, 0.42f), new Vector3(0.62f - (i % 2) * 0.05f, 0.06f, 0.36f), i % 2 == 0 ? Swatch.Plank : Swatch.Timber);
            body.Blob(new Vector3(0.78f, 0.02f, -0.74f), new Vector3(0.25f, 0.17f, 0.2f), 8, 3, Swatch.Hay, 0.08f, 6);
            // The derrick over the log pile.
            body.Beam(new Vector3(-0.92f, 0, -0.1f), new Vector3(-0.8f, 1.75f, -0.2f), 0.07f, Swatch.Bark);
            body.Beam(new Vector3(-0.8f, 1.7f, -0.2f), new Vector3(-0.46f, 1.5f, -0.78f), 0.05f, Swatch.Timber);
            body.Beam(new Vector3(-0.46f, 1.5f, -0.78f), new Vector3(-0.46f, 0.86f, -0.78f), 0.015f, Swatch.Iron);
            body.Push(Matrix4x4.TRS(new Vector3(-0.74f, 0.82f, -0.78f), Quaternion.Euler(0, 0, -84), Vector3.one));
            body.Cylinder(Vector3.zero, 0.07f, 0.07f, 0.56f, 7, Swatch.Bark, Swatch.Plank);
            body.Pop();
            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            k.Cylinder(new Vector3(0, -0.015f, 0), 0.32f, 0.32f, 0.03f, 14, Swatch.Iron, Swatch.Stone);
            k.Cylinder(new Vector3(0, 0.015f, 0), 0.08f, 0.08f, 0.02f, 8, Swatch.Brass, Swatch.Brass);
            k.Pop();
            AddSpinner(s, new Vector3(0.28f, b + 0.38f, -0.5f), Vector3.zero, Vector3.forward, 360f, "Saw blade");
            doorX = float.NaN;
        }

        static void GoldMine(Spec s, Swatch team)
        {
            // Rock mound with a timbered adit.
            body.Blob(new Vector3(0.25f, -0.1f, 0.4f), new Vector3(0.8f, 0.85f, 0.6f), 8, 5, Swatch.Rock, 0.12f, 17);
            body.Blob(new Vector3(-0.35f, -0.1f, 0.65f), new Vector3(0.5f, 0.55f, 0.35f), 7, 4, Swatch.RockDark, 0.15f, 23);
            body.Block(new Vector3(0.25f, 0, -0.18f), new Vector3(0.5f, 0.6f, 0.12f), Swatch.Window);
            body.Beam(new Vector3(-0.02f, 0, -0.24f), new Vector3(-0.02f, 0.66f, -0.24f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(0.52f, 0, -0.24f), new Vector3(0.52f, 0.66f, -0.24f), 0.07f, Swatch.TimberDark);
            body.Block(new Vector3(0.25f, 0.62f, -0.24f), new Vector3(0.68f, 0.08f, 0.09f), Swatch.TimberDark);
            // Rails out of the adit and an ore cart heaped with nuggets.
            body.Beam(new Vector3(0.14f, 0.02f, -0.2f), new Vector3(0.14f, 0.02f, -0.98f), 0.03f, Swatch.Iron);
            body.Beam(new Vector3(0.36f, 0.02f, -0.2f), new Vector3(0.36f, 0.02f, -0.98f), 0.03f, Swatch.Iron);
            for (int i = 0; i < 5; i++)
                body.Block(new Vector3(0.25f, 0, -0.3f - i * 0.16f), new Vector3(0.34f, 0.02f, 0.05f), Swatch.TimberDark);
            body.Taper(new Vector3(0.25f, 0.06f, -0.68f), new Vector2(0.24f, 0.3f), new Vector2(0.32f, 0.38f), 0.2f, Swatch.Iron, Swatch.Iron);
            for (int i = 0; i < 5; i++)
                body.Blob(new Vector3(0.18f + (i % 3) * 0.07f, 0.26f + (i / 3) * 0.03f, -0.74f + (i % 2) * 0.1f), Vector3.one * 0.055f, 5, 3, Swatch.GoldFleck, 0.2f, i);
            // Headframe: an A-frame with the hoist wheel and the owner's pennant.
            var apex = new Vector3(-0.5f, 1.95f, -0.3f);
            body.Beam(new Vector3(-0.85f, 0, -0.55f), apex, 0.07f, Swatch.Timber);
            body.Beam(new Vector3(-0.15f, 0, -0.55f), apex, 0.07f, Swatch.Timber);
            body.Beam(new Vector3(-0.5f, 0, 0.25f), apex + new Vector3(0, -0.05f, 0.04f), 0.07f, Swatch.Timber);
            body.Beam(new Vector3(-0.75f, 0.7f, -0.48f), new Vector3(-0.25f, 0.7f, -0.48f), 0.045f, Swatch.Timber);
            body.Beam(new Vector3(-0.66f, 1.25f, -0.42f), new Vector3(-0.34f, 1.25f, -0.42f), 0.045f, Swatch.Timber);
            CrestBoard(new Vector3(0.25f, 0.72f, -0.27f), 0.4f, 0.24f, team);
            LampBox(new Vector3(0.58f, 0.46f, -0.32f));
            body.Blob(new Vector3(0.78f, -0.02f, -0.6f), new Vector3(0.2f, 0.18f, 0.24f), 6, 3, Swatch.RockDark, 0.18f, 6);
            body.Block(new Vector3(-0.5f, 0.02f, 0.02f), new Vector3(0.44f, 0.5f, 0.4f), Swatch.Plank);
            Lean(-0.76f, -0.24f, -0.24f, 0.5f, 0.26f, 0.64f, Swatch.TimberDark);
            body.Beam(apex + new Vector3(0, -0.1f, 0), new Vector3(0.25f, 0.6f, -0.2f), 0.015f, Swatch.Iron);
            FlagPole(s, apex + new Vector3(0, 0.05f, 0), 0.6f);

            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            k.Cylinder(new Vector3(0, -0.025f, 0), 0.26f, 0.26f, 0.05f, 10, Swatch.Iron, Swatch.Brass);
            k.Pop();
            AddSpinner(s, apex + new Vector3(0, -0.12f, -0.1f), Vector3.zero, Vector3.forward, 70f, "Hoist wheel");
        }

        // An open stall under a striped team awning: a plank back wall with a sign, a counter of produce with a brass
        // scale on it, and crates and barrels of stock around it.
        static void Market(Spec s, Swatch team)
        {
            Foundation(1.9f, 1.8f, 0.08f);
            const float b = 0.08f;
            body.Block(new Vector3(0, b - 0.01f, -0.1f), new Vector3(1.75f, 0.05f, 1.45f), Swatch.Plank);
            // Back wall and its team sign board.
            body.Block(new Vector3(0, b, 0.62f), new Vector3(1.7f, 1.45f, 0.1f), Swatch.Weathered, Swatch.TimberDark);
            body.Block(new Vector3(0, b + 1.45f, 0.62f), new Vector3(1.0f, 0.32f, 0.1f), Swatch.Weathered, Swatch.TimberDark);
            // Posts: tall at the back, shorter at the front, so the awning slopes towards the camera.
            for (int i = 0; i < 3; i++)
            {
                float x = -0.8f + i * 0.8f;
                body.Beam(new Vector3(x, b, -0.78f), new Vector3(x, b + 1.08f, -0.78f), 0.06f, Swatch.TimberDark);
                body.Beam(new Vector3(x, b, 0.52f), new Vector3(x, b + 1.42f, 0.52f), 0.06f, Swatch.TimberDark);
            }
            Awning(new Vector3(0, b + 1.48f, 0.55f), 1.86f, 1.45f, 0.42f, team, 6);
            Lantern(new Vector3(0.8f, b + 1.02f, -0.86f));
            HangingSign(new Vector3(-0.8f, b + 1.02f, -0.86f), 0.34f, 0.2f, Swatch.Plank, Swatch.GoldFleck);
            // Counter with produce on top.
            body.Block(new Vector3(0, b, -0.5f), new Vector3(1.45f, 0.5f, 0.34f), Swatch.Timber, Swatch.Plank);
            body.Block(new Vector3(0, b + 0.2f, -0.68f), new Vector3(1.47f, 0.05f, 0.02f), Swatch.TimberDark);
            body.Block(new Vector3(-0.48f, b + 0.5f, -0.5f), new Vector3(0.36f, 0.08f, 0.26f), Swatch.Plank, Swatch.Crop);
            body.Blob(new Vector3(-0.48f, b + 0.56f, -0.5f), new Vector3(0.15f, 0.07f, 0.1f), 6, 3, Swatch.Hay, 0.06f, 5);
            body.Block(new Vector3(-0.08f, b + 0.5f, -0.5f), new Vector3(0.3f, 0.08f, 0.24f), Swatch.Plank, Swatch.Copper);
            // A brass balance on the counter: a post, a beam and two pans.
            const float sx = 0.45f, sy = b + 0.5f, sz = -0.5f;
            body.Cylinder(new Vector3(sx, sy, sz), 0.07f, 0.06f, 0.03f, 8, Swatch.Brass, Swatch.Brass);
            body.Beam(new Vector3(sx, sy, sz), new Vector3(sx, sy + 0.4f, sz), 0.03f, Swatch.Brass);
            body.Beam(new Vector3(sx - 0.2f, sy + 0.38f, sz), new Vector3(sx + 0.2f, sy + 0.4f, sz), 0.025f, Swatch.Brass);
            for (int side = -1; side <= 1; side += 2)
            {
                float px = sx + side * 0.2f, top = sy + 0.38f + (side > 0 ? 0.02f : 0f);
                body.Beam(new Vector3(px, top, sz), new Vector3(px, top - 0.2f, sz), 0.012f, Swatch.Iron);
                body.Cylinder(new Vector3(px, top - 0.22f, sz), 0.07f, 0.09f, 0.03f, 8, Swatch.Brass, Swatch.Brass);
            }
            body.Blob(new Vector3(sx - 0.2f, sy + 0.2f, sz), new Vector3(0.04f, 0.035f, 0.04f), 5, 3, Swatch.GoldFleck);
            // Stock: crates stacked at the side, barrels behind the counter, a sack by the front post.
            Crate(new Vector3(-0.72f, b, 0.15f), 0.3f, 8f);
            Crate(new Vector3(-0.7f, b + 0.3f, 0.17f), 0.22f, -14f);
            Crate(new Vector3(0.75f, b, -0.05f), 0.28f, -20f);
            Barrel(new Vector3(0.4f, b, 0.3f));
            Barrel(new Vector3(0.72f, b, 0.35f), 0.9f);
            Logs(new Vector3(-0.2f, b, 0.3f), 0.6f, 2);
            body.Blob(new Vector3(0.88f, b + 0.12f, -0.9f), new Vector3(0.12f, 0.14f, 0.1f), 6, 3, Swatch.Canvas, 0.05f, 2);
        }

        static void Saloon(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.75f, 0.12f);
            const float b = 0.12f, fz = -0.62f;
            body.Block(new Vector3(0, b, 0.15f), new Vector3(1.6f, 1.6f, 1.3f), Swatch.BarnRed, Swatch.Shingle);
            Roof(new Vector3(0, b + 1.6f, 0.2f), 1.6f, 1.2f, 0.5f, 0.06f, Swatch.Tin, Swatch.BarnRed, false, Swatch.TimberDark, 8);
            StovePipe(s, new Vector3(-0.5f, b + 1.72f, 0.5f), 0.55f, true);
            // Tall false front with a crown, a brass-framed team sign, and a balcony over the swing doors.
            body.Block(new Vector3(0, b, fz), new Vector3(1.78f, 2.15f, 0.1f), Swatch.BarnRed, Swatch.BarnRed);
            body.Block(new Vector3(0, b + 2.15f, fz), new Vector3(1.05f, 0.2f, 0.1f), Swatch.BarnRed, Swatch.BarnRed);
            body.Block(new Vector3(0, b + 2.12f, fz - 0.02f), new Vector3(1.84f, 0.06f, 0.14f), Swatch.TimberDark);
            Sign(new Vector3(0, b + 1.66f, fz - 0.09f), 1.62f, 0.36f, "SALOON", team);
            Deck(0, -0.88f, 1.84f, 0.46f, b, 8);
            Opening(-0.45f, b + 1.0f, fz - 0.05f, 0.3f, 0.48f);
            Opening(0.45f, b + 1.0f, fz - 0.05f, 0.3f, 0.48f);
            Opening(0, b, fz - 0.05f, 0.5f, 0.62f, Swatch.Window, Swatch.TimberDark);
            body.Block(new Vector3(-0.12f, b + 0.22f, fz - 0.1f), new Vector3(0.22f, 0.32f, 0.03f), Swatch.Timber);
            body.Block(new Vector3(0.12f, b + 0.22f, fz - 0.1f), new Vector3(0.22f, 0.32f, 0.03f), Swatch.Timber);
            Opening(-0.6f, b + 0.25f, fz - 0.05f, 0.3f, 0.32f);
            Opening(0.6f, b + 0.25f, fz - 0.05f, 0.3f, 0.32f);
            body.Block(new Vector3(0, b + 0.88f, -0.86f), new Vector3(1.86f, 0.06f, 0.5f), Swatch.Plank, Swatch.Plank);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.86f + i * (1.72f / 3f);
                body.Beam(new Vector3(x, b - 0.02f, -1.06f), new Vector3(x, b + 0.88f, -1.06f), 0.06f, Swatch.TimberDark);
                body.Beam(new Vector3(x, b + 0.94f, -1.06f), new Vector3(x, b + 1.2f, -1.06f), 0.04f, Swatch.TimberDark);
            }
            body.Beam(new Vector3(-0.9f, b + 1.2f, -1.06f), new Vector3(0.9f, b + 1.2f, -1.06f), 0.04f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.9f, b + 1.05f, -1.06f), new Vector3(0.9f, b + 1.05f, -1.06f), 0.025f, Swatch.Plank);
            // Barrels and crates stacked by the door; a hitching rail out front.
            Barrel(new Vector3(0.78f, 0.12f, 0.15f));
            Barrel(new Vector3(0.82f, 0.12f, 0.45f), 0.95f);
            Crate(new Vector3(-0.8f, 0.12f, 0.2f), 0.26f, 12f);
            Crate(new Vector3(-0.78f, 0.38f, 0.22f), 0.2f, -8f);
            Crate(new Vector3(-0.82f, 0.12f, 0.5f), 0.24f, 30f);
            HitchRail(0.35f, 0.9f, -1.28f);
            // Buildings lane: a sign swinging under the balcony and lanterns on the posts.
            HangingSign(new Vector3(0.55f, b + 0.86f, -1.0f), 0.36f, 0.18f, Swatch.Plank, team);
            Lantern(new Vector3(-0.86f, b + 0.8f, -1.12f));
            Lantern(new Vector3(0.86f, b + 0.8f, -1.12f));
        }

        static void Generator(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.8f);
            const float b = 0.1f;
            // Brick boiler house with an iron roof and parapet.
            body.Block(new Vector3(-0.25f, b, 0.2f), new Vector3(1.25f, 0.98f, 1.25f), Swatch.Brick);
            Roof(new Vector3(-0.25f, b + 0.98f, 0.2f), 1.25f, 1.25f, 0.46f, 0.12f, Swatch.Tin, Swatch.Brick, true, Swatch.TimberDark, 31);
            // A glazed lantern along the ridge lights the engine floor.
            body.Block(new Vector3(-0.05f, b + 1.32f, 0.2f), new Vector3(0.62f, 0.24f, 0.32f), Swatch.TimberDark);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.25f + i * 0.2f, b + 1.38f, 0.035f), new Vector3(0.14f, 0.14f, 0.02f), Swatch.Window);
            for (int i = 0; i < 3; i++) lit.Block(new Vector3(-0.25f + i * 0.2f, b + 1.39f, 0.022f), new Vector3(0.11f, 0.11f, 0.012f), Swatch.Hay);
            body.Gable(new Vector3(-0.05f, b + 1.56f, 0.2f), 0.62f, 0.32f, 0.14f, 0.07f, Swatch.Shingle, Swatch.TimberDark, true);
            // Tall windows between brick piers down the side.
            for (int i = 0; i < 3; i++) body.Block(new Vector3(0.39f, b, -0.36f + i * 0.56f), new Vector3(0.07f, 0.95f, 0.12f), Swatch.Brick, Swatch.Stone);
            for (int i = 0; i < 2; i++) { body.Block(new Vector3(0.385f, b + 0.34f, -0.08f + i * 0.56f), new Vector3(0.03f, 0.44f, 0.3f), Swatch.Paint); body.Block(new Vector3(0.4f, b + 0.37f, -0.08f + i * 0.56f), new Vector3(0.02f, 0.38f, 0.24f), Swatch.Window); }
            Opening(-0.25f, b, -0.43f, 0.42f, 0.6f, Swatch.Iron, Swatch.Stone);
            body.Block(new Vector3(-0.25f, b + 0.7f, -0.44f), new Vector3(1.28f, 0.06f, 0.05f), Swatch.Stone);
            Sign(new Vector3(-0.25f, b + 0.96f, -0.56f), 1.05f, 0.24f, "POWER", team);
            // The coal heap that feeds it, and a shovel.
            body.Blob(new Vector3(-0.72f, 0.06f, -0.74f), new Vector3(0.26f, 0.2f, 0.2f), 7, 3, Swatch.FeltBlack, 0.16f, 5);
            body.Beam(new Vector3(-0.5f, 0.1f, -0.8f), new Vector3(-0.42f, 0.6f, -0.62f), 0.03f, Swatch.Timber);
            LampBox(new Vector3(0.3f, b + 0.5f, -0.5f));
            glow.Block(new Vector3(-0.68f, b + 0.4f, -0.45f), new Vector3(0.18f, 0.22f, 0.02f), Swatch.Electric);
            glow.Block(new Vector3(0.18f, b + 0.4f, -0.45f), new Vector3(0.18f, 0.22f, 0.02f), Swatch.Electric);
            // Tall chimney: its smoke is the generator's heartbeat.
            body.Taper(new Vector3(-0.55f, b + 1.05f, 0.5f), new Vector2(0.34f, 0.34f), new Vector2(0.25f, 0.25f), 1.4f, Swatch.Brick, Swatch.Iron);
            body.Block(new Vector3(-0.55f, b + 2.45f, 0.5f), new Vector3(0.32f, 0.08f, 0.32f), Swatch.Iron);
            s.Smoke.Add(new Vector3(-0.55f, b + 2.55f, 0.5f));
            // The coil out front, piped in brass from the boiler.
            body.Block(new Vector3(0.55f, b, -0.5f), new Vector3(0.44f, 0.14f, 0.44f), Swatch.Stone);
            Coil(new Vector3(0.55f, b + 0.14f, -0.5f), 0.85f, 0.13f);
            life.Sparks.Add(new Vector3(0.55f, b + 1.1f, -0.5f));
            body.Beam(new Vector3(0.37f, b + 0.55f, 0.1f), new Vector3(0.55f, b + 0.55f, -0.35f), 0.05f, Swatch.Brass);
            body.Beam(new Vector3(0.37f, b + 0.3f, 0.3f), new Vector3(0.75f, b + 0.3f, 0.3f), 0.05f, Swatch.Brass);
            Logs(new Vector3(0.62f, b, 0.55f), 0.6f, 3);

            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            k.Cylinder(new Vector3(0, -0.03f, 0), 0.28f, 0.28f, 0.06f, 10, Swatch.Iron, Swatch.Brass);
            k.Pop();
            AddSpinner(s, new Vector3(0.6f, b + 0.42f, 0.2f), Vector3.zero, Vector3.forward, 160f, "Flywheel");
        }

        // An open-fronted forge of field stone under a low tin roof: a brick hearth and a stout chimney, the
        // anvil out front, a wheel waiting for its tyre, horseshoes on the beam.
        static void Smithy(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.7f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.62f), new Vector3(1.6f, 0.95f, 0.26f), Swatch.Whitewash);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                body.Block(new Vector3(sx * 0.72f, b, 0.24f), new Vector3(0.18f, 0.95f, 0.7f), Swatch.Whitewash);
                Post(sx * 0.74f, -0.56f, b, b + 0.95f, 0.1f, Swatch.TimberDark);
                body.Beam(new Vector3(sx * 0.74f, b + 0.66f, -0.56f), new Vector3(sx * 0.5f, b + 0.92f, -0.56f), 0.05f, Swatch.TimberDark);
            }
            body.Block(new Vector3(0, b + 0.9f, -0.56f), new Vector3(1.66f, 0.1f, 0.1f), Swatch.TimberDark);
            Roof(new Vector3(0, b + 0.98f, 0.1f), 1.6f, 1.3f, 0.5f, 0.14f, Swatch.Shingle, Swatch.Whitewash, true, Swatch.TimberDark, 17);
            Sign(new Vector3(0.2f, b + 0.96f, -0.68f), 1.1f, 0.25f, "SMITHY", team);
            // Hearth, hood and chimney.
            body.Block(new Vector3(-0.34f, b, 0.26f), new Vector3(0.66f, 0.42f, 0.5f), Swatch.Brick, Swatch.FeltBlack);
            body.Taper(new Vector3(-0.34f, b + 0.64f, 0.32f), new Vector2(0.66f, 0.5f), new Vector2(0.36f, 0.36f), 0.36f, Swatch.Brick, Swatch.Brick);
            body.Taper(new Vector3(-0.34f, b + 0.98f, 0.36f), new Vector2(0.42f, 0.42f), new Vector2(0.32f, 0.32f), 1.0f, Swatch.Brick, Swatch.FeltBlack);
            body.Block(new Vector3(-0.34f, b + 1.94f, 0.36f), new Vector3(0.42f, 0.08f, 0.42f), Swatch.Stone);
            s.Smoke.Add(new Vector3(-0.34f, b + 2.12f, 0.36f));
            life.Forges.Add(new Vector3(-0.34f, b + 0.48f, 0.04f));
            lit.Block(new Vector3(-0.34f, b + 0.42f, 0.16f), new Vector3(0.4f, 0.05f, 0.26f), Swatch.Hay);
            // The anvil on its stump, a slack tub, a wheel, horseshoes, tongs on the wall.
            body.Cylinder(new Vector3(0.2f, b, -0.42f), 0.12f, 0.11f, 0.24f, 8, Swatch.Bark, Swatch.Plank);
            body.Taper(new Vector3(0.2f, b + 0.24f, -0.42f), new Vector2(0.14f, 0.1f), new Vector2(0.34f, 0.12f), 0.13f, Swatch.Iron, Swatch.Iron);
            Barrel(new Vector3(0.56f, b, -0.18f), 0.85f);
            CartWheel(new Vector3(0.8f, 0.3f, -0.72f), 0.28f, Quaternion.Euler(14f, -16f, 0f));
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(0.3f + i * 0.13f, b + 0.35f, 0.46f), new Vector3(0.3f + i * 0.13f, b + 0.75f, 0.46f), 0.03f, Swatch.Iron);
            WoodPile(new Vector3(-0.78f, 0, -0.74f), 0.3f, 2);
            HangingSign(new Vector3(0.78f, b + 0.88f, -0.8f), 0.34f, 0.22f, Swatch.TimberDark, Swatch.Iron, 0.2f);
            Lantern(new Vector3(-0.7f, b + 0.88f, -0.68f));
        }

        static void Sheriff(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.75f);
            const float b = 0.1f, fz = -0.6f;
            // A stone jail behind a boarded front: a plank roof falling to the back, a stovepipe, barred windows in the side.
            body.Block(new Vector3(0, b, 0.12f), new Vector3(1.6f, 1.05f, 1.35f), Swatch.Stone);
            bool plain = !RoofByLook(new Vector3(0, b + 1.05f, 0.15f), 1.6f, 1.3f, 0.42f, 0.1f, Swatch.Timber, true, 3);
            if (plain) Slab(new Vector3(-0.88f, b + 1.42f, fz + 0.05f), new Vector3(0.88f, b + 1.42f, fz + 0.05f), new Vector3(0.88f, b + 1.02f, 0.9f), new Vector3(-0.88f, b + 1.02f, 0.9f), 0.07f, Swatch.Shingle);
            for (int e = -1; e <= 1; e += 2)
            {
                var q0 = new Vector3(e * 0.8f, b + 1.05f, -0.55f); var q1 = new Vector3(q0.x, b + 1.42f, -0.55f); var q2 = new Vector3(q0.x, b + 1.05f, 0.8f);
                if (plain && e < 0) body.Tri(q2, q1, q0, Swatch.Timber); else if (plain) body.Tri(q0, q1, q2, Swatch.Timber);
                body.Block(new Vector3(e * 0.81f, b + 0.48f, 0.25f), new Vector3(0.03f, 0.34f, 0.42f), Swatch.FeltBlack);
                for (int i = 0; i < 3; i++) body.Block(new Vector3(e * 0.83f, b + 0.48f, 0.12f + i * 0.13f), new Vector3(0.02f, 0.34f, 0.03f), Swatch.Iron);
            }
            body.Cylinder(new Vector3(-0.45f, b + 1.15f, 0.35f), 0.06f, 0.06f, 0.6f, 6, Swatch.Iron, Swatch.Iron);
            body.Cylinder(new Vector3(-0.45f, b + 1.75f, 0.35f), 0.1f, 0.03f, 0.07f, 6, Swatch.Iron, Swatch.Iron);
            // The front: boards, carried up in a step, with a cornice.
            body.Block(new Vector3(0, b, fz), new Vector3(1.75f, 1.55f, 0.12f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, b + 1.55f, fz), new Vector3(0.95f, 0.22f, 0.12f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, b + 1.5f, fz - 0.03f), new Vector3(1.84f, 0.06f, 0.18f), Swatch.TimberDark);
            body.Block(new Vector3(0, b + 1.77f, fz - 0.03f), new Vector3(1.03f, 0.06f, 0.18f), Swatch.TimberDark);
            // The star on its own round board over the cornice, so the jail is known by its outline; it leans back to the camera.
            body.Push(Matrix4x4.TRS(new Vector3(0, b + 1.93f, fz - 0.06f), Quaternion.Euler(24f, 0f, 0f), Vector3.one));
            body.Push(Matrix4x4.TRS(new Vector3(0, 0, 0.05f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one));
            body.Cylinder(Vector3.zero, 0.31f, 0.31f, 0.04f, 12, Swatch.TimberDark, Swatch.Timber);
            body.Pop();
            Star(body, Vector3.zero, 0.28f, 0.05f, Swatch.Brass);
            body.Pop();
            Sign(new Vector3(0, b + 1.13f, fz - 0.1f), 1.56f, 0.32f, "SHERIFF", team);
            // Team-painted door, a barred window, a plank awning on posts, and a hitching post.
            Opening(-0.35f, b, fz - 0.06f, 0.36f, 0.68f, team, Swatch.TimberDark);
            Opening(0.4f, b + 0.4f, fz - 0.06f, 0.4f, 0.32f);
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(0.25f + i * 0.1f, b + 0.4f, fz - 0.11f), new Vector3(0.25f + i * 0.1f, b + 0.72f, fz - 0.11f), 0.022f, Swatch.Iron);
            var p = new Vector3[8];
            p[0] = new Vector3(-0.88f, b + 0.86f, -1.05f); p[1] = new Vector3(0.88f, b + 0.86f, -1.05f);
            p[2] = new Vector3(0.88f, b + 0.98f, fz - 0.06f); p[3] = new Vector3(-0.88f, b + 0.98f, fz - 0.06f);
            for (int i = 0; i < 4; i++) p[i + 4] = p[i] + Vector3.up * 0.05f;
            body.Hexa(p, Swatch.Cedar, Swatch.Cedar, true);
            body.Beam(new Vector3(-0.82f, b, -1.0f), new Vector3(-0.82f, b + 0.88f, -1.0f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(0.82f, b, -1.0f), new Vector3(0.82f, b + 0.88f, -1.0f), 0.06f, Swatch.TimberDark);
            Deck(0, -0.84f, 1.78f, 0.42f, b, 7);
            // Rewards posted by the door, a bench, the hitching rail.
            for (int i = 0; i < 2; i++) body.Block(new Vector3(0.02f, b + 0.36f + i * 0.2f, fz - 0.075f), new Vector3(0.13f, 0.17f, 0.012f), Swatch.Canvas);
            body.Block(new Vector3(0.45f, b + 0.14f, fz - 0.16f), new Vector3(0.52f, 0.04f, 0.16f), Swatch.Plank);
            HitchRail(0.3f, 0.88f, -1.2f);
            doorX = -0.35f;
            FlagPole(s, new Vector3(0.65f, b + 1.1f, 0.6f), 1.1f);
            Lantern(new Vector3(-0.35f, b + 0.82f, -0.95f));
        }

        // A yard with a lane of targets: a low store with a shake roof, round butts on posts before straw, a firing rail with
        // bottles on it, and a line of cloth between two poles.
        static void ShootingRange(Spec s, Swatch team)
        {
            Fence(new Vector3(-0.95f, 0, 0.94f), new Vector3(0.95f, 0, 0.94f));
            Fence(new Vector3(0.95f, 0, -0.5f), new Vector3(0.95f, 0, 0.94f));
            body.Block(new Vector3(-0.52f, 0, 0.36f), new Vector3(0.78f, 0.74f, 0.9f), Swatch.Weathered);
            Frame(new Vector3(-0.52f, 0, 0.36f), 0.78f, 0.74f, 0.9f, Swatch.TimberDark);
            Roof(new Vector3(-0.52f, 0.74f, 0.36f), 0.78f, 0.9f, 0.4f, 0.12f, Swatch.Tin, Swatch.Weathered, true, Swatch.TimberDark, 14);
            Opening(-0.66f, 0.03f, -0.1f, 0.26f, 0.52f, Swatch.TimberDark, Swatch.Timber);
            Opening(-0.32f, 0.3f, -0.1f, 0.2f, 0.2f);
            // Its porch, and a painted target on a board over it: the trade, from across the street.
            Deck(-0.52f, -0.28f, 0.84f, 0.34f, 0.04f, 4);
            Lean(-0.97f, -0.07f, -0.46f, 0.6f, -0.08f, 0.72f, Swatch.Shingle);
            Post(-0.92f, -0.42f, 0, 0.62f, 0.05f, Swatch.TimberDark);
            Post(-0.12f, -0.42f, 0, 0.62f, 0.05f, Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(-0.52f, 0.98f, -0.2f), Quaternion.Euler(-66f, 0, 0), Vector3.one));
            body.Cylinder(Vector3.zero, 0.24f, 0.24f, 0.04f, 9, Swatch.TimberDark, Swatch.Canvas);
            body.Cylinder(new Vector3(0, 0.04f, 0), 0.16f, 0.16f, 0.01f, 9, team, team);
            body.Cylinder(new Vector3(0, 0.05f, 0), 0.07f, 0.07f, 0.01f, 8, Swatch.Canvas, Swatch.Canvas);
            body.Pop();
            // A rack of rifles against the store.
            for (int i = 0; i < 3; i++) body.Beam(new Vector3(-0.98f + i * 0.02f, 0.02f, -0.02f + i * 0.14f), new Vector3(-0.92f, 0.62f, 0.02f + i * 0.14f), 0.03f, i == 1 ? Swatch.Iron : Swatch.Timber);
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector3(0.16f + i * 0.31f, 0, 0.6f - i * 0.12f);
                float y = 0.62f + (i == 1 ? 0.2f : 0f);
                Post(at.x, at.z, 0, y, 0.05f, Swatch.TimberDark);
                body.Push(Matrix4x4.TRS(at + new Vector3(0, y, -0.05f), Quaternion.Euler(-90, 0, 0), Vector3.one));
                body.Cylinder(Vector3.zero, 0.19f, 0.19f, 0.04f, 10, Swatch.Canvas, Swatch.Canvas);
                body.Cylinder(new Vector3(0, 0.04f, 0), 0.13f, 0.13f, 0.01f, 10, team, team);
                body.Cylinder(new Vector3(0, 0.05f, 0), 0.07f, 0.07f, 0.01f, 8, Swatch.Canvas, Swatch.FeltBlack);
                body.Pop();
                body.Block(at + new Vector3(0, 0, 0.12f), new Vector3(0.3f, 0.28f, 0.2f), Swatch.Hay, Swatch.Hay);
            }
            // The firing rail, bottles on it, spent crates, the flag.
            body.Block(new Vector3(0.28f, 0.34f, -0.7f), new Vector3(1.1f, 0.05f, 0.16f), Swatch.Plank);
            for (int i = 0; i < 3; i++) Post(-0.22f + i * 0.5f, -0.7f, 0, 0.34f, 0.07f, Swatch.TimberDark);
            for (int i = 0; i < 3; i++) body.Cylinder(new Vector3(-0.1f + i * 0.34f, 0.39f, -0.7f), 0.028f, 0.014f, 0.13f, 5, i % 2 == 0 ? Swatch.Pine : Swatch.Copper, Swatch.Plank);
            Post(0.94f, -0.86f, 0, 1.24f, 0.06f, Swatch.Timber);
            Crate(new Vector3(-0.72f, 0, -0.5f), 0.26f, 20f);
            FlagPole(s, new Vector3(0.94f, 1.22f, -0.86f), 0.6f);
            doorX = -0.66f;
        }

        // A tall barn with a broken-backed roof, its end to the street: crossed doors, a hayloft under a hoist beam, a vane.
        // A paddock beside it with a trough and horses at the rail.
        static void Stable(Spec s, Swatch team)
        {
            Foundation(2.0f, 1.8f, 0.08f);
            const float b = 0.08f, x0 = -0.5f, fz = -0.5f;
            body.Block(new Vector3(x0, b, fz + 0.66f), new Vector3(1.62f, 0.82f, 1.32f), Swatch.Timber);
            for (int sx = -1; sx <= 1; sx += 2) Post(x0 + sx * 0.8f, fz, b, b + 0.82f, 0.09f, Swatch.Paint);
            Gambrel(new Vector3(x0, b + 0.82f, fz + 0.66f), 1.62f, 1.32f, 0.92f, 0.12f, Swatch.Shingle, Swatch.Timber, Swatch.Plank);
            // Windows down the paddock side.
            for (int i = 0; i < 1; i++) { body.Block(new Vector3(x0 + 0.815f, b + 0.36f, fz + 0.4f + i * 0.5f), new Vector3(0.03f, 0.3f, 0.28f), Swatch.Paint); body.Block(new Vector3(x0 + 0.83f, b + 0.39f, fz + 0.4f + i * 0.5f), new Vector3(0.02f, 0.24f, 0.22f), Swatch.Window); }
            // Double doors, crossed, one ajar; the hayloft above with hay showing.
            for (int i = 0; i < 2; i++)
            {
                float x = x0 - 0.3f + i * 0.6f;
                body.Block(new Vector3(x, b, fz - 0.02f), new Vector3(0.56f, 0.7f, 0.04f), Swatch.TimberDark);
                body.Beam(new Vector3(x - 0.25f, b + 0.04f, fz - 0.05f), new Vector3(x + 0.25f, b + 0.66f, fz - 0.05f), 0.045f, Swatch.Paint);
                body.Beam(new Vector3(x + 0.25f, b + 0.04f, fz - 0.05f), new Vector3(x - 0.25f, b + 0.66f, fz - 0.05f), 0.045f, Swatch.Paint);
            }
            body.Block(new Vector3(x0, b + 0.7f, fz - 0.05f), new Vector3(1.3f, 0.06f, 0.08f), Swatch.Paint);
            Opening(x0, b + 1.02f, fz, 0.4f, 0.36f, Swatch.FeltBlack, Swatch.Paint);
            body.Blob(new Vector3(x0, b + 1.06f, fz - 0.06f), new Vector3(0.17f, 0.12f, 0.1f), 6, 3, Swatch.Hay, 0.12f, 3);
            body.Beam(new Vector3(x0, b + 1.56f, fz), new Vector3(x0, b + 1.56f, fz - 0.4f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(x0, b + 1.54f, fz - 0.34f), new Vector3(x0, b + 1.1f, fz - 0.34f), 0.014f, Swatch.Canvas);
            Sign(new Vector3(x0, b + 0.77f, fz - 0.08f), 1.06f, 0.24f, "STABLE", team);
            LampBox(new Vector3(x0 - 0.72f, b + 0.5f, fz - 0.1f));
            // A vent on the ridge and the vane.
            body.Block(new Vector3(x0, b + 1.68f, 0.3f), new Vector3(0.28f, 0.2f, 0.28f), Swatch.Paint);
            body.Cylinder(new Vector3(x0, b + 1.88f, 0.3f), 0.25f, 0f, 0.18f, 4, Swatch.Shingle, Swatch.Shingle, false, 45f);
            body.Beam(new Vector3(x0, b + 2.02f, 0.3f), new Vector3(x0, b + 2.3f, 0.3f), 0.02f, Swatch.Brass);
            body.Push(new Vector3(x0, b + 2.22f, 0.3f), 24f);
            body.Block(Vector3.zero, new Vector3(0.3f, 0.07f, 0.02f), Swatch.Brass);
            body.Pop();
            // The paddock.
            Fence(new Vector3(0.5f, 0, -0.62f), new Vector3(1.42f, 0, -0.62f), Swatch.Timber);
            Fence(new Vector3(1.42f, 0, -0.62f), new Vector3(1.42f, 0, 0.9f), Swatch.Timber);
            Fence(new Vector3(0.5f, 0, 0.9f), new Vector3(1.42f, 0, 0.9f), Swatch.Timber);
            Trough(new Vector3(1.22f, 0, 0.5f), 0.5f, false);
            body.Blob(new Vector3(0.64f, 0f, 0.62f), new Vector3(0.22f, 0.26f, 0.2f), 7, 3, Swatch.Hay, 0.1f, 9);
            body.Push(new Vector3(0.92f, 0, 0.1f), 70f, 0.9f);
            HorseShape(body, team, false);
            body.Pop();
            HitchedHorse(new Vector3(0.62f, 0f, -0.76f), 196f, team);
            doorX = x0;
        }

        static void TeslaWorkshop(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.25f), new Vector3(1.55f, 0.3f, 1.1f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(0, b + 0.3f, 0.25f), new Vector3(1.5f, 0.6f, 1.05f), Swatch.Iron, Swatch.Iron);
            // Sawtooth roof: three teeth with glazed faces towards the street (a build's look roofs it behind the glazed front).
            bool teeth = !RoofByLook(new Vector3(0, b + 0.9f, 0.27f), 1.5f, 1.02f, 0.46f, 0.1f, Swatch.Iron, true, 5);
            if (!teeth) body.Block(new Vector3(0, b + 0.9f, -0.25f), new Vector3(1.5f, 0.42f, 0.06f), Swatch.Iron);
            var p = new Vector3[8];
            for (int i = 0; i < 3; i++)
            {
                float x0 = -0.75f + i * 0.5f, x1 = x0 + 0.5f;
                p[0] = new Vector3(x0, b + 0.9f, -0.28f); p[1] = new Vector3(x1, b + 0.9f, -0.28f);
                p[2] = new Vector3(x1, b + 0.9f, 0.78f); p[3] = new Vector3(x0, b + 0.9f, 0.78f);
                p[4] = new Vector3(x0, b + 1.32f, -0.28f); p[5] = new Vector3(x1, b + 1.32f, -0.28f);
                p[6] = new Vector3(x1, b + 0.92f, 0.78f); p[7] = new Vector3(x0, b + 0.92f, 0.78f);
                if (teeth) body.Hexa(p, Swatch.Iron, Swatch.Shingle);
                body.Quad(new Vector3(x0 + 0.04f, b + 0.95f, -0.29f), new Vector3(x0 + 0.04f, b + 1.28f, -0.29f),
                    new Vector3(x1 - 0.04f, b + 1.28f, -0.29f), new Vector3(x1 - 0.04f, b + 0.95f, -0.29f), Swatch.Window);
                glow.Quad(new Vector3(x0 + 0.08f, b + 0.99f, -0.3f), new Vector3(x0 + 0.08f, b + 1.24f, -0.3f),
                    new Vector3(x1 - 0.08f, b + 1.24f, -0.3f), new Vector3(x1 - 0.08f, b + 0.99f, -0.3f), Swatch.Electric);
            }
            Opening(0, b, -0.3f, 0.42f, 0.62f, Swatch.TimberDark, Swatch.Brass);
            CrestBoard(new Vector3(0, b + 0.68f, -0.34f), 0.72f, 0.2f, team);
            for (int i = 0; i < 4; i++) body.Block(new Vector3(-0.75f + i * 0.5f, b + 0.3f, -0.29f), new Vector3(0.05f, 0.62f, 0.05f), Swatch.Copper);
            StovePipe(s, new Vector3(0.6f, b + 0.95f, 0.5f), 0.9f, true);
            // Twin coils at the front corners and a spark gap arcing between them while powered.
            Coil(new Vector3(-0.62f, b, -0.6f), 1.35f, 0.11f);
            Coil(new Vector3(0.62f, b, -0.6f), 1.35f, 0.11f);
            var a = new Vector3(-0.62f, b + 1.5f, -0.6f);
            var c = new Vector3(0.62f, b + 1.5f, -0.6f);
            var prev = a;
            for (int i = 1; i <= 6; i++)
            {
                var next = Vector3.Lerp(a, c, i / 6f) + (i < 6 ? new Vector3(0, (i % 2 == 0 ? 0.08f : -0.07f), 0) : Vector3.zero);
                glow.Beam(prev, next, 0.03f, Swatch.Electric);
                prev = next;
            }
            life.Sparks.Add(a);
            life.Sparks.Add(c);
            body.Beam(new Vector3(-0.62f, b + 0.5f, -0.55f), new Vector3(-0.62f, b + 0.5f, -0.3f), 0.04f, Swatch.Brass);
            body.Beam(new Vector3(0.62f, b + 0.5f, -0.55f), new Vector3(0.62f, b + 0.5f, -0.3f), 0.04f, Swatch.Brass);
            Crate(new Vector3(0.72f, b, 0.6f), 0.24f, 10f);
        }

        /// <summary>
        /// A stone gun tower on a 2x2 footprint: a battered foot, a tapering shaft with slits, a timber fighting deck on
        /// brackets under an open shake roof, the side's banners down its faces. The inner one is taller and stronger: four
        /// buttresses, a second ring of cloth and a two-step roof. `shaft` is the wall's height.
        /// </summary>
        static void LaneTower(Spec s, Swatch team, float shaft, bool inner)
        {
            shaft -= 0.6f;
            body.Cylinder(Vector3.zero, 0.94f, 0.82f, 0.3f, 8, Swatch.RockDark, Swatch.Stone, true, 22.5f);
            body.Cylinder(new Vector3(0, 0.3f, 0), 0.76f, 0.62f, 0.5f, 8, Swatch.Stone, Swatch.Stone, true, 22.5f);
            body.Cylinder(new Vector3(0, 0.8f, 0), 0.58f, 0.5f, shaft - 0.8f, 8, Swatch.Stone, Swatch.Stone, false, 22.5f);
            body.Cylinder(new Vector3(0, shaft * 0.62f, 0), 0.585f, 0.575f, 0.09f, 8, Swatch.RockDark, Swatch.RockDark, true, 22.5f);
            Opening(0, 0.3f, -0.68f, 0.34f, 0.56f, Swatch.TimberDark, Swatch.RockDark);
            if (inner)
                for (int i = 0; i < 4; i++)
                {
                    body.Push(Vector3.zero, 45f + i * 90f);
                    body.Taper(new Vector3(0, 0, -0.78f), new Vector2(0.3f, 0.36f), new Vector2(0.22f, 0.16f), shaft * 0.72f, Swatch.Stone, Swatch.RockDark, new Vector2(0, 0.2f));
                    body.Pop();
                }
            // The fighting deck: brackets, planks, a breastwork with gaps, and posts to the roof.
            const float r = 0.76f;
            body.Cylinder(new Vector3(0, shaft, 0), r, r, 0.08f, 8, Swatch.TimberDark, Swatch.Plank, true, 22.5f);
            for (int i = 0; i < 8; i++)
            {
                body.Push(Vector3.zero, i * 45f);
                body.Beam(new Vector3(0, shaft - 0.3f, -0.5f), new Vector3(0, shaft, -0.7f), 0.06f, Swatch.TimberDark);
                body.Block(new Vector3(0, shaft + 0.08f, -0.68f), new Vector3(0.42f, i % 2 == 0 ? 0.28f : 0.36f, 0.06f), i % 2 == 0 ? Swatch.Plank : Swatch.Timber);
                body.Pop();
            }
            for (int i = 0; i < 4; i++)
            {
                body.Push(Vector3.zero, 45f + i * 90f);
                body.Block(new Vector3(0, shaft + 0.08f, -0.6f), new Vector3(0.07f, 0.92f, 0.07f), Swatch.TimberDark);
                body.Pop();
            }
            float eave = shaft + 0.98f;
            body.Cylinder(new Vector3(0, eave - 0.05f, 0), 0.8f, 0.8f, 0.06f, 8, Swatch.TimberDark, Swatch.TimberDark, false, 22.5f);
            body.Cylinder(new Vector3(0, eave, 0), 0.88f, inner ? 0.4f : 0.05f, inner ? 0.34f : 0.62f, 8, Swatch.Cedar, Swatch.Cedar, true, 22.5f);
            if (inner)
            {
                body.Cylinder(new Vector3(0, eave + 0.34f, 0), 0.32f, 0.32f, 0.14f, 8, Swatch.TimberDark, Swatch.TimberDark, false, 22.5f);
                body.Cylinder(new Vector3(0, eave + 0.46f, 0), 0.5f, 0.04f, 0.44f, 8, Swatch.Cedar, Swatch.Cedar, true, 22.5f);
            }
            // The side's colour: a banner down the front, and the flag.
            Banner(new Vector3(0, shaft - 0.26f, -0.6f), 0.4f, inner ? 1.0f : 0.8f, team);
            FlagPole(s, new Vector3(0, eave + (inner ? 0.86f : 0.58f), 0), 0.5f);
            LampBox(new Vector3(0.34f, 0.72f, -0.72f));
            // A swivel cannon on the deck, its barrel run out over the breastwork toward the target.
            var k = part.Clear();
            k.Block(new Vector3(0, 0f, 0.3f), new Vector3(0.26f, 0.14f, 0.36f), Swatch.TimberDark, Swatch.Timber);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.2f, 0.2f), Quaternion.Euler(84f, 0f, 0f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.1f, 0.075f, 0.9f, 8, Swatch.Iron, Swatch.Iron);
            k.Cylinder(new Vector3(0, 0.83f, 0), 0.1f, 0.1f, 0.07f, 8, Swatch.Brass, Swatch.Iron);
            k.Pop();
            SetTurret(new Vector3(0, shaft + 0.32f, 0f), new Vector3(0, 0.29f, 1.1f), "Cannon");
            doorX = 0f;
        }

        // The gun platform: squat legs, sandbags round the deck and a flat cloth shade over the drum gun.
        static void GatlingTower(Spec s, Swatch team)
        {
            TowerLegs(s, team, 1.95f, 0.42f, 0.36f);
            const float deck = 1.95f, y = 0.27f;
            for (int i = 0; i < 4; i++)
            {
                body.Push(Vector3.zero, i * 90f);
                for (int j = 0; j < 3; j++) body.Block(new Vector3(-0.29f + j * 0.29f, deck + 0.08f, -0.42f), new Vector3(0.28f, 0.14f, 0.17f), j == 1 ? Swatch.Hay : Swatch.Canvas);
                for (int j = 0; j < 2; j++) body.Block(new Vector3(-0.15f + j * 0.3f, deck + 0.21f, -0.42f), new Vector3(0.28f, 0.12f, 0.15f), j == 1 ? Swatch.Canvas : Swatch.Hay);
                Post(-0.42f, -0.42f, deck + 0.08f, deck + 0.86f, 0.05f, Swatch.TimberDark);
                body.Pop();
            }
            // The shade: canvas with the side's colour at its edges.
            body.Block(new Vector3(0, deck + 0.86f, 0), new Vector3(0.98f, 0.035f, 0.98f), Swatch.Canvas, Swatch.Canvas, true);
            body.Block(new Vector3(0, deck + 0.89f, 0), new Vector3(0.22f, 0.012f, 1.0f), team);
            Valance(new Vector3(0, deck + 0.89f, -0.5f), 0.98f, 0.15f, 5, team);
            FlagPole(s, new Vector3(0.42f, deck + 0.86f, 0.42f), 0.6f);
            body.Block(new Vector3(0, deck + 0.03f, 0f), new Vector3(0.16f, 0.2f, 0.16f), Swatch.Iron);
            Coil(new Vector3(0.24f, deck + 0.08f, 0.24f), 0.4f, 0.07f);
            var k = part.Clear();
            k.Cylinder(new Vector3(0, 0f, 0f), 0.1f, 0.1f, 0.12f, 8, Swatch.Brass, Swatch.Iron);
            k.Block(new Vector3(0, 0.12f, -0.05f), new Vector3(0.2f, 0.16f, 0.26f), Swatch.Iron, Swatch.Iron);
            k.Beam(new Vector3(-0.14f, y, -0.2f), new Vector3(-0.14f, y - 0.1f, -0.35f), 0.03f, Swatch.TimberDark);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var off = new Vector3(Mathf.Cos(a) * 0.07f, Mathf.Sin(a) * 0.07f, 0f);
                k.Beam(new Vector3(0, y, 0.05f) + off, new Vector3(0, y, 0.72f) + off, 0.028f, Swatch.Iron);
            }
            k.Push(Matrix4x4.TRS(new Vector3(0, y, 0.6f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.11f, 0.11f, 0.05f, 8, Swatch.Brass, Swatch.Brass);
            k.Pop();
            SetTurret(new Vector3(0, deck + 0.23f, 0f), new Vector3(0, y, 0.78f), "Gatling");
        }

        // A swivel rifle on a post on a tower deck, pointing +z: the turret of the plain watchtower.
        static void RifleTurret(float deck, float length)
        {
            var k = part.Clear();
            k.Cylinder(Vector3.zero, 0.05f, 0.05f, 0.3f, 6, Swatch.TimberDark, Swatch.Iron);
            k.Block(new Vector3(0, 0.3f, 0f), new Vector3(0.07f, 0.06f, 0.3f), Swatch.Timber, Swatch.Timber);
            k.Beam(new Vector3(0, 0.33f, 0.1f), new Vector3(0, 0.33f, length), 0.035f, Swatch.Iron);
            k.Block(new Vector3(0, 0.27f, -0.2f), new Vector3(0.06f, 0.08f, 0.16f), Swatch.Timber, Swatch.Timber);
            SetTurret(new Vector3(0, deck + 0.08f, 0f), new Vector3(0, 0.33f, length), "Rifle");
        }

        // The tallest and thinnest: a crow's nest with a steep cap, a lookout mast above it, a long rifle on a rest.
        static void SharpshooterTower(Spec s, Swatch team)
        {
            const float deck = 2.2f;
            TowerLegs(s, team, deck, 0.4f, 0.24f);
            for (int i = 0; i < 4; i++)
            {
                body.Push(Vector3.zero, i * 90f);
                body.Block(new Vector3(0, deck + 0.08f, -0.36f), new Vector3(0.74f, 0.26f, 0.05f), i % 2 == 0 ? Swatch.Weathered : Swatch.Plank);
                Post(-0.34f, -0.34f, deck + 0.08f, deck + 0.74f, 0.05f, Swatch.TimberDark);
                body.Pop();
            }
            body.Cylinder(new Vector3(0, deck + 0.72f, 0), 0.62f, 0.06f, 0.66f, 4, Swatch.Shingle, Swatch.Shingle, true, 45f);
            body.Beam(new Vector3(0, deck + 1.3f, 0), new Vector3(0, deck + 1.72f, 0), 0.045f, Swatch.TimberDark);
            body.Block(new Vector3(0, deck + 1.5f, 0), new Vector3(0.26f, 0.04f, 0.26f), Swatch.Plank);
            FlagPole(s, new Vector3(0, deck + 1.6f, 0), 0.5f);
            Coil(new Vector3(0.18f, deck + 0.08f, 0.18f), 0.4f, 0.07f);
            var k = part.Clear();
            k.Cylinder(Vector3.zero, 0.04f, 0.04f, 0.34f, 6, Swatch.Timber, Swatch.Iron);
            k.Beam(new Vector3(0, 0.36f, -0.28f), new Vector3(0, 0.36f, 0.95f), 0.032f, Swatch.Iron);
            k.Beam(new Vector3(0, 0.34f, -0.3f), new Vector3(0, 0.32f, -0.05f), 0.07f, Swatch.Timber);
            k.Beam(new Vector3(0, 0.42f, -0.05f), new Vector3(0, 0.42f, 0.25f), 0.03f, Swatch.Brass);
            SetTurret(new Vector3(0, deck + 0.08f, 0f), new Vector3(0, 0.36f, 0.95f), "Long rifle");
        }

        // Four braced legs, a boarded deck with cloth hung from it, a low shake cap and a ladder.
        static void Watchtower(Spec s, Swatch team)
        {
            const float deck = 1.95f;
            TowerLegs(s, team, deck, 0.4f, 0.3f);
            for (int i = 0; i < 4; i++)
            {
                body.Push(Vector3.zero, i * 90f);
                body.Block(new Vector3(0, deck + 0.08f, -0.4f), new Vector3(0.86f, 0.28f, 0.05f), Swatch.Weathered);
                Post(-0.4f, -0.4f, deck + 0.08f, deck + 0.68f, 0.055f, Swatch.TimberDark);
                body.Pop();
            }
            body.Cylinder(new Vector3(0, deck + 0.64f, 0), 0.7f, 0.68f, 0.04f, 4, Swatch.TimberDark, Swatch.TimberDark, false, 45f);
            body.Cylinder(new Vector3(0, deck + 0.68f, 0), 0.72f, 0.05f, 0.46f, 4, Swatch.Cedar, Swatch.Cedar, true, 45f);
            FlagPole(s, new Vector3(0, deck + 1.12f, 0), 0.55f);
            // Powered, it becomes a Tesla tower: a copper coil on the deck crowned with an electric orb.
            Coil(new Vector3(0.18f, deck + 0.08f, 0.18f), 0.4f, 0.07f);
        }

        // Legs, braces, deck, the cloth under it and the ladder that the three timber towers share.
        static void TowerLegs(Spec s, Swatch team, float deck, float lo, float hi)
        {
            var legs = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            for (int i = 0; i < 4; i++)
            {
                var a = legs[i]; var c = legs[(i + 1) % 4];
                body.Beam(new Vector3(a.x * lo, 0, a.y * lo), new Vector3(a.x * hi, deck, a.y * hi), 0.09f, Swatch.Timber);
                body.Block(new Vector3(a.x * lo, 0, a.y * lo), new Vector3(0.17f, 0.09f, 0.17f), Swatch.Stone);
                float w0 = Mathf.Lerp(lo, hi, 0.1f), w1 = Mathf.Lerp(lo, hi, 0.85f);
                body.Beam(new Vector3(a.x * w0, 0.2f, a.y * w0), new Vector3(c.x * w1, deck * 0.85f, c.y * w1), 0.04f, Swatch.TimberDark);
                body.Beam(new Vector3(c.x * w0, 0.2f, c.y * w0), new Vector3(a.x * w1, deck * 0.85f, a.y * w1), 0.04f, Swatch.TimberDark);
            }
            float half = Mathf.Max(0.39f, hi + 0.13f);
            body.Block(new Vector3(0, deck, 0), new Vector3(half * 2f, 0.08f, half * 2f), Swatch.Plank, Swatch.Plank, true);
            for (int i = -1; i <= 1; i++)
            {
                body.Push(Vector3.zero, i * 90f);
                if (i == 0) Valance(new Vector3(0, deck + 0.06f, -half - 0.02f), half * 2f, 0.24f, 5, team);
                body.Pop();
            }
            Ladder(new Vector3(0, 0, -lo - 0.12f), new Vector3(0, deck, -half - 0.04f), 0.24f, 6);
            Crate(new Vector3(0.1f, 0, 0.16f), 0.24f, 18f);
            doorX = 0f;
        }

        // The camp on good soil: a thatched sod-and-plank shed, a garden of four rows, sacks and a handcart.
        static void Homestead(Spec s, Swatch team)
        {
            body.Block(new Vector3(0.34f, 0, -0.06f), new Vector3(1.24f, 0.05f, 1.8f), Swatch.Soil, Swatch.Furrow);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 6; j++)
                    if (i > 0 || j < 4) Plant(new Vector3(-0.1f + i * 0.29f, 0.05f, -0.74f + j * 0.26f), i % 2 == 1, 70 + i * 7 + j);
            body.Block(new Vector3(-0.52f, 0, 0.46f), new Vector3(0.78f, 0.7f, 0.72f), Swatch.Timber);
            Roof(new Vector3(-0.52f, 0.7f, 0.46f), 0.78f, 0.72f, 0.56f, 0.15f, Swatch.Hay, Swatch.Plank, false, Swatch.Hay, 6);
            Opening(-0.52f, 0.02f, 0.1f, 0.3f, 0.54f, team, Swatch.Plank);
            Fence(new Vector3(0.96f, 0, -0.96f), new Vector3(0.96f, 0, 0.9f));
            Fence(new Vector3(-0.26f, 0, -0.96f), new Vector3(0.96f, 0, -0.96f));
            Sack(new Vector3(-0.2f, 0.02f, 0.0f), 0.11f, 3);
            Sack(new Vector3(-0.04f, 0.04f, 0.06f), 0.1f, 5);
            // The handcart, heaped with the harvest.
            body.Block(new Vector3(-0.64f, 0.22f, -0.5f), new Vector3(0.4f, 0.14f, 0.52f), Swatch.Plank, Swatch.TimberDark);
            body.Blob(new Vector3(-0.64f, 0.36f, -0.5f), new Vector3(0.18f, 0.12f, 0.23f), 7, 3, Swatch.Hay, 0.1f, 4);
            CartWheel(new Vector3(-0.87f, 0.2f, -0.46f), 0.2f, Quaternion.Euler(0, 90, 0));
            CartWheel(new Vector3(-0.41f, 0.2f, -0.46f), 0.2f, Quaternion.Euler(0, 90, 0));
            body.Beam(new Vector3(-0.78f, 0.26f, -0.74f), new Vector3(-0.78f, 0.08f, -0.96f), 0.035f, Swatch.Timber);
            body.Beam(new Vector3(-0.5f, 0.26f, -0.74f), new Vector3(-0.5f, 0.08f, -0.96f), 0.035f, Swatch.Timber);
            FlagPole(s, new Vector3(-0.94f, 0, 0.1f), 1.3f);
            doorX = -0.5f;
        }

        // The camp in the trees: a canvas tent, a stripped spar with a block and line, felled logs, a sawbuck, stumps.
        static void LumberCamp(Spec s, Swatch team)
        {
            body.Gable(new Vector3(-0.46f, 0.04f, 0.4f), 0.92f, 1.0f, 0.86f, 0.03f, Swatch.Canvas, Swatch.Canvas, false);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // The flaps tied back from a dark doorway, hemmed in the side's colour.
                body.Tri(new Vector3(-0.46f + (sx < 0 ? -0.26f : 0f), 0.02f, -0.115f), new Vector3(-0.46f, 0.72f, -0.115f), new Vector3(-0.46f + (sx < 0 ? 0f : 0.26f), 0.02f, -0.115f), Swatch.FeltBlack);
                body.Beam(new Vector3(-0.46f + sx * 0.49f, 0.02f, -0.14f), new Vector3(-0.46f, 0.92f, -0.14f), 0.06f, team);
                body.Beam(new Vector3(-0.46f + sx * 0.5f, 0.02f, -0.1f), new Vector3(-0.46f - sx * 0.07f, 1.04f, -0.1f), 0.035f, Swatch.Timber);
            }
            body.Beam(new Vector3(-0.46f, 0.9f, -0.18f), new Vector3(-0.46f, 0.9f, 0.96f), 0.045f, Swatch.Timber);
            Logs(new Vector3(0.48f, 0, 0.24f), 0.96f, 4);
            // The spar: a topped pine with a block, a line and guys.
            var spar = new Vector3(0.2f, 0, 0.82f);
            body.Cylinder(spar, 0.09f, 0.06f, 1.62f, 7, Swatch.Bark, Swatch.Plank);
            body.Beam(spar + new Vector3(0, 1.5f, 0), new Vector3(0.95f, 0.02f, 0.9f), 0.014f, Swatch.Canvas);
            body.Beam(spar + new Vector3(0, 1.5f, 0), new Vector3(0.5f, 0.6f, 0.24f), 0.014f, Swatch.Canvas);
            body.Block(spar + new Vector3(0, 1.42f, -0.08f), new Vector3(0.12f, 0.14f, 0.08f), Swatch.Iron);
            FlagPole(s, spar + Vector3.up * 1.6f, 0.52f);
            // The sawbuck with a log half cut, stumps, an axe.
            for (int i = 0; i < 2; i++)
            {
                float x = 0.2f + i * 0.42f;
                body.Beam(new Vector3(x, 0, -0.78f), new Vector3(x, 0.42f, -0.48f), 0.04f, Swatch.Timber);
                body.Beam(new Vector3(x, 0, -0.48f), new Vector3(x, 0.42f, -0.78f), 0.04f, Swatch.Timber);
            }
            body.Push(Matrix4x4.TRS(new Vector3(0.02f, 0.32f, -0.63f), Quaternion.Euler(0, 0, -90), Vector3.one));
            body.Cylinder(Vector3.zero, 0.075f, 0.075f, 0.8f, 8, Swatch.Bark, Swatch.Plank);
            body.Pop();
            body.Block(new Vector3(0.42f, 0.3f, -0.63f), new Vector3(0.012f, 0.16f, 0.5f), Swatch.Iron);
            for (int i = 0; i < 3; i++)
                body.Cylinder(new Vector3(-0.78f + i * 0.34f, 0, -0.74f + (i % 2) * 0.22f), 0.13f, 0.1f, 0.15f + (i % 2) * 0.05f, 8, Swatch.Bark, Swatch.Plank);
            body.Beam(new Vector3(-0.44f, 0.18f, -0.52f), new Vector3(-0.28f, 0.5f, -0.58f), 0.03f, Swatch.Timber);
            body.Block(new Vector3(-0.45f, 0.17f, -0.52f), new Vector3(0.14f, 0.09f, 0.03f), Swatch.Iron);
            LampBox(new Vector3(-0.46f, 0.94f, -0.2f));
            doorX = -0.46f;
        }

        // The mine camp: a low timbered adit in broken rock, an ore tipple on tall legs with its chute over a cart.
        static void MineCamp(Spec s, Swatch team)
        {
            // The way down is a plank house in the gold rock, which itself stays as it was (LandView).
            body.Block(new Vector3(0.42f, 0f, 0.3f), new Vector3(0.62f, 0.78f, 0.62f), Swatch.Weathered, Swatch.TimberDark);
            Lean(0.02f, 0.82f, -0.1f, 0.98f, 0.7f, 0.7f, Swatch.Shingle);
            body.Block(new Vector3(0.42f, 0, -0.04f), new Vector3(0.5f, 0.56f, 0.16f), Swatch.FeltBlack, Swatch.TimberDark);
            for (int sx = -1; sx <= 1; sx += 2) Post(0.42f + sx * 0.27f, -0.16f, 0, 0.62f, 0.09f, Swatch.Timber);
            body.Block(new Vector3(0.42f, 0.6f, -0.17f), new Vector3(0.76f, 0.1f, 0.13f), Swatch.Timber);
            CrestBoard(new Vector3(0.42f, 0.72f, -0.18f), 0.36f, 0.24f, team);
            LampBox(new Vector3(0.1f, 0.5f, -0.22f));
            // Rails to the tipple's foot, and the cart under the chute.
            for (int sx = -1; sx <= 1; sx += 2) body.Beam(new Vector3(0.42f + sx * 0.12f, 0.035f, -0.12f), new Vector3(0.42f + sx * 0.12f, 0.035f, -0.98f), 0.03f, Swatch.Iron);
            for (int i = 0; i < 5; i++) body.Block(new Vector3(0.42f, 0, -0.26f - i * 0.16f), new Vector3(0.38f, 0.02f, 0.06f), Swatch.TimberDark);
            body.Taper(new Vector3(0.42f, 0.09f, -0.68f), new Vector2(0.24f, 0.3f), new Vector2(0.34f, 0.4f), 0.22f, Swatch.Iron, Swatch.RockDark);
            for (int i = 0; i < 3; i++) body.Blob(new Vector3(0.34f + i * 0.08f, 0.32f, -0.74f + (i % 2) * 0.12f), Vector3.one * 0.07f, 5, 3, i == 1 ? Swatch.GoldFleck : Swatch.Rock, 0.2f, i);
            // The tipple: a hopper on braced legs, roofed with boards, a ladder up its side.
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.84f : -0.3f, z = i < 2 ? -0.5f : 0.06f;
                body.Beam(new Vector3(x, 0, z), new Vector3(Mathf.Lerp(x, -0.57f, 0.12f), 0.8f, z), 0.075f, Swatch.Timber);
            }
            body.Beam(new Vector3(-0.84f, 0.06f, -0.5f), new Vector3(-0.33f, 0.78f, -0.5f), 0.04f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.3f, 0.06f, -0.5f), new Vector3(-0.81f, 0.78f, -0.5f), 0.04f, Swatch.TimberDark);
            body.Taper(new Vector3(-0.57f, 0.8f, -0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.74f, 0.74f), 0.44f, Swatch.Plank, Swatch.RockDark);
            body.Blob(new Vector3(-0.57f, 1.24f, -0.22f), new Vector3(0.3f, 0.13f, 0.28f), 7, 3, Swatch.Rock, 0.16f, 3);
            Slab(new Vector3(-0.36f, 0.82f, -0.56f), new Vector3(0.18f, 0.5f, -0.72f), new Vector3(0.18f, 0.5f, -0.5f), new Vector3(-0.36f, 0.82f, -0.3f), 0.05f, Swatch.Iron);
            Ladder(new Vector3(-0.96f, 0, 0.2f), new Vector3(-0.9f, 1.2f, 0.06f), 0.18f, 5);
            FlagPole(s, new Vector3(-0.86f, 1.2f, 0.1f), 0.72f);
            doorX = 0.42f;
        }
    }
}
