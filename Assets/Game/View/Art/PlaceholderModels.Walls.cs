using UnityEngine;

namespace AgeOfVillages.View
{
    // Walls round: the wall and gate pieces. Each fills its tile edge to edge, so a line of them reads as one wall.
    public static partial class PlaceholderModels
    {
        /// <summary>A palisade of pointed logs, no two the same height, a rail along it and the side's crest on a shield.</summary>
        static void WallPiece(Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1f, 0.12f, 1f), Swatch.Stone, Swatch.Stone);
            const int logs = 4;
            for (int i = 0; i < logs; i++)
            {
                float x = -0.375f + i * 0.25f;
                for (int j = 0; j < logs; j++)
                {
                    float z = -0.375f + j * 0.25f;
                    if (j != 1 && j != 2) continue;
                    float tall = 0.74f + 0.26f * Noise.Hash(i, j, 17);
                    body.Cylinder(new Vector3(x, 0.12f, z), 0.13f, 0.12f, tall, 6, i % 2 == 0 ? Swatch.Timber : Swatch.Weathered, Swatch.Plank, true, i * 30f);
                    body.Cylinder(new Vector3(x, 0.12f + tall, z), 0.12f, 0.01f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, i * 30f);
                }
            }
            body.Block(new Vector3(0, 0.6f, 0), new Vector3(1.02f, 0.07f, 0.55f), Swatch.TimberDark);
            for (int f = 0; f < 2; f++) { body.Push(Vector3.zero, f * 180f); WallShield(0.64f, 0.28f, team); body.Pop(); }
        }

        // The side's crest on a small board hung on the rail: the one spot of its colour on a run of wall.
        static void WallShield(float y, float z, Swatch team)
        {
            body.Block(new Vector3(0, y - 0.13f, -z - 0.01f), new Vector3(0.26f, 0.26f, 0.03f), Swatch.TimberDark);
            Crest(new Vector3(0, y, -z - 0.03f), 0.1f, team);
        }

        /// <summary>One gate by itself: two tall posts under a high beam, plank doors swung flat open, a bare way through.</summary>
        static void GatePiece(Swatch team)
        {
            body.Block(Vector3.zero, new Vector3(1.04f, 0.025f, 1.3f), Swatch.Dirt, Swatch.Dirt);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                body.Block(new Vector3(sx * 0.46f, 0, 0), new Vector3(0.2f, 2.0f, 0.24f), Swatch.TimberDark, Swatch.Timber);
                body.Block(new Vector3(sx * 0.46f, 0, 0), new Vector3(0.3f, 0.16f, 0.34f), Swatch.Stone);
                GateLeaf(new Vector3(sx * 0.4f, 0.03f, 0.12f), sx * 8f, 0.62f);
            }
            body.Block(new Vector3(0, 1.86f, 0), new Vector3(1.24f, 0.14f, 0.16f), Swatch.Timber, Swatch.Plank, true);
            Valance(new Vector3(0, 1.9f, -0.1f), 0.72f, 0.15f, 5, team);
            CrestBoard(new Vector3(0, 2.02f, 0), 0.5f, 0.26f, team);
        }

        // Wall-edge round: the Town Wall drawn as one continuous structure. Each section's model joins its neighbours:
        // links has a bit per direction (0 east, 1 north, 2 west, 3 south, 4 north-east, 5 north-west, 6 south-west,
        // 7 south-east) towards a neighbouring part of the line; gateLinks marks which of those are gates. A section
        // draws half of each joining run from its centre, so two neighbours meet in one unbroken palisade; ends and
        // turns get a corner post; a gate run is an open way: a tall post and a door swung open at each end, one thin beam above.
        static readonly float[] LinkYaw = { 90f, 0f, 270f, 180f, 45f, 315f, 225f, 135f };

        /// <summary>A section of a wall line for this owner joined to its neighbours (see the bits above), at the Town
        /// Wall's level (0 for a loose piece): the palisade grows a walkway at 2 and a stone footing at 3.</summary>
        public static GameObject WallSection(bool gate, int owner, int links, int gateLinks, int level)
        {
            string id = gate ? "gate" : "wall";
            var spec = SpecFor(CloseKey("w:" + id + ":" + owner + ":" + links + ":" + gateLinks + ":" + level), () => CloseUp(() => BuildSection(gate, owner, links, gateLinks, level)));
            return Assemble(spec, "Building " + id, owner, true);
        }

        static Spec BuildSection(bool gate, int owner, int links, int gateLinks, int level)
        {
            body.Clear();
            glow.Clear();
            lit.Clear();
            side = owner;
            var s = new Spec();
            var team = Swatches.Team(owner);
            float footing = level >= 3 ? 0.32f : 0.12f;
            int count = 0;
            bool straight = (links == 0b0101 || links == 0b1010 || links == 0b0101_0000 || links == 0b1010_0000);
            for (int k = 0; k < 8; k++)
            {
                if ((links & (1 << k)) == 0) continue;
                count++;
                float len = k < 4 ? 0.5f : 0.7071f;
                bool toGate = (gateLinks & (1 << k)) != 0;
                body.Push(Vector3.zero, LinkYaw[k]);
                if (gate && toGate) GateRun(len, team);
                else if (gate) { GateRun(len * 0.5f, team); GatePost(new Vector3(0, 0, len * 0.5f), team, LinkYaw[k]); }
                else Palisade(len, footing, team, level);
                body.Pop();
            }
            if (!gate)
            {
                if (count == 0) Palisade(0.3f, footing, team, level);
                if (!straight) CornerPost(footing, team, level);
                else
                {
                    // Every straight section carries the crest on both faces of the line.
                    body.Push(Vector3.zero, links == 0b0101 ? 0f : links == 0b1010 ? 90f : links == 0b0101_0000 ? -45f : 45f);
                    for (int f = 0; f < 2; f++) { body.Push(Vector3.zero, f * 180f); WallShield(footing + 0.54f, level >= 2 ? 0.31f : 0.14f, team); body.Pop(); }
                    body.Pop();
                }
            }
            else
            {
                if (count == 0) { GatePiece(team); return Finish(s, "gate", new Vector2(1, 1), 2.3f, true); }
                // The middle of a gate run carries the town's crest, over the beam and clear of the way.
                if (count >= 2 && (gateLinks & links) == links)
                {
                    body.Push(Vector3.zero, (links & 0b0101) != 0 ? 0f : (links & 0b1010) != 0 ? 90f : (links & 0b0101_0000) != 0 ? -45f : 45f);
                    for (int f = 0; f < 2; f++)
                    {
                        body.Push(Vector3.zero, f * 180f);
                        CrestBoard(new Vector3(0, 2.18f, -0.05f), 0.74f, 0.32f, team);
                        body.Pop();
                    }
                    body.Pop();
                }
            }
            return Finish(s, gate ? "gate" : "wall", new Vector2(1, 1), gate ? 3.2f : 1.2f + footing - 0.12f, true);
        }

        // A run of palisade from the centre along +z for len: footing, sharpened logs of uneven height and tone lashed to
        // two rails; a walkway from level 2, a taller stone footing with a coping from level 3.
        static void Palisade(float len, float footing, Swatch team, int level)
        {
            float l = len + 0.02f;
            body.Block(new Vector3(0, 0, l * 0.5f), new Vector3(level >= 3 ? 0.56f : 0.66f, footing, l), level >= 3 ? Swatch.Stone : Swatch.Dirt, Swatch.Stone);
            int logs = Mathf.Max(1, Mathf.RoundToInt(len / 0.17f));
            for (int i = 0; i < logs; i++)
            {
                float z = (i + 0.5f) * len / logs;
                int yaw = (i * 47 + (int)(len * 100)) % 360;
                float tall = 0.68f + 0.36f * Noise.Hash(i, logs * 3 + (int)(yaw * 0.1f), 23), thick = 0.095f + 0.03f * Noise.Hash(i, yaw, 29);
                var log = i % 3 == 1 ? Swatch.Weathered : i % 3 == 0 ? Swatch.Timber : Swatch.Bark;
                body.Cylinder(new Vector3(0, footing, z), thick, thick * 0.9f, tall, 6, log, Swatch.Plank, false, yaw);
                body.Cylinder(new Vector3(0, footing + tall, z), thick * 0.9f, 0.01f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, yaw);
            }
            body.Block(new Vector3(0, footing + 0.46f, l * 0.5f), new Vector3(level >= 2 ? 0.62f : 0.27f, 0.08f, l), Swatch.TimberDark);
            body.Block(new Vector3(0, footing + 0.24f, l * 0.5f), new Vector3(0.26f, 0.06f, l), Swatch.TimberDark);
            if (level >= 2) body.Block(new Vector3(0, footing + 0.58f, l * 0.5f), new Vector3(0.6f, 0.05f, l), Swatch.Plank, Swatch.Plank, true); // both sides: either may be the inside
        }

        // Part of a gate run from the centre along +z: worn ground to ride over, and one beam high overhead with a short
        // hem of cloth, so the way through is open to see from the play camera and taller than a hero.
        static void GateRun(float len, Swatch team)
        {
            float l = len + 0.02f;
            body.Block(new Vector3(0, 0, l * 0.5f), new Vector3(1.5f, 0.025f, l), Swatch.Dirt, Swatch.Dirt);
            for (int sx = -1; sx <= 1; sx += 2) body.Block(new Vector3(0, 0, l * 0.5f + sx * len * 0.22f), new Vector3(1.46f, 0.03f, 0.05f), Swatch.Soil, Swatch.Soil);
            body.Block(new Vector3(0, 2.04f, l * 0.5f), new Vector3(0.15f, 0.15f, l), Swatch.Timber, Swatch.Plank, true);
        }

        // One plank door hung at a post and swung open: it reaches length along its own +z from the hinge.
        static void GateLeaf(Vector3 hinge, float yaw, float length)
        {
            body.Push(hinge, yaw);
            int boards = Mathf.Max(2, Mathf.RoundToInt(length / 0.15f));
            for (int i = 0; i < boards; i++)
            {
                float w = length / boards;
                body.Block(new Vector3(0, 0.05f, (i + 0.5f) * w), new Vector3(0.06f, 0.86f + (i % 3) * 0.04f, w * 0.9f), i % 2 == 0 ? Swatch.Plank : Swatch.Weathered);
            }
            body.Beam(new Vector3(0.05f, 0.25f, 0.02f), new Vector3(0.05f, 0.25f, length - 0.02f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.05f, 0.75f, 0.02f), new Vector3(0.05f, 0.75f, length - 0.02f), 0.05f, Swatch.TimberDark);
            body.Beam(new Vector3(0.05f, 0.25f, 0.04f), new Vector3(0.05f, 0.75f, length - 0.04f), 0.05f, Swatch.TimberDark);
            body.Pop();
        }

        // The tall post at a gate's end, where the gate meets the palisade: braced, with a lamp and the side's pennant
        // board, and its plank door swung right back out of the way.
        static void GatePost(Vector3 at, Swatch team, float yaw)
        {
            body.Block(at, new Vector3(0.44f, 0.2f, 0.44f), Swatch.Stone);
            body.Block(at, new Vector3(0.3f, 2.3f, 0.3f), Swatch.TimberDark);
            // The watch box on top of the post, so a gate is two towers with a beam between.
            var box = at + Vector3.up * 2.28f;
            body.Block(box, new Vector3(0.66f, 0.06f, 0.66f), Swatch.Plank, Swatch.Plank, true);
            for (int i = 0; i < 4; i++)
            {
                body.Push(box, i * 90f);
                body.Block(new Vector3(0, 0.06f, -0.31f), new Vector3(0.62f, 0.2f + 0.03f * (i & 1), 0.04f), i % 2 == 0 ? Swatch.Weathered : Swatch.Timber);
                body.Beam(new Vector3(-0.29f, 0.04f, -0.29f), new Vector3(-0.29f, 0.62f, -0.29f), 0.05f, Swatch.TimberDark);
                body.Beam(new Vector3(0, -0.46f, -0.13f), new Vector3(0, 0f, -0.31f), 0.05f, Swatch.Timber);
                body.Pop();
            }
            body.Cylinder(box + Vector3.up * 0.6f, 0.56f, 0.02f, 0.34f, 4, Swatch.Cedar, Swatch.Cedar, true, 45f);
            body.Beam(at + new Vector3(0, 1.66f, -0.14f), at + new Vector3(0, 2.06f, -0.48f), 0.08f, Swatch.Timber);
            GateLeaf(at + new Vector3(0.17f, 0f, -0.1f), 90f, 0.75f);
            GateLeaf(at + new Vector3(-0.17f, 0f, -0.1f), -90f, 0.75f);
            // Whichever way the run goes, the banner and the lamp face the camera.
            body.Push(at, -yaw);
            lit.Push(Matrix4x4.Rotate(Quaternion.Euler(0, yaw, 0)) * Matrix4x4.TRS(at, Quaternion.Euler(0, -yaw, 0), Vector3.one));
            Banner(new Vector3(0, 1.9f, -0.2f), 0.26f, 0.66f, team);
            LampBox(new Vector3(0, 1.98f, -0.22f));
            lit.Pop();
            body.Pop();
        }

        // The post where a palisade turns or ends: a stouter log with a cap, a cloth band, a lamp on the strong wall.
        static void CornerPost(float footing, Swatch team, int level)
        {
            body.Block(Vector3.zero, new Vector3(0.62f, footing + 0.06f, 0.62f), Swatch.Stone, Swatch.Stone);
            body.Cylinder(new Vector3(0, footing, 0), 0.2f, 0.18f, 1.2f, 8, Swatch.TimberDark, Swatch.Plank);
            body.Cylinder(new Vector3(0, footing + 0.9f, 0), 0.205f, 0.2f, 0.12f, 8, team, team, false);
            if (level >= 3) LampBox(new Vector3(0, footing + 1.2f, 0));
            else body.Cylinder(new Vector3(0, footing + 1.2f, 0), 0.18f, 0.02f, 0.2f, 8, Swatch.Plank, Swatch.Plank, false);
        }

        /// <summary>Town-wall round: a camp's guard post: a log box of sandbags on short stilts under a sagging canvas.</summary>
        static void GuardPost(Spec s, Swatch team)
        {
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.34f : 0.34f, z = i < 2 ? -0.34f : 0.34f;
                body.Beam(new Vector3(x, 0, z), new Vector3(x, i < 2 ? 1.5f : 1.74f, z), 0.08f, i % 3 == 0 ? Swatch.Bark : Swatch.Timber);
                body.Push(Vector3.zero, i * 90f);
                body.Beam(new Vector3(-0.34f, 0.1f, -0.34f), new Vector3(0.34f, 0.6f, -0.34f), 0.045f, Swatch.TimberDark);
                for (int j = 0; j < 3; j++) body.Block(new Vector3(-0.28f + j * 0.28f, 0.8f, -0.37f), new Vector3(0.27f, 0.14f, 0.17f), j == 1 ? Swatch.Hay : Swatch.Canvas);
                if (i % 2 == 0) for (int j = 0; j < 2; j++) body.Block(new Vector3(-0.14f + j * 0.28f, 0.93f, -0.37f), new Vector3(0.27f, 0.12f, 0.15f), j == 1 ? Swatch.Canvas : Swatch.Hay);
                body.Pop();
            }
            body.Block(new Vector3(0, 0.72f, 0), new Vector3(0.86f, 0.08f, 0.86f), Swatch.Plank, Swatch.Plank, true);
            Slab(new Vector3(-0.46f, 1.5f, -0.46f), new Vector3(0.46f, 1.5f, -0.46f), new Vector3(0.46f, 1.78f, 0.44f), new Vector3(-0.46f, 1.78f, 0.44f), 0.03f, Swatch.Canvas);
            body.Push(Matrix4x4.TRS(new Vector3(0, 1.535f, -0.46f), Quaternion.Euler(-17f, 0, 0), Vector3.one));
            body.Block(new Vector3(0, 0, 0.47f), new Vector3(0.2f, 0.012f, 0.94f), team);
            body.Pop();
            Valance(new Vector3(0, 1.53f, -0.47f), 0.92f, 0.16f, 5, team);
            Ladder(new Vector3(0.1f, 0, -0.62f), new Vector3(0.1f, 0.78f, -0.46f), 0.22f, 3);
            FlagPole(s, new Vector3(0.34f, 1.78f, 0.34f), 0.6f);
            LampBox(new Vector3(-0.34f, 1.12f, -0.46f));
            doorX = float.NaN;
        }

        /// <summary>Town-wall round: the Outpost: a lone mast with a lookout's basket, a signal arm and a great lamp.</summary>
        static void Outpost(Spec s, Swatch team)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                var f = new Vector3(Mathf.Cos(a) * 0.4f, 0, Mathf.Sin(a) * 0.4f);
                body.Beam(f, new Vector3(f.x * 0.3f, 1.95f, f.z * 0.3f), 0.08f, Swatch.Bark);
                body.Block(f, new Vector3(0.18f, 0.1f, 0.18f), Swatch.Stone);
                float b1 = (90f + (i + 1) * 120f) * Mathf.Deg2Rad;
                var g = new Vector3(Mathf.Cos(b1) * 0.4f, 0, Mathf.Sin(b1) * 0.4f);
                for (int r = 0; r < 2; r++)
                {
                    float k = 1f - 0.7f * (0.5f + r * 0.6f) / 1.95f;
                    body.Beam(f * k + Vector3.up * (0.5f + r * 0.6f), g * k + Vector3.up * (0.5f + r * 0.6f), 0.045f, Swatch.TimberDark);
                }
            }
            // The basket.
            body.Cylinder(new Vector3(0, 1.92f, 0), 0.34f, 0.38f, 0.07f, 8, Swatch.TimberDark, Swatch.Plank);
            for (int i = 0; i < 8; i++)
            {
                body.Push(Vector3.zero, i * 45f + 22.5f);
                body.Block(new Vector3(0, 1.99f, -0.35f), new Vector3(0.26f, i % 2 == 0 ? 0.26f : 0.22f, 0.04f), i % 2 == 0 ? Swatch.Weathered : Swatch.Plank);
                body.Pop();
            }
            for (int i = -1; i <= 1; i++) { body.Push(Vector3.zero, i * 45f); Valance(new Vector3(0, 1.97f, -0.4f), 0.31f, 0.2f, 2, team, i == 0); body.Pop(); }
            // Mast, shade, lamp, signal arm with its shapes.
            body.Beam(new Vector3(0, 1.95f, 0), new Vector3(0, 3.0f, 0), 0.06f, Swatch.TimberDark);
            body.Cylinder(new Vector3(0, 2.62f, 0), 0.44f, 0.05f, 0.3f, 6, Swatch.Cedar, Swatch.Cedar, true, 30f);
            body.Beam(new Vector3(0, 2.46f, 0), new Vector3(0.44f, 2.56f, -0.1f), 0.04f, Swatch.Timber);
            LampBox(new Vector3(0.42f, 2.32f, -0.1f));
            FlagPole(s, new Vector3(0, 2.95f, 0), 0.5f);
            Ladder(new Vector3(0, 0, -0.44f), new Vector3(0, 1.92f, -0.36f), 0.2f, 6);
            Crate(new Vector3(0.04f, 0, 0.1f), 0.2f, 24f);
            body.Beam(new Vector3(-0.1f, 2.3f, -0.2f), new Vector3(-0.22f, 2.36f, -0.5f), 0.05f, Swatch.Brass);
            doorX = 0f;
        }
    }
}
