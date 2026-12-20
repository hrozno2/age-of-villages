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
            var s = new Spec();
            var team = Swatches.Team(owner);
            var roof = Swatches.TeamDark(owner);
            var fp = new Vector2(2, 2);
            float h = 1.3f;
            // Races round: the owner's people repaint the shape's materials while it is built, then reshape and crown it.
            string race = RaceLooks(id) ? BuildingRace(owner) : "";
            body.Remap = RaceRemap(race);
            if (SkinShape(s, id, skin, team, roof, ref fp, ref h))
            {
                SkinDressing(s, id, skin, fp, h, team);
                RaceLook(s, race, fp, ref h);
                return Finish(s, id, fp, h, true);
            }
            switch (id)
            {
                case "townhall": TownHall(s, team); fp = new Vector2(3, 3); h = 4.1f; break;
                case "house": House(s, roof); fp = new Vector2(2, 2); h = 2.3f; break;
                case "farm": Farm(s, team); fp = new Vector2(2, 2); h = 0.9f; break;
                case "windmill": Windmill(s, team); fp = new Vector2(1, 1); h = 3.7f; break;
                case "sawmill": Sawmill(s, roof); fp = new Vector2(2, 2); h = 1.5f; break;
                case "goldmine": GoldMine(s, team); fp = new Vector2(2, 2); h = 2.4f; break;
                case "saloon": Saloon(team); fp = new Vector2(2, 2); h = 2.5f; break;
                case "generator": Generator(s, team); fp = new Vector2(2, 2); h = 2.7f; break;
                case "smithy": Smithy(s, roof); fp = new Vector2(2, 2); h = 2.3f; break;
                case "sheriff": Sheriff(s, team); fp = new Vector2(2, 2); h = 2.4f; break;
                case "range": ShootingRange(team, roof); fp = new Vector2(2, 2); h = 1.4f; break;
                case "stable": Stable(roof, team); fp = new Vector2(3, 2); h = 1.6f; break;
                case "teslaworkshop": TeslaWorkshop(team); fp = new Vector2(2, 2); h = 2.2f; break;
                case "watchtower": Watchtower(s, roof); RifleTurret(1.95f, 0.75f); fp = new Vector2(1, 1); h = 3.4f; break;
                case "gatlingtower": GatlingTower(s, roof); fp = new Vector2(1, 1); h = 3.4f; break;
                case "sharpshootertower": SharpshooterTower(s, roof); fp = new Vector2(1, 1); h = 3.8f; break;
                case "outertower": LaneTower(s, team, roof, 2.7f); fp = new Vector2(2, 2); h = 3.6f; break;
                case "innertower": LaneTower(s, team, roof, 3.2f); fp = new Vector2(2, 2); h = 4.3f; break;
                case "market": Market(team); fp = new Vector2(2, 2); h = 2.0f; break;
                case "wall": WallPiece(team); fp = new Vector2(1, 1); h = 1.2f; break;
                case "gate": GatePiece(team, roof); fp = new Vector2(1, 1); h = 1.5f; break;
                // Town-wall round: a fortified camp's guard post and the Outpost by the resource points.
                case "guardpost": GuardPost(team, roof); fp = new Vector2(1, 1); h = 1.9f; break;
                case "outpost": Outpost(s, team, roof); fp = new Vector2(1, 1); h = 3.0f; break;
                // Gathering round: camps on resource points reuse the old producers' looks; the Depot is a stacked shed.
                case "homestead": Farm(s, team); fp = new Vector2(2, 2); h = 0.9f; break;
                case "lumbercamp": Sawmill(s, roof); fp = new Vector2(2, 2); h = 1.5f; break;
                case "mine": GoldMine(s, team); fp = new Vector2(2, 2); h = 2.4f; break;
                // Meeting House round: the one support building, a white clapboard hall with a bell tower.
                case "meetinghouse": MeetingHouse(s, team, roof); fp = new Vector2(3, 3); h = 3.9f; break;
                case "depot": Depot(s, team, roof); fp = new Vector2(2, 2); h = 1.9f; break;
                case "gallerymouth": GalleryMouth(team); fp = new Vector2(1, 1); h = 0.9f; break; // peoples round, Glacians
                case "latticespire": LatticeSpire(team); fp = new Vector2(1, 1); h = 2.2f; break; // Ancient Elves
                // content wave: the Switch House, the Croupier's Post and the storm answers
                case "switchhouse": SwitchHouse(team, roof); fp = new Vector2(2, 1); h = 1.9f; break;
                case "croupierspost": CroupiersPost(s, team); fp = new Vector2(2, 2); h = 1.8f; break;
                case "lightningrod": LightningRod(team); fp = new Vector2(1, 1); h = 3.1f; break;
                case "brazier": Brazier(team); fp = new Vector2(1, 1); h = 1.0f; break;
                // wells (PlaceholderModels.Wells.cs)
                case "bathhouse": Bathhouse(team); fp = new Vector2(2, 2); h = 1.8f; break;
                case "apothecary": Apothecary(team); fp = new Vector2(2, 2); h = 2.6f; break;
                case "clocktower": ClockTowerModel(team); fp = new Vector2(2, 2); h = 3.6f; break;
                case "livery": Livery(team); fp = new Vector2(2, 2); h = 1.7f; break;
                case "powderhouse": PowderHouse(team); fp = new Vector2(2, 2); h = 1.4f; break;
                case "waterwagon": WaterWagon(team); fp = new Vector2(1, 1); h = 1.2f; break;
                case "ammocrate": AmmoCrate(team); fp = new Vector2(1, 1); h = 0.8f; break;
                case "hitchingpost": HitchingPost(team); fp = new Vector2(1, 1); h = 1.2f; break;
                default:
                    if (Landmark(s, id, team, roof, ref h)) { fp = new Vector2(3, 3); break; } // pace (View/Pace)
                    // An unknown id (a building added on another branch) still gets a readable frontier building: a
                    // flat-roofed adobe with timber vigas, a team awning over the door and a pennant.
                    DefaultBuilding(s, team);
                    fp = new Vector2(2, 2); h = 1.3f; break;
            }
            SkinDressing(s, id, skin, fp, h, team);
            RaceLook(s, race, fp, ref h);
            return Finish(s, id, fp, h, true);
        }

        // Buildings lane: the Depot as a freight shed: a raised loading dock, a big sliding door, a gable roof with a
        // team trim, sacks, crates and a barrel on the dock and a swinging freight sign.
        static void Depot(Spec s, Swatch team, Swatch roof)
        {
            Foundation(1.8f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.3f), new Vector3(1.5f, 1.0f, 1.05f), Swatch.Plank, roof);
            body.Gable(new Vector3(0, b + 1.0f, 0.3f), 1.5f, 1.05f, 0.45f, 0.1f, roof, Swatch.Plank, true);
            body.Block(new Vector3(0, b + 0.98f, -0.25f), new Vector3(1.6f, 0.06f, 0.04f), team, team);
            body.Block(new Vector3(0, b, -0.5f), new Vector3(1.6f, 0.28f, 0.55f), Swatch.TimberDark, Swatch.Plank);
            Opening(-0.2f, b + 0.28f, -0.24f, 0.62f, 0.62f, Swatch.TimberDark, Swatch.Timber);
            body.Beam(new Vector3(-0.5f, b + 0.6f, -0.27f), new Vector3(0.1f, b + 0.6f, -0.27f), 0.03f, Swatch.Iron);
            Opening(0.5f, b + 0.5f, -0.24f, 0.26f, 0.26f);
            Crate(new Vector3(0.45f, b + 0.28f, -0.55f), 0.26f, 12f);
            Crate(new Vector3(0.62f, b + 0.28f, -0.6f), 0.18f, -20f);
            Barrel(new Vector3(-0.62f, b + 0.28f, -0.55f), 0.8f);
            body.Blob(new Vector3(0.12f, b + 0.36f, -0.6f), new Vector3(0.12f, 0.1f, 0.1f), 6, 3, Swatch.Canvas, 0.05f, 4);
            body.Blob(new Vector3(-0.08f, b + 0.36f, -0.62f), new Vector3(0.11f, 0.09f, 0.1f), 6, 3, Swatch.Canvas, 0.05f, 7);
            for (int i = 0; i < 3; i++) body.Block(new Vector3(-0.2f, i * 0.09f, -0.9f + i * 0.06f), new Vector3(0.5f, 0.09f, 0.14f), Swatch.Plank, Swatch.Plank);
            HangingSign(new Vector3(0.78f, b + 0.92f, -0.42f), 0.32f, 0.18f, Swatch.Plank, team, 0.18f);
        }

        static void DefaultBuilding(Spec s, Swatch team)
        {
            Foundation(1.7f, 1.6f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.05f), new Vector3(1.5f, 1.05f, 1.3f), Swatch.Adobe, Swatch.Adobe);
            // A stepped parapet and the ends of the roof beams poking out of the walls.
            body.Block(new Vector3(0, b + 1.05f, 0.05f), new Vector3(1.56f, 0.12f, 1.36f), Swatch.Adobe, Swatch.Stone);
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(-0.54f + i * 0.36f, b + 0.92f, -0.55f), new Vector3(-0.54f + i * 0.36f, b + 0.92f, -0.82f), 0.06f, Swatch.TimberDark);
            Opening(-0.3f, b, -0.6f, 0.36f, 0.62f, Swatch.TimberDark, Swatch.Timber);
            Opening(0.38f, b + 0.42f, -0.6f, 0.3f, 0.26f);
            Awning(new Vector3(-0.3f, b + 0.82f, -0.62f), 0.62f, 0.32f, 0.1f, team, 3);
            Barrel(new Vector3(0.62f, 0.02f, -0.72f), 0.8f);
            FlagPole(s, new Vector3(0.55f, b + 1.17f, 0.45f), 0.6f);
        }

        // ---------------------------------------------------------------- shared details

        static void Foundation(float w, float d, float h = 0.1f)
        {
            body.Block(Vector3.zero, new Vector3(w, h, d), Swatch.Stone, Swatch.Stone);
        }

        /// <summary>A window or door on a wall facing -z whose surface is at z: a painted frame with a dark pane.</summary>
        static void Opening(float x, float y, float z, float w, float h, Swatch pane = Swatch.Window, Swatch frame = Swatch.Paint)
        {
            body.Block(new Vector3(x, y - 0.03f, z - 0.01f), new Vector3(w + 0.07f, h + 0.06f, 0.03f), frame);
            body.Block(new Vector3(x, y, z - 0.03f), new Vector3(w, h, 0.03f), pane);
            // Glass panes get a lamp-lit copy just in front, which lights up at dusk.
            if (pane == Swatch.Window) lit.Block(new Vector3(x, y + 0.02f, z - 0.055f), new Vector3(w - 0.04f, h - 0.04f, 0.012f), Swatch.Hay);
        }

        static void Barrel(Vector3 at, float scale = 1f)
        {
            float r = 0.12f * scale, h = 0.32f * scale;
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

        /// <summary>Alternating team and canvas stripes: a sloped awning over a door or porch.</summary>
        static void Awning(Vector3 backTop, float width, float depth, float drop, Swatch team, int stripes)
        {
            var p = new Vector3[8];
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -width * 0.5f + width * i / stripes, x1 = -width * 0.5f + width * (i + 1) / stripes;
                var o = backTop;
                p[0] = o + new Vector3(x0, -drop - 0.03f, -depth); p[1] = o + new Vector3(x1, -drop - 0.03f, -depth);
                p[2] = o + new Vector3(x1, -0.03f, 0); p[3] = o + new Vector3(x0, -0.03f, 0);
                p[4] = o + new Vector3(x0, -drop, -depth); p[5] = o + new Vector3(x1, -drop, -depth);
                p[6] = o + new Vector3(x1, 0, 0); p[7] = o + new Vector3(x0, 0, 0);
                body.Hexa(p, i % 2 == 0 ? team : Swatch.Canvas, i % 2 == 0 ? team : Swatch.Canvas, true);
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
            body.Cylinder(at, radius, radius * 0.8f, height, 9, Swatch.Copper, Swatch.Brass);
            for (float y = 0.15f; y < height - 0.05f; y += 0.16f)
                body.Cylinder(at + Vector3.up * y, radius * 1.18f, radius * 1.15f, 0.035f, 9, Swatch.Brass, Swatch.Brass);
            body.Blob(at + Vector3.up * (height + 0.02f), new Vector3(radius * 1.9f, radius * 0.55f, radius * 1.9f), 9, 3, Swatch.Brass);
            // The powered look: an electric orb crowning the coil and glowing bands between the windings.
            glow.Blob(at + Vector3.up * (height + 0.14f), Vector3.one * radius * 1.05f, 8, 4, Swatch.Electric);
            for (float y = 0.23f; y < height - 0.05f; y += 0.16f)
                glow.Cylinder(at + Vector3.up * y, radius * 1.02f, radius * 1.0f, 0.03f, 9, Swatch.Electric, Swatch.Electric, false);
        }

        // ---------------------------------------------------------------- buildings

        static void TownHall(Spec s, Swatch team)
        {
            Foundation(2.8f, 2.7f, 0.16f);
            const float b = 0.16f;
            // Hall and its roof, gable facing the street behind a tall painted false front.
            body.Block(new Vector3(0, b, 0.2f), new Vector3(2.4f, 1.55f, 2.0f), Swatch.Weathered, Swatch.Shingle);
            body.Gable(new Vector3(0, b + 1.55f, 0.2f), 2.4f, 2.0f, 0.75f, 0.12f, Swatch.Shingle, Swatch.Weathered, false);
            const float fz = -0.85f;
            body.Block(new Vector3(0, b, fz), new Vector3(2.55f, 2.45f, 0.14f), Swatch.Paint, Swatch.Paint);
            body.Block(new Vector3(0, b + 2.45f, fz), new Vector3(1.5f, 0.32f, 0.14f), Swatch.Paint, Swatch.Paint);
            body.Block(new Vector3(0, b + 2.77f, fz), new Vector3(0.7f, 0.2f, 0.14f), Swatch.Paint, Swatch.Paint);
            body.Block(new Vector3(0, b + 2.4f, fz - 0.02f), new Vector3(2.62f, 0.07f, 0.18f), Swatch.TimberDark);
            // Team-coloured sign board with a brass border.
            body.Block(new Vector3(0, b + 1.82f, fz - 0.06f), new Vector3(1.72f, 0.42f, 0.04f), Swatch.Brass);
            body.Block(new Vector3(0, b + 1.86f, fz - 0.09f), new Vector3(1.6f, 0.34f, 0.04f), team);
            Opening(-0.72f, b + 1.15f, fz - 0.07f, 0.32f, 0.45f);
            Opening(0.72f, b + 1.15f, fz - 0.07f, 0.32f, 0.45f);
            Opening(0f, b, fz - 0.07f, 0.5f, 0.75f, Swatch.TimberDark, Swatch.Timber);
            Opening(-0.75f, b + 0.25f, fz - 0.07f, 0.36f, 0.4f);
            Opening(0.75f, b + 0.25f, fz - 0.07f, 0.36f, 0.4f);
            // Porch: plank deck, posts, and a striped awning.
            body.Block(new Vector3(0, b - 0.02f, -1.15f), new Vector3(2.7f, 0.07f, 0.5f), Swatch.Plank);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.22f + i * (2.44f / 3f);
                body.Beam(new Vector3(x, b + 0.05f, -1.34f), new Vector3(x, b + 0.98f, -1.34f), 0.07f, Swatch.TimberDark);
            }
            Awning(new Vector3(0, b + 1.12f, fz - 0.08f), 2.68f, 0.6f, 0.16f, team, 7);
            Lantern(new Vector3(-0.41f, b + 0.92f, -1.42f));
            Lantern(new Vector3(0.41f, b + 0.92f, -1.42f));
            body.Block(new Vector3(0, 0, -1.5f), new Vector3(0.7f, 0.09f, 0.22f), Swatch.Stone);
            // Bell cupola on the ridge.
            body.Block(new Vector3(0, b + 2.15f, 0.45f), new Vector3(0.48f, 0.42f, 0.48f), Swatch.Paint, Swatch.Paint);
            Opening(0, b + 2.24f, 0.21f, 0.2f, 0.22f, Swatch.Window, Swatch.Paint);
            body.Cylinder(new Vector3(0, b + 2.57f, 0.45f), 0.42f, 0f, 0.38f, 4, Swatch.Shingle, Swatch.Shingle, false, 45f);
            body.Cylinder(new Vector3(0, b + 2.26f, 0.45f), 0.09f, 0.05f, 0.14f, 6, Swatch.Brass, Swatch.Brass);
            FlagPole(s, new Vector3(0, b + 2.97f, fz), 1.05f);
            // Barrels and a water trough by the porch.
            Barrel(new Vector3(-1.25f, 0, -0.55f));
            Barrel(new Vector3(-1.2f, 0, -0.25f), 0.9f);
            body.Block(new Vector3(1.22f, 0, -0.45f), new Vector3(0.22f, 0.2f, 0.55f), Swatch.TimberDark, Swatch.Denim);
        }

        // A long white clapboard meeting hall under a steep team-coloured roof (ridge front to back, so both slopes read
        // from above), a square bell tower on its front gable with an open belfry, a brass bell and a pointed spire, a
        // team double door, tall side windows, a plank porch with steps, a hitching rail and a notice board.
        static void MeetingHouse(Spec s, Swatch team, Swatch roof)
        {
            Foundation(2.75f, 2.75f, 0.18f);
            const float b = 0.18f, wallH = 1.2f, hw = 0.95f, z0 = -0.75f, z1 = 1.15f;
            float zc = (z0 + z1) * 0.5f, depth = z1 - z0;
            body.Block(new Vector3(0, b, zc), new Vector3(hw * 2f, wallH, depth), Swatch.Paint, Swatch.Paint);
            // Clapboard lines along the long walls.
            for (float y = b + 0.18f; y < b + wallH - 0.05f; y += 0.2f)
            {
                body.Block(new Vector3(-hw - 0.012f, y, zc), new Vector3(0.02f, 0.025f, depth), Swatch.Weathered);
                body.Block(new Vector3(hw + 0.012f, y, zc), new Vector3(0.02f, 0.025f, depth), Swatch.Weathered);
            }
            body.Gable(new Vector3(0, b + wallH, zc), hw * 2f, depth, 0.95f, 0.14f, roof, Swatch.Paint, false);
            // Tall shuttered windows on both long sides.
            for (int i = 0; i < 3; i++)
            {
                float z = z0 + 0.4f + i * 0.58f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (hw + 0.02f);
                    body.Block(new Vector3(x, b + 0.3f, z), new Vector3(0.03f, 0.7f, 0.3f), Swatch.Window);
                    lit.Block(new Vector3(x + side * 0.02f, b + 0.33f, z), new Vector3(0.012f, 0.64f, 0.26f), Swatch.Hay);
                    body.Block(new Vector3(x + side * 0.01f, b + 0.3f, z - 0.21f), new Vector3(0.03f, 0.7f, 0.1f), team);
                    body.Block(new Vector3(x + side * 0.01f, b + 0.3f, z + 0.21f), new Vector3(0.03f, 0.7f, 0.1f), team);
                }
            }
            // The bell tower on the front gable: a square shaft, an open belfry on four posts, the bell, the spire.
            const float tz = -0.72f, tw = 0.62f, shaft = 2.05f;
            body.Block(new Vector3(0, b, tz), new Vector3(tw, shaft, tw), Swatch.Paint, Swatch.Plank);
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
            body.Cylinder(new Vector3(0, bel + belH + 0.1f, tz), tw * 0.62f, 0f, 0.8f, 4, roof, roof, false, 45f);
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
            body.Hexa(p, Swatch.Weathered, roof, true);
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
                body.Block(new Vector3(0.88f + i * 0.15f, 0.44f, -1.15f), new Vector3(0.1f, 0.14f, 0.015f), i == 1 ? team : Swatch.Canvas);
            Barrel(new Vector3(1.15f, 0.02f, 0.9f), 0.85f);
            FlagPole(s, new Vector3(0.8f, b + wallH, 1.05f), 0.7f);
        }

        static void House(Spec s, Swatch roof)
        {
            Foundation(1.7f, 1.6f);
            body.Block(new Vector3(0, 0.1f, 0.1f), new Vector3(1.45f, 0.95f, 1.25f), Swatch.Timber, Swatch.Timber);
            // Ridge runs front to back, so the gable end and both lit slopes face the camera.
            body.Gable(new Vector3(0, 1.05f, 0.1f), 1.45f, 1.25f, 0.72f, 0.15f, roof, Swatch.Plank, false);
            body.Taper(new Vector3(0.42f, 0.9f, 0.35f), new Vector2(0.28f, 0.28f), new Vector2(0.22f, 0.22f), 1.15f, Swatch.Stone, Swatch.Brick);
            body.Block(new Vector3(0.42f, 2.05f, 0.35f), new Vector3(0.27f, 0.06f, 0.27f), Swatch.Brick);
            s.Smoke.Add(new Vector3(0.42f, 2.12f, 0.35f));
            Opening(-0.28f, 0.1f, -0.53f, 0.3f, 0.58f, Swatch.TimberDark, Swatch.Paint);
            Opening(0.3f, 0.45f, -0.53f, 0.32f, 0.28f);
            // Little door canopy and a rain barrel.
            body.Taper(new Vector3(-0.28f, 0.78f, -0.66f), new Vector2(0.5f, 0.26f), new Vector2(0.5f, 0.2f), 0.05f, Swatch.Plank, Swatch.Plank, new Vector2(0, 0.03f));
            Barrel(new Vector3(0.62f, 0.02f, -0.68f), 0.85f);
            // Picket fence along the front, with a gap at the door.
            Fence(new Vector3(-0.95f, 0, -0.92f), new Vector3(-0.5f, 0, -0.92f), Swatch.Paint, 0.22f);
            Fence(new Vector3(-0.05f, 0, -0.92f), new Vector3(0.95f, 0, -0.92f), Swatch.Paint, 0.22f);
        }

        static void Farm(Spec spec, Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.94f, 0.05f, 1.94f), Swatch.Soil, Swatch.Furrow);
            // Crop rows running towards the camera, wheat-tipped.
            for (int i = 0; i < 6; i++)
            {
                float x = -0.72f + i * 0.29f;
                body.Taper(new Vector3(x, 0.05f, 0.05f), new Vector2(0.18f, 1.45f), new Vector2(0.07f, 1.4f), 0.24f, Swatch.Crop, Swatch.Hay);
            }
            Fence(new Vector3(-0.95f, 0, -0.95f), new Vector3(0.95f, 0, -0.95f));
            Fence(new Vector3(-0.95f, 0, 0.95f), new Vector3(0.95f, 0, 0.95f));
            Fence(new Vector3(-0.95f, 0, -0.95f), new Vector3(-0.95f, 0, 0.95f));
            Fence(new Vector3(0.95f, 0, -0.95f), new Vector3(0.95f, 0, 0.2f));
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
            body.Beam(new Vector3(0, top + 0.13f, 0.1f), new Vector3(0, top + 0.13f, 0.72f), 0.03f, Swatch.Iron);
            body.Push(new Vector3(0, top + 0.02f, 0.72f), 90f);
            body.Panel(Vector3.zero, 0.42f, 0.26f, team);
            body.Pop();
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

        static void Sawmill(Spec s, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(1.85f, 0.12f, 1.75f), Swatch.Plank, Swatch.Plank);
            const float b = 0.12f;
            // Open shed: back wall, posts and a lean-to roof.
            body.Block(new Vector3(0, b, 0.78f), new Vector3(1.7f, 0.95f, 0.08f), Swatch.Weathered);
            body.Beam(new Vector3(-0.82f, b, -0.32f), new Vector3(-0.82f, b + 1.15f, -0.32f), 0.07f, Swatch.TimberDark);
            body.Beam(new Vector3(0.82f, b, -0.32f), new Vector3(0.82f, b + 1.15f, -0.32f), 0.07f, Swatch.TimberDark);
            var p = new Vector3[8];
            p[0] = new Vector3(-0.95f, b + 1.1f, -0.5f); p[1] = new Vector3(0.95f, b + 1.1f, -0.5f);
            p[2] = new Vector3(0.95f, b + 0.92f, 0.92f); p[3] = new Vector3(-0.95f, b + 0.92f, 0.92f);
            for (int i = 0; i < 4; i++) p[i + 4] = p[i] + Vector3.up * 0.06f;
            body.Hexa(p, roof, roof, true);
            // Saw bench, a log pile, and stacked boards.
            body.Block(new Vector3(0.25f, b, -0.05f), new Vector3(1.0f, 0.36f, 0.34f), Swatch.TimberDark, Swatch.Plank);
            Logs(new Vector3(-0.35f, b, -0.62f), 1.1f, 3);
            for (int i = 0; i < 5; i++)
                body.Block(new Vector3(0.45f, b + i * 0.05f, 0.5f), new Vector3(0.8f - i * 0.04f, 0.05f, 0.3f), i % 2 == 0 ? Swatch.Plank : Swatch.Weathered);
            body.Cylinder(new Vector3(-0.7f, b, 0.45f), 0.16f, 0.16f, 0.12f, 9, Swatch.Bark, Swatch.Plank);

            // The circular saw blade, spinning while the mill works.
            var k = part.Clear();
            k.Push(Matrix4x4.Rotate(Quaternion.Euler(-90, 0, 0)));
            k.Cylinder(new Vector3(0, -0.015f, 0), 0.3f, 0.3f, 0.03f, 12, Swatch.Iron, Swatch.Stone);
            k.Pop();
            AddSpinner(s, new Vector3(0.25f, b + 0.4f, -0.05f), Vector3.zero, Vector3.forward, 360f, "Saw blade");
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
        static void Market(Swatch team)
        {
            Foundation(1.9f, 1.8f, 0.08f);
            const float b = 0.08f;
            body.Block(new Vector3(0, b - 0.01f, -0.1f), new Vector3(1.75f, 0.05f, 1.45f), Swatch.Plank);
            // Back wall and its team sign board.
            body.Block(new Vector3(0, b, 0.62f), new Vector3(1.7f, 1.45f, 0.1f), Swatch.Weathered, Swatch.TimberDark);
            body.Block(new Vector3(0, b + 1.45f, 0.62f), new Vector3(1.0f, 0.32f, 0.1f), Swatch.Weathered, Swatch.TimberDark);
            body.Block(new Vector3(0, b + 1.49f, 0.56f), new Vector3(0.86f, 0.24f, 0.03f), Swatch.Brass);
            body.Block(new Vector3(0, b + 1.52f, 0.54f), new Vector3(0.78f, 0.18f, 0.03f), team);
            // Posts: tall at the back, shorter at the front, so the awning slopes towards the camera.
            for (int i = 0; i < 3; i++)
            {
                float x = -0.8f + i * 0.8f;
                body.Beam(new Vector3(x, b, -0.78f), new Vector3(x, b + 1.08f, -0.78f), 0.06f, Swatch.TimberDark);
                body.Beam(new Vector3(x, b, 0.52f), new Vector3(x, b + 1.42f, 0.52f), 0.06f, Swatch.TimberDark);
            }
            Awning(new Vector3(0, b + 1.48f, 0.55f), 1.86f, 1.45f, 0.42f, team, 6);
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

        static void Saloon(Swatch team)
        {
            Foundation(1.85f, 1.75f, 0.12f);
            const float b = 0.12f, fz = -0.62f;
            body.Block(new Vector3(0, b, 0.15f), new Vector3(1.6f, 1.6f, 1.3f), Swatch.Plank, Swatch.Shingle);
            body.Gable(new Vector3(0, b + 1.6f, 0.15f), 1.6f, 1.3f, 0.55f, 0.1f, Swatch.Shingle, Swatch.Plank, false);
            // Tall false front with a crown, a brass-framed team sign, and a balcony over the swing doors.
            body.Block(new Vector3(0, b, fz), new Vector3(1.78f, 2.15f, 0.1f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, b + 2.15f, fz), new Vector3(1.05f, 0.2f, 0.1f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, b + 2.12f, fz - 0.02f), new Vector3(1.84f, 0.06f, 0.14f), Swatch.TimberDark);
            body.Block(new Vector3(0, b + 1.62f, fz - 0.06f), new Vector3(1.3f, 0.36f, 0.04f), Swatch.Brass);
            body.Block(new Vector3(0, b + 1.65f, fz - 0.08f), new Vector3(1.2f, 0.3f, 0.04f), team);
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
            Barrel(new Vector3(0.8f, 0.44f, 0.3f), 0.85f);
            Crate(new Vector3(-0.8f, 0.12f, 0.2f), 0.26f, 12f);
            Crate(new Vector3(-0.78f, 0.38f, 0.22f), 0.2f, -8f);
            Crate(new Vector3(-0.82f, 0.12f, 0.5f), 0.24f, 30f);
            body.Beam(new Vector3(-0.6f, 0, -1.25f), new Vector3(-0.6f, 0.3f, -1.25f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.6f, 0, -1.25f), new Vector3(0.6f, 0.3f, -1.25f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.65f, 0.28f, -1.25f), new Vector3(0.65f, 0.28f, -1.25f), 0.04f, Swatch.Timber);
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
            body.Block(new Vector3(-0.25f, b, 0.2f), new Vector3(1.25f, 1.05f, 1.25f), Swatch.Brick, Swatch.Iron);
            body.Block(new Vector3(-0.25f, b + 1.05f, -0.4f), new Vector3(1.29f, 0.1f, 0.06f), Swatch.Stone);
            body.Block(new Vector3(-0.25f, b + 1.05f, 0.8f), new Vector3(1.29f, 0.1f, 0.06f), Swatch.Stone);
            Opening(-0.25f, b, -0.43f, 0.42f, 0.6f, Swatch.Iron, Swatch.Stone);
            body.Block(new Vector3(-0.25f, b + 0.68f, -0.44f), new Vector3(1.0f, 0.18f, 0.04f), team);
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

        static void Smithy(Spec s, Swatch roof)
        {
            Foundation(1.85f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.4f), new Vector3(1.6f, 0.95f, 0.8f), Swatch.Stone, Swatch.Stone);
            body.Gable(new Vector3(0, b + 0.95f, -0.05f), 1.6f, 1.55f, 0.5f, 0.12f, roof, Swatch.Stone, true);
            body.Beam(new Vector3(-0.75f, b, -0.75f), new Vector3(-0.75f, b + 0.95f, -0.75f), 0.08f, Swatch.TimberDark);
            body.Beam(new Vector3(0.75f, b, -0.75f), new Vector3(0.75f, b + 0.95f, -0.75f), 0.08f, Swatch.TimberDark);
            body.Beam(new Vector3(-0.8f, b + 0.93f, -0.75f), new Vector3(0.8f, b + 0.93f, -0.75f), 0.07f, Swatch.TimberDark);
            // Forge hearth and its chimney through the roof (smoke), anvil on a stump, a rack of tools.
            body.Block(new Vector3(-0.42f, b, 0.1f), new Vector3(0.62f, 0.5f, 0.55f), Swatch.Brick, Swatch.Iron);
            body.Taper(new Vector3(-0.45f, b + 0.5f, 0.3f), new Vector2(0.32f, 0.32f), new Vector2(0.22f, 0.22f), 1.55f, Swatch.Brick, Swatch.Iron);
            s.Smoke.Add(new Vector3(-0.45f, b + 2.1f, 0.3f));
            body.Block(new Vector3(-0.42f, b + 0.12f, -0.18f), new Vector3(0.3f, 0.2f, 0.02f), Swatch.FeltBlack, Swatch.FeltBlack);
            life.Forges.Add(new Vector3(-0.42f, b + 0.24f, -0.24f));
            HangingSign(new Vector3(0.55f, b + 0.86f, -0.92f), 0.34f, 0.2f, Swatch.TimberDark, Swatch.Iron, 0.17f);
            body.Cylinder(new Vector3(0.32f, b, -0.3f), 0.11f, 0.1f, 0.24f, 7, Swatch.Bark, Swatch.Plank);
            body.Taper(new Vector3(0.32f, b + 0.24f, -0.3f), new Vector2(0.13f, 0.09f), new Vector2(0.32f, 0.11f), 0.12f, Swatch.Iron, Swatch.Iron);
            body.Block(new Vector3(0.6f, b, 0.15f), new Vector3(0.05f, 0.6f, 0.5f), Swatch.TimberDark);
            for (int i = 0; i < 3; i++)
                body.Beam(new Vector3(0.56f, b + 0.25f, -0.05f + i * 0.18f), new Vector3(0.56f, b + 0.55f, -0.05f + i * 0.18f), 0.025f, Swatch.Iron);
            Barrel(new Vector3(0.7f, 0.08f, -0.65f), 0.85f);
            body.Block(new Vector3(-0.7f, 0, -0.75f), new Vector3(0.24f, 0.2f, 0.4f), Swatch.TimberDark, Swatch.Denim);
        }

        static void Sheriff(Spec s, Swatch team)
        {
            Foundation(1.85f, 1.75f);
            const float b = 0.1f, fz = -0.6f;
            // Dark board roof behind the parapets, with a stovepipe and a rain barrel up top.
            body.Block(new Vector3(0, b, 0.12f), new Vector3(1.6f, 1.15f, 1.35f), Swatch.Adobe, Swatch.TimberDark);
            body.Cylinder(new Vector3(-0.45f, b + 1.15f, 0.35f), 0.06f, 0.06f, 0.45f, 6, Swatch.Iron, Swatch.Iron);
            Barrel(new Vector3(0.25f, b + 1.15f, 0.3f), 0.8f);
            body.Block(new Vector3(0, b + 1.15f, 0.78f), new Vector3(1.62f, 0.12f, 0.07f), Swatch.Adobe);
            body.Block(new Vector3(-0.79f, b + 1.15f, 0.12f), new Vector3(0.07f, 0.12f, 1.35f), Swatch.Adobe);
            body.Block(new Vector3(0.79f, b + 1.15f, 0.12f), new Vector3(0.07f, 0.12f, 1.35f), Swatch.Adobe);
            // Stepped front parapet with the brass star.
            body.Block(new Vector3(0, b, fz), new Vector3(1.75f, 1.55f, 0.12f), Swatch.Adobe, Swatch.Adobe);
            body.Block(new Vector3(0, b + 1.55f, fz), new Vector3(0.85f, 0.18f, 0.12f), Swatch.Adobe, Swatch.Adobe);
            body.Block(new Vector3(0, b + 1.5f, fz - 0.02f), new Vector3(1.8f, 0.06f, 0.16f), Swatch.TimberDark);
            body.Cylinder(new Vector3(0, b + 1.27f, fz - 0.07f), 0.26f, 0.26f, 0.001f, 12, Swatch.TimberDark, Swatch.TimberDark);
            Star(body, new Vector3(0, b + 1.28f, fz - 0.06f), 0.24f, 0.05f, Swatch.Brass);
            // Team-painted door, a barred window, a plank awning on posts, and a hitching post.
            Opening(-0.35f, b, fz - 0.06f, 0.36f, 0.68f, team, Swatch.TimberDark);
            Opening(0.4f, b + 0.4f, fz - 0.06f, 0.4f, 0.32f);
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(0.25f + i * 0.1f, b + 0.4f, fz - 0.11f), new Vector3(0.25f + i * 0.1f, b + 0.72f, fz - 0.11f), 0.022f, Swatch.Iron);
            var p = new Vector3[8];
            p[0] = new Vector3(-0.88f, b + 0.86f, -1.05f); p[1] = new Vector3(0.88f, b + 0.86f, -1.05f);
            p[2] = new Vector3(0.88f, b + 0.98f, fz - 0.06f); p[3] = new Vector3(-0.88f, b + 0.98f, fz - 0.06f);
            for (int i = 0; i < 4; i++) p[i + 4] = p[i] + Vector3.up * 0.05f;
            body.Hexa(p, Swatch.Weathered, Swatch.Weathered, true);
            body.Beam(new Vector3(-0.82f, b, -1.0f), new Vector3(-0.82f, b + 0.88f, -1.0f), 0.06f, Swatch.TimberDark);
            body.Beam(new Vector3(0.82f, b, -1.0f), new Vector3(0.82f, b + 0.88f, -1.0f), 0.06f, Swatch.TimberDark);
            FlagPole(s, new Vector3(0.65f, b + 1.27f, 0.6f), 0.95f);
            Lantern(new Vector3(-0.35f, b + 0.82f, -0.95f));
        }

        static void ShootingRange(Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(1.9f, 0.03f, 1.9f), Swatch.Stone, Swatch.Soil);
            Fence(new Vector3(-0.95f, 0, 0.95f), new Vector3(0.95f, 0, 0.95f));
            Fence(new Vector3(0.95f, 0, -0.95f), new Vector3(0.95f, 0, 0.95f));
            Fence(new Vector3(-0.95f, 0, -0.95f), new Vector3(-0.95f, 0, 0.1f));
            // Shed at the back left, roofed in the team colour.
            body.Block(new Vector3(-0.5f, 0.03f, 0.45f), new Vector3(0.8f, 0.72f, 0.8f), Swatch.Weathered, Swatch.Weathered);
            body.Gable(new Vector3(-0.5f, 0.75f, 0.45f), 0.8f, 0.8f, 0.4f, 0.1f, roof, Swatch.Weathered, true);
            Opening(-0.5f, 0.03f, 0.05f, 0.26f, 0.48f, Swatch.TimberDark, Swatch.Timber);
            // Round targets on posts, team-ringed, with hay bales below.
            for (int i = 0; i < 2; i++)
            {
                var at = new Vector3(0.25f + i * 0.45f, 0, 0.55f + i * 0.08f);
                body.Beam(at, at + Vector3.up * 0.55f, 0.05f, Swatch.TimberDark);
                body.Push(Matrix4x4.TRS(at + new Vector3(0, 0.62f, -0.04f), Quaternion.Euler(-90, 0, 0), Vector3.one));
                body.Cylinder(Vector3.zero, 0.22f, 0.22f, 0.04f, 12, Swatch.Canvas, Swatch.Canvas);
                body.Cylinder(new Vector3(0, 0.04f, 0), 0.15f, 0.15f, 0.01f, 12, team, team);
                body.Cylinder(new Vector3(0, 0.05f, 0), 0.08f, 0.08f, 0.01f, 10, Swatch.Canvas, Swatch.Canvas);
                body.Cylinder(new Vector3(0, 0.06f, 0), 0.03f, 0.03f, 0.01f, 8, Swatch.FeltBlack, Swatch.FeltBlack);
                body.Pop();
                body.Block(at + new Vector3(0, 0.03f, -0.22f), new Vector3(0.4f, 0.22f, 0.24f), Swatch.Hay, Swatch.Hay);
            }
            // The firing line: a bench, and bottles lined up on the front fence.
            body.Block(new Vector3(0.1f, 0.03f, -0.6f), new Vector3(0.7f, 0.3f, 0.25f), Swatch.Plank, Swatch.Plank);
            Fence(new Vector3(-0.2f, 0, -0.95f), new Vector3(0.95f, 0, -0.95f));
            for (int i = 0; i < 4; i++)
                body.Cylinder(new Vector3(0.05f + i * 0.22f, 0.32f, -0.95f), 0.025f, 0.015f, 0.12f, 5, i % 2 == 0 ? Swatch.Window : Swatch.Pine, Swatch.Window);
        }

        static void Stable(Swatch roof, Swatch team)
        {
            Foundation(2.9f, 1.8f, 0.08f);
            const float b = 0.08f;
            // Long, low barn with the ridge along its length.
            body.Block(new Vector3(-0.4f, b, 0.2f), new Vector3(2.0f, 0.85f, 1.25f), Swatch.Timber, Swatch.Timber);
            body.Gable(new Vector3(-0.4f, b + 0.85f, 0.2f), 2.0f, 1.25f, 0.52f, 0.13f, roof, Swatch.Timber, true);
            for (int i = 0; i < 2; i++)
            {
                float x = -0.85f + i * 0.9f;
                body.Block(new Vector3(x, b, -0.43f), new Vector3(0.6f, 0.62f, 0.03f), Swatch.TimberDark);
                body.Beam(new Vector3(x - 0.27f, b + 0.03f, -0.46f), new Vector3(x + 0.27f, b + 0.6f, -0.46f), 0.035f, Swatch.Paint);
                body.Beam(new Vector3(x + 0.27f, b + 0.03f, -0.46f), new Vector3(x - 0.27f, b + 0.6f, -0.46f), 0.035f, Swatch.Paint);
                body.Block(new Vector3(x, b + 0.6f, -0.46f), new Vector3(0.62f, 0.04f, 0.03f), Swatch.Paint);
            }
            // Weathervane on the ridge.
            body.Beam(new Vector3(-0.4f, b + 1.37f, 0.2f), new Vector3(-0.4f, b + 1.7f, 0.2f), 0.02f, Swatch.Brass);
            body.Push(new Vector3(-0.4f, b + 1.62f, 0.2f), 30f);
            body.Block(Vector3.zero, new Vector3(0.28f, 0.06f, 0.02f), Swatch.Brass);
            body.Pop();
            // Paddock on the right with a trough, hay, and a horse in team blanket.
            Fence(new Vector3(0.65f, 0, -0.85f), new Vector3(1.42f, 0, -0.85f));
            Fence(new Vector3(1.42f, 0, -0.85f), new Vector3(1.42f, 0, 0.85f));
            Fence(new Vector3(0.65f, 0, 0.85f), new Vector3(1.42f, 0, 0.85f));
            body.Block(new Vector3(1.15f, 0, 0.6f), new Vector3(0.3f, 0.14f, 0.4f), Swatch.TimberDark, Swatch.Denim);
            body.Blob(new Vector3(0.9f, 0f, 0.55f), new Vector3(0.18f, 0.2f, 0.18f), 7, 3, Swatch.Hay, 0.1f, 9);
            body.Push(new Vector3(1.05f, 0, -0.25f), 75f, 0.9f);
            HorseShape(body, team, false);
            body.Pop();
            // Buildings lane: a hitching rail out front with two horses, their heads nodding.
            body.Beam(new Vector3(-1.3f, 0, -1.0f), new Vector3(-1.3f, 0.42f, -1.0f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.45f, 0, -1.0f), new Vector3(0.45f, 0.42f, -1.0f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(-1.35f, 0.4f, -1.0f), new Vector3(0.5f, 0.4f, -1.0f), 0.04f, Swatch.Timber);
            HitchedHorse(new Vector3(-0.85f, 0f, -0.72f), 180f, team);
            HitchedHorse(new Vector3(-0.1f, 0f, -0.74f), 180f, Swatch.Canvas);
        }

        static void TeslaWorkshop(Swatch team)
        {
            Foundation(1.85f, 1.8f);
            const float b = 0.1f;
            body.Block(new Vector3(0, b, 0.25f), new Vector3(1.55f, 0.3f, 1.1f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(0, b + 0.3f, 0.25f), new Vector3(1.5f, 0.6f, 1.05f), Swatch.Iron, Swatch.Iron);
            // Sawtooth roof: three teeth with glazed faces towards the street.
            var p = new Vector3[8];
            for (int i = 0; i < 3; i++)
            {
                float x0 = -0.75f + i * 0.5f, x1 = x0 + 0.5f;
                p[0] = new Vector3(x0, b + 0.9f, -0.28f); p[1] = new Vector3(x1, b + 0.9f, -0.28f);
                p[2] = new Vector3(x1, b + 0.9f, 0.78f); p[3] = new Vector3(x0, b + 0.9f, 0.78f);
                p[4] = new Vector3(x0, b + 1.32f, -0.28f); p[5] = new Vector3(x1, b + 1.32f, -0.28f);
                p[6] = new Vector3(x1, b + 0.92f, 0.78f); p[7] = new Vector3(x0, b + 0.92f, 0.78f);
                body.Hexa(p, Swatch.Iron, Swatch.Shingle);
                body.Quad(new Vector3(x0 + 0.04f, b + 0.95f, -0.29f), new Vector3(x0 + 0.04f, b + 1.28f, -0.29f),
                    new Vector3(x1 - 0.04f, b + 1.28f, -0.29f), new Vector3(x1 - 0.04f, b + 0.95f, -0.29f), Swatch.Window);
                glow.Quad(new Vector3(x0 + 0.08f, b + 0.99f, -0.3f), new Vector3(x0 + 0.08f, b + 1.24f, -0.3f),
                    new Vector3(x1 - 0.08f, b + 1.24f, -0.3f), new Vector3(x1 - 0.08f, b + 0.99f, -0.3f), Swatch.Electric);
            }
            Opening(0, b, -0.3f, 0.42f, 0.62f, Swatch.TimberDark, Swatch.Brass);
            body.Block(new Vector3(0, b + 0.7f, -0.33f), new Vector3(0.9f, 0.16f, 0.04f), team);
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
        /// A stone lane tower on a 2x2 footprint: a battered base, a tapering shaft with a team band and arrow slits,
        /// a corbelled parapet and a team-coloured pyramid roof under a pennant. `shaft` is the wall's height.
        /// </summary>
        static void LaneTower(Spec s, Swatch team, Swatch roof, float shaft)
        {
            body.Block(Vector3.zero, new Vector3(1.8f, 0.14f, 1.8f), Swatch.Stone, Swatch.Stone);
            body.Cylinder(new Vector3(0, 0.14f, 0), 0.8f, 0.64f, 0.5f, 8, Swatch.Stone, Swatch.Stone);
            body.Cylinder(new Vector3(0, 0.64f, 0), 0.64f, 0.52f, shaft - 0.64f, 8, Swatch.Stone, Swatch.Stone);
            body.Cylinder(new Vector3(0, shaft * 0.55f, 0), 0.6f, 0.6f, 0.14f, 8, team, team, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var at = new Vector3(Mathf.Cos(a) * 0.57f, shaft * 0.3f, Mathf.Sin(a) * 0.57f);
                body.Block(at, new Vector3(0.06f, 0.3f, 0.06f), Swatch.Window);
            }
            // Corbelled parapet with merlons all round.
            body.Cylinder(new Vector3(0, shaft, 0), 0.52f, 0.72f, 0.16f, 8, Swatch.Stone, Swatch.Stone, false);
            body.Cylinder(new Vector3(0, shaft + 0.16f, 0), 0.72f, 0.72f, 0.3f, 8, Swatch.Stone, Swatch.Plank, false);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                body.Block(new Vector3(Mathf.Cos(a) * 0.68f, shaft + 0.46f, Mathf.Sin(a) * 0.68f), new Vector3(0.22f, 0.16f, 0.22f), Swatch.Stone);
            }
            body.Cylinder(new Vector3(0, shaft + 0.16f, 0), 0.5f, 0f, 0.95f, 8, roof, roof, false);
            FlagPole(s, new Vector3(0, shaft + 1.1f, 0), 0.5f);
            // Buildings lane: a swivel cannon on the parapet, its barrel run out over the merlons toward the target.
            var k = part.Clear();
            k.Block(new Vector3(0, 0f, 0.35f), new Vector3(0.26f, 0.14f, 0.36f), Swatch.TimberDark, Swatch.Timber);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.2f, 0.3f), Quaternion.Euler(84f, 0f, 0f), Vector3.one));
            k.Cylinder(Vector3.zero, 0.09f, 0.07f, 0.85f, 8, Swatch.Iron, Swatch.Iron);
            k.Cylinder(new Vector3(0, 0.78f, 0), 0.09f, 0.09f, 0.07f, 8, Swatch.Brass, Swatch.Iron);
            k.Pop();
            SetTurret(new Vector3(0, shaft + 0.46f, 0f), new Vector3(0, 0.29f, 1.15f), "Cannon");
        }

        // The watchtower with a multi-barrel drum on a swivel on the deck: the turret, turned toward its target.
        static void GatlingTower(Spec s, Swatch roof)
        {
            Watchtower(s, roof);
            const float y = 0.27f;
            body.Block(new Vector3(0, 1.98f, 0f), new Vector3(0.16f, 0.2f, 0.16f), Swatch.Iron);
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
            SetTurret(new Vector3(0, 2.18f, 0f), new Vector3(0, y, 0.78f), "Gatling");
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

        // Taller: a lookout mast above the roof and a long rifle laid on a rest over the front wall.
        static void SharpshooterTower(Spec s, Swatch roof)
        {
            Watchtower(s, roof);
            const float deck = 1.95f;
            body.Beam(new Vector3(0.3f, deck + 0.08f, 0.3f), new Vector3(0.3f, deck + 1.75f, 0.3f), 0.05f, Swatch.TimberDark);
            body.Block(new Vector3(0.3f, deck + 1.55f, 0.3f), new Vector3(0.3f, 0.06f, 0.3f), Swatch.Plank);
            // The long rifle on a swivel rest, its scope in brass: the turret.
            var k = part.Clear();
            k.Cylinder(Vector3.zero, 0.04f, 0.04f, 0.34f, 6, Swatch.Timber, Swatch.Iron);
            k.Beam(new Vector3(0, 0.36f, -0.28f), new Vector3(0, 0.36f, 0.95f), 0.032f, Swatch.Iron);
            k.Beam(new Vector3(0, 0.34f, -0.3f), new Vector3(0, 0.32f, -0.05f), 0.07f, Swatch.Timber);
            k.Beam(new Vector3(0, 0.42f, -0.05f), new Vector3(0, 0.42f, 0.25f), 0.03f, Swatch.Brass);
            SetTurret(new Vector3(0, deck + 0.08f, 0f), new Vector3(0, 0.36f, 0.95f), "Long rifle");
        }

        static void Watchtower(Spec s, Swatch roof)
        {
            const float deck = 1.95f, lo = 0.4f, hi = 0.3f;
            var legs = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            body.Block(Vector3.zero, new Vector3(0.9f, 0.04f, 0.9f), Swatch.Stone);
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(legs[i].x * lo, 0, legs[i].y * lo), new Vector3(legs[i].x * hi, deck, legs[i].y * hi), 0.08f, Swatch.Timber);
            for (int i = 0; i < 4; i++)
            {
                var a = legs[i]; var c = legs[(i + 1) % 4];
                float w0 = Mathf.Lerp(lo, hi, 0.1f), w1 = Mathf.Lerp(lo, hi, 0.85f);
                body.Beam(new Vector3(a.x * w0, 0.2f, a.y * w0), new Vector3(c.x * w1, deck * 0.85f, c.y * w1), 0.035f, Swatch.Weathered);
                body.Beam(new Vector3(c.x * w0, 0.2f, c.y * w0), new Vector3(a.x * w1, deck * 0.85f, a.y * w1), 0.035f, Swatch.Weathered);
            }
            body.Block(new Vector3(0, deck, 0), new Vector3(0.86f, 0.08f, 0.86f), Swatch.Plank, Swatch.Plank);
            // Half walls around the deck, corner posts holding a team-coloured pyramid roof.
            body.Block(new Vector3(0, deck + 0.08f, -0.4f), new Vector3(0.86f, 0.28f, 0.05f), Swatch.Weathered);
            body.Block(new Vector3(0, deck + 0.08f, 0.4f), new Vector3(0.86f, 0.28f, 0.05f), Swatch.Weathered);
            body.Block(new Vector3(-0.4f, deck + 0.08f, 0), new Vector3(0.05f, 0.28f, 0.76f), Swatch.Weathered);
            body.Block(new Vector3(0.4f, deck + 0.08f, 0), new Vector3(0.05f, 0.28f, 0.76f), Swatch.Weathered);
            for (int i = 0; i < 4; i++)
                body.Beam(new Vector3(legs[i].x * 0.4f, deck + 0.08f, legs[i].y * 0.4f), new Vector3(legs[i].x * 0.4f, deck + 0.68f, legs[i].y * 0.4f), 0.05f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0, deck + 0.68f, 0), 0.68f, 0f, 0.48f, 4, roof, roof, false, 45f);
            body.Cylinder(new Vector3(0, deck + 0.64f, 0), 0.68f, 0.66f, 0.04f, 4, Swatch.TimberDark, Swatch.TimberDark, false, 45f);
            // Ladder up the front.
            body.Beam(new Vector3(-0.12f, 0, -0.5f), new Vector3(-0.12f, deck, -0.36f), 0.03f, Swatch.TimberDark);
            body.Beam(new Vector3(0.12f, 0, -0.5f), new Vector3(0.12f, deck, -0.36f), 0.03f, Swatch.TimberDark);
            for (float y = 0.25f; y < deck; y += 0.25f)
            {
                float z = Mathf.Lerp(-0.5f, -0.36f, y / deck);
                body.Beam(new Vector3(-0.12f, y, z), new Vector3(0.12f, y, z), 0.025f, Swatch.Plank);
            }
            FlagPole(s, new Vector3(0, deck + 1.12f, 0), 0.55f);
            // Powered, it becomes a Tesla tower: a copper coil on the deck crowned with an electric orb.
            Coil(new Vector3(0.18f, deck + 0.08f, 0.18f), 0.4f, 0.07f);
        }
    }
}
