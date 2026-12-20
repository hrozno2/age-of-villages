using UnityEngine;

namespace AgeOfVillages.View
{
    // Walls round: the wall and gate pieces. Each fills its tile edge to edge, so a line of them reads as one wall.
    public static partial class PlaceholderModels
    {
        /// <summary>A log palisade on a stone footing, sharpened stakes on top, a team band along it.</summary>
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
                    body.Cylinder(new Vector3(x, 0.12f, z), 0.13f, 0.13f, 0.85f, 6, Swatch.Timber, Swatch.Plank, true, i * 30f);
                    body.Cylinder(new Vector3(x, 0.97f, z), 0.13f, 0.01f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, i * 30f);
                }
            }
            body.Block(new Vector3(0, 0.55f, 0), new Vector3(1.02f, 0.1f, 0.62f), team);
        }

        /// <summary>Two heavy posts, a crossbeam with a team banner and a pair of plank doors swung open.</summary>
        static void GatePiece(Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(1f, 0.08f, 1f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(-0.42f, 0.08f, 0), new Vector3(0.18f, 1.35f, 0.5f), Swatch.TimberDark);
            body.Block(new Vector3(0.42f, 0.08f, 0), new Vector3(0.18f, 1.35f, 0.5f), Swatch.TimberDark);
            body.Block(new Vector3(0, 1.43f, 0), new Vector3(1.1f, 0.14f, 0.16f), Swatch.Timber, Swatch.Plank);
            body.Block(new Vector3(0, 1.12f, 0), new Vector3(0.5f, 0.28f, 0.03f), team);
            GateLeaf(new Vector3(-0.33f, 0.08f, 0.2f), 12f, 0.6f);
            GateLeaf(new Vector3(0.33f, 0.08f, 0.2f), -12f, 0.6f);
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
            var spec = SpecFor("w:" + id + ":" + owner + ":" + links + ":" + gateLinks + ":" + level, () => BuildSection(gate, owner, links, gateLinks, level));
            return Assemble(spec, "Building " + id, owner, true);
        }

        static Spec BuildSection(bool gate, int owner, int links, int gateLinks, int level)
        {
            body.Clear();
            glow.Clear();
            lit.Clear();
            var s = new Spec();
            var team = Swatches.Team(owner);
            var roof = Swatches.TeamDark(owner);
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
                if (gate && toGate) GateRun(len, team, roof);
                else if (gate) { GateRun(len * 0.5f, team, roof); GatePost(new Vector3(0, 0, len * 0.5f), roof); }
                else Palisade(len, footing, team, level);
                body.Pop();
            }
            if (!gate)
            {
                if (count == 0) Palisade(0.3f, footing, team, level);
                if (!straight) CornerPost(footing, roof);
            }
            else
            {
                if (count == 0) { GatePiece(team, roof); return Finish(s, "gate", new Vector2(1, 1), 1.5f, true); }
                // The middle of a gate run carries the town's banner.
                if (count >= 2 && (gateLinks & links) == links) body.Block(new Vector3(0, 1.44f, 0), new Vector3(0.36f, 0.34f, 0.36f), team);
            }
            return Finish(s, gate ? "gate" : "wall", new Vector2(1, 1), gate ? 2.05f : 1.2f + footing - 0.12f, true);
        }

        // A run of palisade from the centre along +z for len: footing, sharpened logs, a team rail; a walkway from level 2.
        static void Palisade(float len, float footing, Swatch team, int level)
        {
            float l = len + 0.02f;
            body.Block(new Vector3(0, 0, l * 0.5f), new Vector3(0.62f, footing, l), Swatch.Stone, Swatch.Stone);
            int logs = Mathf.Max(1, Mathf.RoundToInt(len / 0.17f));
            for (int i = 0; i < logs; i++)
            {
                float z = (i + 0.5f) * len / logs;
                float yaw = (i * 47 + (int)(len * 100)) % 360;
                body.Cylinder(new Vector3(0, footing, z), 0.12f, 0.12f, 0.85f, 6, Swatch.Timber, Swatch.Plank, true, yaw);
                body.Cylinder(new Vector3(0, footing + 0.85f, z), 0.12f, 0.01f, 0.2f, 6, Swatch.Plank, Swatch.Plank, false, yaw);
            }
            body.Block(new Vector3(0, footing + 0.45f, l * 0.5f), new Vector3(0.3f, 0.09f, l), team);
            if (level >= 2) body.Block(new Vector3(0.24f, footing + 0.55f, l * 0.5f), new Vector3(0.26f, 0.05f, l), Swatch.Plank, Swatch.Plank);
        }

        // Part of a gate run from the centre along +z: worn ground to ride over and one thin beam high overhead, so the
        // way through is open to see from the play camera.
        static void GateRun(float len, Swatch team, Swatch roof)
        {
            float l = len + 0.02f;
            body.Block(new Vector3(0, 0, l * 0.5f), new Vector3(0.9f, 0.03f, l), Swatch.Soil, Swatch.Soil);
            body.Block(new Vector3(0, 1.78f, l * 0.5f), new Vector3(0.14f, 0.14f, l), Swatch.Timber, Swatch.Plank);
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

        // The tall post at a gate's end, where the gate meets the palisade.
        static void GatePost(Vector3 at, Swatch roof)
        {
            body.Block(at, new Vector3(0.34f, 1.95f, 0.34f), Swatch.TimberDark);
            body.Block(at + Vector3.up * 1.95f, new Vector3(0.44f, 0.1f, 0.44f), roof, roof);
            GateLeaf(at + new Vector3(0.17f, 0f, -0.1f), 90f, 0.75f);
        }

        // The post where a palisade turns or ends.
        static void CornerPost(float footing, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(0.66f, footing + 0.04f, 0.66f), Swatch.Stone, Swatch.Stone);
            body.Block(new Vector3(0, footing, 0), new Vector3(0.36f, 1.25f, 0.36f), Swatch.TimberDark);
            body.Block(new Vector3(0, footing + 1.25f, 0), new Vector3(0.44f, 0.1f, 0.44f), roof, roof);
        }

        /// <summary>Town-wall round: a sandbagged lookout on short stilts with a team awning: a fortified camp's guard post.</summary>
        static void GuardPost(Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(0.9f, 0.05f, 0.9f), Swatch.Stone);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.32f : 0.32f, z = i < 2 ? -0.32f : 0.32f;
                body.Beam(new Vector3(x, 0, z), new Vector3(x, 1.0f, z), 0.07f, Swatch.Timber);
            }
            body.Block(new Vector3(0, 0.9f, 0), new Vector3(0.8f, 0.08f, 0.8f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, 0.98f, -0.34f), new Vector3(0.8f, 0.3f, 0.12f), Swatch.Hay);
            body.Block(new Vector3(0, 0.98f, 0.34f), new Vector3(0.8f, 0.3f, 0.12f), Swatch.Hay);
            body.Block(new Vector3(0, 1.55f, 0), new Vector3(0.9f, 0.06f, 0.9f), roof, team);
            body.Beam(new Vector3(-0.38f, 0.98f, -0.38f), new Vector3(-0.38f, 1.55f, -0.38f), 0.04f, Swatch.TimberDark);
            body.Beam(new Vector3(0.38f, 0.98f, 0.38f), new Vector3(0.38f, 1.55f, 0.38f), 0.04f, Swatch.TimberDark);
        }

        /// <summary>Town-wall round: a tall pole lookout with a lantern and a signal flag: the Outpost.</summary>
        static void Outpost(Spec s, Swatch team, Swatch roof)
        {
            body.Block(Vector3.zero, new Vector3(0.95f, 0.06f, 0.95f), Swatch.Stone, Swatch.Stone);
            body.Beam(new Vector3(-0.28f, 0, -0.28f), new Vector3(-0.18f, 2.1f, -0.18f), 0.07f, Swatch.Timber);
            body.Beam(new Vector3(0.28f, 0, -0.28f), new Vector3(0.18f, 2.1f, -0.18f), 0.07f, Swatch.Timber);
            body.Beam(new Vector3(0.28f, 0, 0.28f), new Vector3(0.18f, 2.1f, 0.18f), 0.07f, Swatch.Timber);
            body.Beam(new Vector3(-0.28f, 0, 0.28f), new Vector3(-0.18f, 2.1f, 0.18f), 0.07f, Swatch.Timber);
            body.Block(new Vector3(0, 2.1f, 0), new Vector3(0.6f, 0.07f, 0.6f), Swatch.Plank, Swatch.Plank);
            body.Block(new Vector3(0, 2.17f, -0.27f), new Vector3(0.6f, 0.22f, 0.04f), Swatch.Weathered);
            body.Block(new Vector3(0, 2.17f, 0.27f), new Vector3(0.6f, 0.22f, 0.04f), Swatch.Weathered);
            body.Cylinder(new Vector3(0, 2.6f, 0), 0.45f, 0f, 0.35f, 4, roof, roof, false, 45f);
            body.Beam(new Vector3(0, 2.17f, 0), new Vector3(0, 2.6f, 0), 0.04f, Swatch.TimberDark);
            body.Block(new Vector3(0.22f, 2.3f, 0.22f), new Vector3(0.1f, 0.14f, 0.1f), Swatch.Brass);
            body.Block(new Vector3(0.36f, 2.55f, 0), new Vector3(0.28f, 0.16f, 0.02f), team);
        }
    }
}
