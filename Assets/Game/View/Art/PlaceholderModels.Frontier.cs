using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Content wave: the four buildings of the frontier (Switch House, Croupier's Post, Lightning Rod, Brazier), the
    /// Night Freight's engine and cars, and the Wheelhouse's great wheel. All in the shared model atlas.
    /// </summary>
    public static partial class PlaceholderModels
    {
        // Two tiles by one: a plank signal cabin on a stone foot with a bay window, and a row of tall levers beside it.
        static void SwitchHouse(Swatch team)
        {
            Foundation(1.85f, 0.9f);
            const float b = 0.1f;
            body.Block(new Vector3(-0.35f, b, 0.02f), new Vector3(0.95f, 0.4f, 0.74f), Swatch.Brick, Swatch.Stone);
            body.Block(new Vector3(-0.35f, b + 0.4f, 0.02f), new Vector3(1.0f, 0.62f, 0.78f), Swatch.Plank, Swatch.Shingle);
            Roof(new Vector3(-0.35f, b + 1.02f, 0.02f), 1.0f, 0.78f, 0.34f, 0.12f, Swatch.Shingle, Swatch.Plank, true, Swatch.TimberDark, 19);
            Opening(-0.35f, b + 0.56f, -0.38f, 0.7f, 0.32f);
            Valance(new Vector3(-0.35f, b + 0.56f, -0.4f), 1.0f, 0.14f, 7, team);
            body.Block(new Vector3(-0.86f, b + 0.34f, 0.02f), new Vector3(0.14f, 0.05f, 0.7f), Swatch.Plank);
            LampBox(new Vector3(0.18f, b + 0.62f, -0.36f));
            // Three levers in a frame, one thrown.
            body.Block(new Vector3(0.55f, b, -0.12f), new Vector3(0.62f, 0.14f, 0.3f), Swatch.Iron, Swatch.Iron);
            for (int i = 0; i < 3; i++)
            {
                var foot = new Vector3(0.37f + i * 0.18f, b + 0.12f, -0.12f);
                var top = foot + new Vector3(0f, 0.52f, i == 1 ? -0.26f : 0.1f);
                body.Beam(foot, top, 0.045f, Swatch.Iron);
                body.Blob(top, Vector3.one * 0.06f, 6, 3, i == 1 ? team : Swatch.Brass);
            }
            // The semaphore: a mast with a painted arm and a lamp.
            body.Beam(new Vector3(0.78f, b, 0.28f), new Vector3(0.78f, b + 1.75f, 0.28f), 0.07f, Swatch.TimberDark);
            body.Push(Matrix4x4.TRS(new Vector3(0.78f, b + 1.58f, 0.22f), Quaternion.Euler(0f, 0f, 28f), Vector3.one));
            body.Block(new Vector3(-0.26f, -0.07f, 0f), new Vector3(0.52f, 0.14f, 0.03f), team, team);
            body.Pop();
            glow.Blob(new Vector3(0.78f, b + 1.32f, 0.2f), Vector3.one * 0.07f, 6, 3, Swatch.Electric);
        }

        // A striped pavilion over a round felt table, with a small wheel of chance standing behind it.
        static void CroupiersPost(Spec s, Swatch team)
        {
            Foundation(1.8f, 1.8f);
            const float b = 0.1f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    body.Beam(new Vector3(sx * 0.72f, b, sz * 0.72f), new Vector3(sx * 0.72f, b + 1.05f, sz * 0.72f), 0.08f, Swatch.Timber);
            // The canopy: eight wedges to a peak, every other one in the side's colour.
            var peak = new Vector3(0f, b + 1.62f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float a0 = (i + 0.5f) * Mathf.PI / 4f, a1 = (i + 1.5f) * Mathf.PI / 4f;
                var p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 1.12f + Vector3.up * (b + 1.05f);
                var p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 1.12f + Vector3.up * (b + 1.05f);
                var c = i % 4 == 1 ? team : i % 2 == 0 ? Swatch.Canvas : Swatch.Duster;
                body.Tri(p0, peak, p1, c);
                body.Tri(p0, p1, peak, c);
                // The hem, cut the side's way: points for player 0, tabs for player 1, two to a wedge.
                for (int j = 0; j < 2; j++)
                {
                    float foot = side == 1 ? 0.36f : 0.1f, head = side == 1 ? 0.36f : 0.5f, m = 0.25f + j * 0.5f;
                    var drop = Vector3.down * 0.17f;
                    body.Quad(Vector3.Lerp(p0, p1, m - head * 0.5f), Vector3.Lerp(p0, p1, m + head * 0.5f), Vector3.Lerp(p0, p1, m + foot * 0.5f) + drop, Vector3.Lerp(p0, p1, m - foot * 0.5f) + drop, team, 0f, 1f, true);
                }
            }
            body.Cylinder(new Vector3(0f, b, -0.2f), 0.12f, 0.16f, 0.4f, 8, Swatch.TimberDark, Swatch.TimberDark);
            body.Cylinder(new Vector3(0f, b + 0.4f, -0.2f), 0.46f, 0.46f, 0.08f, 12, Swatch.TimberDark, Swatch.Pine);
            for (int i = 0; i < 4; i++) body.Cylinder(new Vector3(-0.18f + i * 0.12f, b + 0.48f, -0.3f + (i % 2) * 0.1f), 0.045f, 0.045f, 0.05f + i * 0.02f, 6, i % 2 == 0 ? Swatch.Brick : Swatch.Brass, Swatch.Canvas);
            part.Clear();
            WheelFace(part, 0.4f, 8);
            // The wheel of fortune stands over the peak, where the whole street sees it.
            AddSpinner(s, new Vector3(0f, b + 1.98f, -0.1f), Vector3.zero, Vector3.forward, 40f, "Post wheel");
            body.Beam(new Vector3(0f, b, 0f), new Vector3(0f, b + 2.0f, 0f), 0.08f, Swatch.TimberDark);
        }

        // One tile: an iron mast on a glazed foot with guy wires, and a copper ball at its head.
        static void LightningRod(Swatch team)
        {
            body.Cylinder(Vector3.zero, 0.34f, 0.26f, 0.16f, 8, Swatch.Stone, Swatch.Stone);
            for (int i = 0; i < 3; i++) body.Cylinder(new Vector3(0f, 0.16f + i * 0.1f, 0f), 0.15f, 0.11f, 0.08f, 8, Swatch.Canvas, Swatch.Canvas);
            body.Beam(new Vector3(0f, 0.4f, 0f), new Vector3(0f, 2.7f, 0f), 0.06f, Swatch.Iron);
            Banner(new Vector3(0f, 1.66f, -0.06f), 0.3f, 0.62f, team);
            doorX = float.NaN;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.4f;
                body.Beam(new Vector3(0f, 1.75f, 0f), new Vector3(Mathf.Cos(a) * 0.44f, 0f, Mathf.Sin(a) * 0.44f), 0.018f, Swatch.Iron);
            }
            body.Ring(new Vector3(0f, 2.2f, 0f), 0.1f, 0.2f, 8, Swatch.Copper);
            body.Blob(new Vector3(0f, 2.74f, 0f), Vector3.one * 0.12f, 8, 4, Swatch.Copper);
            body.Beam(new Vector3(0f, 2.8f, 0f), new Vector3(0f, 3.15f, 0f), 0.03f, Swatch.Brass);
            glow.Ring(new Vector3(0f, 2.45f, 0f), 0.07f, 0.13f, 8, Swatch.Electric);
        }

        // One tile: an iron fire basket on three legs over a ring of stones, heaped with logs and coals.
        static void Brazier(Swatch team)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                body.Blob(new Vector3(Mathf.Cos(a) * 0.4f, 0.04f, Mathf.Sin(a) * 0.4f), new Vector3(0.1f, 0.08f, 0.1f), 6, 3, i % 2 == 0 ? Swatch.Rock : Swatch.Stone, 0.2f, i);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                body.Beam(new Vector3(Mathf.Cos(a) * 0.34f, 0f, Mathf.Sin(a) * 0.34f), new Vector3(Mathf.Cos(a) * 0.22f, 0.5f, Mathf.Sin(a) * 0.22f), 0.05f, Swatch.Iron);
            }
            body.Cylinder(new Vector3(0f, 0.42f, 0f), 0.2f, 0.36f, 0.26f, 8, Swatch.Iron, Swatch.FeltBlack);
            body.Cylinder(new Vector3(0f, 0.64f, 0f), 0.38f, 0.38f, 0.05f, 8, Swatch.Iron, Swatch.FeltBlack, false);
            // The side's hem round the seen half of the basket, and a pair of fire irons.
            for (int i = -1; i <= 1; i++) { body.Push(Vector3.zero, i * 45f); Valance(new Vector3(0f, 0.66f, -0.37f), 0.3f, 0.17f, 2, team, true); body.Pop(); }
            doorX = float.NaN;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 0.9f;
                lit.Blob(new Vector3(Mathf.Cos(a) * 0.13f, 0.7f, Mathf.Sin(a) * 0.13f), new Vector3(0.1f, 0.07f, 0.1f), 5, 3, Swatch.Hay);
                body.Beam(new Vector3(Mathf.Cos(a) * 0.26f, 0.7f, Mathf.Sin(a) * 0.26f), new Vector3(-Mathf.Cos(a) * 0.22f, 0.82f, -Mathf.Sin(a) * 0.22f), 0.08f, Swatch.Bark);
            }
        }

        // ---- The wheel of chance ----

        /// <summary>The six events' wedge colours, in the rules' order.</summary>
        public static readonly Swatch[] WheelColors = { Swatch.Brick, Swatch.IceStone, Swatch.GoldFleck, Swatch.Copper, Swatch.Pine, Swatch.FeltBlack };

        // A wheel's face in the x-y plane, seen from -z: wedges in the events' colours (wedge 0 centred on the top,
        // clockwise for the viewer), a rim, spokes' pegs and a hub.
        static void WheelFace(MeshKit k, float r, int wedges)
        {
            float step = Mathf.PI * 2f / wedges;
            float depth = r * 0.06f;
            for (int i = 0; i < wedges; i++)
            {
                float a0 = Mathf.PI * 0.5f - (i - 0.5f) * step, a1 = a0 - step;
                const int cut = 3;
                for (int j = 0; j < cut; j++)
                {
                    float b0 = Mathf.Lerp(a0, a1, (float)j / cut), b1 = Mathf.Lerp(a0, a1, (j + 1f) / cut);
                    var p0 = new Vector3(Mathf.Cos(b0), Mathf.Sin(b0), 0f) * r; var p1 = new Vector3(Mathf.Cos(b1), Mathf.Sin(b1), 0f) * r;
                    var s = WheelColors[i % WheelColors.Length];
                    var f = Vector3.back * depth; var h = Vector3.forward * depth;
                    k.Tri(f, p0 + f, p1 + f, s);
                    k.Tri(h, p1 + h, p0 + h, Swatch.TimberDark);
                    k.Quad(p0 * 1.1f + f * 1.5f, p1 * 1.1f + f * 1.5f, p1 * 0.97f + f * 1.5f, p0 * 0.97f + f * 1.5f, Swatch.Brass, 0f, 1f, true);
                    k.Quad(p0 * 1.1f + f * 1.5f, p1 * 1.1f + f * 1.5f, p1 * 1.1f + h * 1.5f, p0 * 1.1f + h * 1.5f, Swatch.TimberDark, 0f, 1f, true);
                }
                var edge = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                k.Beam(edge * (r * 0.16f) + Vector3.back * depth * 1.4f, edge * (r * 1.0f) + Vector3.back * depth * 1.4f, r * 0.045f, Swatch.Canvas);
                k.Blob(edge * (r * 1.04f) + Vector3.back * depth * 2f, Vector3.one * r * 0.05f, 6, 3, Swatch.Canvas);
            }
            k.Blob(Vector3.back * depth, new Vector3(r * 0.17f, r * 0.17f, depth * 2.5f), 10, 4, Swatch.Brass);
        }

        /// <summary>The Wheelhouse's great wheel, centred on its axle, its face to -z: six wedges and twelve paddles round the rim.</summary>
        public static Mesh GreatWheel(float r)
        {
            var k = new MeshKit();
            WheelFace(k, r, WheelColors.Length);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                k.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r * 1.14f + Vector3.forward * 0.42f, Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg), Vector3.one));
                k.Block(new Vector3(0f, -0.05f, 0f), new Vector3(0.5f, 0.1f, 0.85f), Swatch.Plank, Swatch.Plank, true);
                k.Pop();
            }
            return k.ToMesh("Great wheel");
        }

        // ---- The Night Freight ----

        /// <summary>The engine, built along +z with its wheels on the rails at y 0: long black boiler, red lamp, iron plough.</summary>
        public static Mesh NightEngine()
        {
            var k = new MeshKit();
            k.Block(new Vector3(0, 0.3f, -0.1f), new Vector3(1.1f, 0.16f, 3.3f), Swatch.Iron);
            k.Push(Matrix4x4.TRS(new Vector3(0, 0.98f, 0.35f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
            k.Cylinder(new Vector3(0, -1.0f, 0), 0.5f, 0.5f, 2.1f, 10, Swatch.FeltBlack, Swatch.Iron);
            k.Cylinder(new Vector3(0, 1.1f, 0), 0.3f, 0.26f, 0.06f, 10, Swatch.Brick, Swatch.Brick);
            for (int i = 0; i < 3; i++) k.Cylinder(new Vector3(0, -0.75f + i * 0.75f, 0), 0.53f, 0.53f, 0.07f, 10, Swatch.Brick, Swatch.Brick, false);
            k.Pop();
            k.Cylinder(new Vector3(0, 1.42f, 1.0f), 0.14f, 0.16f, 0.45f, 8, Swatch.FeltBlack, Swatch.FeltBlack);
            k.Cylinder(new Vector3(0, 1.87f, 1.0f), 0.18f, 0.34f, 0.32f, 8, Swatch.FeltBlack, Swatch.Iron);
            k.Blob(new Vector3(0, 1.5f, 0.2f), new Vector3(0.2f, 0.2f, 0.2f), 8, 3, Swatch.Brass);
            k.Block(new Vector3(0, 0.46f, -1.2f), new Vector3(1.2f, 1.4f, 1.05f), Swatch.FeltBlack, Swatch.Iron);
            k.Block(new Vector3(0, 1.86f, -1.2f), new Vector3(1.4f, 0.1f, 1.3f), Swatch.Brick);
            for (int side = -1; side <= 1; side += 2)
            {
                k.Block(new Vector3(side * 0.61f, 1.15f, -1.2f), new Vector3(0.02f, 0.42f, 0.55f), Swatch.Window);
                for (int w = 0; w < 4; w++)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(side * 0.52f, 0.3f, -1.25f + w * 0.78f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    k.Cylinder(new Vector3(0, -0.06f, 0), 0.3f, 0.3f, 0.12f, 10, Swatch.Brick, Swatch.Iron);
                    k.Pop();
                }
                k.Beam(new Vector3(side * 0.62f, 0.34f, -1.25f), new Vector3(side * 0.62f, 0.34f, 1.1f), 0.06f, Swatch.Brass);
            }
            // The plough.
            k.Taper(new Vector3(0, 0.06f, 1.8f), new Vector2(1.5f, 0.75f), new Vector2(0.3f, 0.15f), 0.75f, Swatch.Iron, Swatch.Iron, new Vector2(0f, -0.25f));
            k.Cylinder(new Vector3(0, 1.5f, 1.38f), 0.14f, 0.14f, 0.22f, 8, Swatch.Brass, Swatch.Brass);
            return k.ToMesh("Night engine");
        }

        /// <summary>A freight car of one of three kinds (boxcar, coal hopper, strongroom car), built along +z.</summary>
        public static Mesh NightCar(int kind)
        {
            var k = new MeshKit();
            k.Block(new Vector3(0, 0.34f, 0), new Vector3(1.1f, 0.13f, 2.2f), Swatch.Iron, Swatch.TimberDark);
            for (int side = -1; side <= 1; side += 2)
                for (int w = -1; w <= 1; w += 2)
                {
                    k.Push(Matrix4x4.TRS(new Vector3(side * 0.5f, 0.24f, w * 0.72f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    k.Cylinder(new Vector3(0, -0.05f, 0), 0.24f, 0.24f, 0.1f, 8, Swatch.Iron, Swatch.Iron);
                    k.Pop();
                }
            if (kind == 0)
            {
                k.Block(new Vector3(0, 0.47f, 0), new Vector3(1.12f, 1.0f, 2.1f), Swatch.Brick, Swatch.TimberDark);
                k.Gable(new Vector3(0, 1.47f, 0), 1.12f, 2.1f, 0.2f, 0.06f, Swatch.TimberDark, Swatch.Brick, false);
                k.Block(new Vector3(0, 0.55f, 0), new Vector3(1.16f, 0.8f, 0.8f), Swatch.Weathered);
            }
            else if (kind == 1)
            {
                k.Taper(new Vector3(0, 0.47f, 0), new Vector2(0.8f, 1.7f), new Vector2(1.2f, 2.1f), 0.72f, Swatch.RockDark, Swatch.FeltBlack);
                for (int i = 0; i < 8; i++) k.Blob(new Vector3(-0.26f + (i % 2) * 0.52f, 1.2f, -0.75f + (i / 2) * 0.5f), new Vector3(0.34f, 0.2f, 0.32f), 6, 3, Swatch.FeltBlack, 0.25f, i);
            }
            else
            {
                k.Block(new Vector3(0, 0.47f, 0), new Vector3(1.1f, 0.95f, 2.0f), Swatch.Iron, Swatch.Iron);
                for (int i = -1; i <= 1; i++) k.Block(new Vector3(0, 0.47f, i * 0.7f), new Vector3(1.16f, 0.99f, 0.1f), Swatch.Brass, Swatch.Brass);
                k.Block(new Vector3(0, 1.42f, 0), new Vector3(0.5f, 0.2f, 0.8f), Swatch.RockDark, Swatch.RockDark);
            }
            return k.ToMesh("Night freight car");
        }
    }
}
