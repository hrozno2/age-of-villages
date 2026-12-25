using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The small towns on the war table, each people building its own way: the Compact's shingled timber homesteads
    /// behind a palisade, the Rust Saints' riveted towers round a great gear, the Dune Kin's tents and awnings, the
    /// Brass Dominion's brick works with chimneys and a domed counting house, and the Elder Pact's black spires, ice and
    /// crooked huts with lit windows. A town is drawn for a circle of radius 1 and grows with its fort.
    /// </summary>
    public static class WarTowns
    {
        /// <summary>The colour a people's land, borders and flags wear on the map.</summary>
        public static Color32 Tint(string faction)
        {
            switch (faction)
            {
                case FactionArt.Compact: return new Color32(0x2F, 0x7B, 0xD8, 255);
                case FactionArt.Saints: return new Color32(0xE2, 0x5A, 0x1C, 255);
                case FactionArt.Kin: return new Color32(0xF2, 0xB8, 0x22, 255);
                case FactionArt.Dominion: return new Color32(0xB0, 0x1E, 0x48, 255);
                case FactionArt.Elder: return new Color32(0x84, 0x4A, 0xD6, 255);
                default: return FactionArt.Of(faction).Primary;
            }
        }

        static Color32 C(int hex, float k = 1f) { return TableMesh.Rgb(hex, k); }

        // Spots round the middle, nearest first; a bigger town fills more of them.
        static readonly Vector2[] Spots =
        {
            new Vector2(-0.42f, 0.14f), new Vector2(0.40f, 0.22f), new Vector2(0.16f, -0.46f), new Vector2(-0.34f, -0.40f), new Vector2(0.58f, -0.22f),
            new Vector2(-0.10f, 0.56f), new Vector2(-0.70f, -0.10f), new Vector2(0.32f, 0.62f), new Vector2(-0.52f, 0.52f), new Vector2(0.50f, -0.58f),
        };

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        public static TableMesh Town(string people, int fort, bool capital)
        {
            var m = new TableMesh { Grounding = 0.12f };
            int houses = Mathf.Min(Spots.Length, 3 + fort * 2 + (capital ? 2 : 0));
            // Trodden ground under it.
            m.At(Vector3.zero);
            int dirt = people == FactionArt.Elder ? 0x3A3440 : people == FactionArt.Kin ? 0xD1AE6E : people == FactionArt.Dominion ? 0x8B7A6A : 0xA98A5E;
            m.Grounding = 0f; m.At(Vector3.zero, 20f); m.Cone(V(0, 0.012f, 0), fort > 0 ? 0.92f : 0.7f, 0f, 0.015f, 9, C(dirt)); m.Grounding = 0.12f;
            for (int i = 0; i < houses; i++)
            {
                float yaw = Mathf.Round(WarLand.Hash(i, fort, 91) * 4f) * 90f + (WarLand.Hash(i, 2, 92) - 0.5f) * 30f;
                m.At(V(Spots[i].x, 0.01f, Spots[i].y), yaw, 1.2f + 0.25f * WarLand.Hash(i, 3, 93));
                House(m, people, i);
            }
            m.At(Vector3.zero, 0f, capital ? 1.5f : 1.25f);
            Hall(m, people, capital);
            m.At(Vector3.zero);
            if (fort > 0) Walls(m, people, fort);
            return m;
        }

        static void Window(TableMesh m, Vector3 at, float s)
        {
            m.Glow = 1f; float g = m.Grounding; m.Grounding = 0f;
            m.Box(at, V(s, s * 1.2f, 0.012f), C(0xFFC766)); m.Glow = 0f; m.Grounding = g;
        }

        static void House(TableMesh m, string people, int i)
        {
            float k = 0.9f + 0.2f * WarLand.Hash(i, 7, 94);
            switch (people)
            {
                case FactionArt.Compact:
                    m.Box(Vector3.zero, V(0.30f, 0.15f, 0.20f), C(0xA9794C, k)); m.Roof(V(0, 0.15f, 0), V(0.30f, 0.14f, 0.20f), C(i % 3 == 0 ? 0x3E6A9C : 0x6B4A33, k), C(0x94683F, k), 0.03f);
                    m.Box(V(0.10f, 0.15f, 0.05f), V(0.05f, 0.17f, 0.05f), C(0x8E8375)); Window(m, V(-0.05f, 0.05f, -0.106f), 0.05f); break;
                case FactionArt.Saints:
                    if (i % 3 == 1) { m.Cone(Vector3.zero, 0.11f, 0.10f, 0.26f, 8, C(0x9C5A34, k), true); m.Cone(V(0, 0.26f, 0), 0.12f, 0f, 0.09f, 8, C(0x5F8F84)); }
                    else { m.Box(Vector3.zero, V(0.28f, 0.16f, 0.22f), C(0x8B5233, k)); m.Box(V(0, 0.16f, 0), V(0.32f, 0.03f, 0.26f), C(0xB7683A, k)); m.Cone(V(0.08f, 0.18f, 0), 0.03f, 0.025f, 0.18f, 6, C(0x4D4038)); }
                    Window(m, V(-0.04f, 0.06f, -0.115f), 0.05f); break;
                case FactionArt.Kin:
                    if (i % 4 == 2) { m.Box(Vector3.zero, V(0.24f, 0.17f, 0.22f), C(0xE2C48C, k)); m.Box(V(0, 0.17f, 0), V(0.27f, 0.025f, 0.25f), C(0xC9A368)); Window(m, V(0, 0.06f, -0.115f), 0.045f); }
                    else { m.Cone(Vector3.zero, 0.19f, 0.15f, 0.07f, 8, C(0xEFE0BE, k), false, 0f, false); m.Cone(V(0, 0.07f, 0), 0.2f, 0f, 0.17f, 8, C(i % 2 == 0 ? 0xD9A033 : 0x56408F, k), false, 0f, false); m.Cone(V(0, 0.22f, 0), 0.012f, 0.01f, 0.08f, 4, C(0x5B4227)); }
                    break;
                case FactionArt.Dominion:
                    m.Box(Vector3.zero, V(0.32f, 0.2f, 0.2f), C(0x8C3F36, k));
                    for (int r = 0; r < 2; r++) { m.Roof(V(-0.08f + r * 0.16f, 0.2f, 0), V(0.16f, 0.09f, 0.2f), C(0x51484A), C(0x7B352E), 0.012f); }
                    m.Cone(V(0.12f, 0.2f, 0.06f), 0.035f, 0.028f, 0.3f, 7, C(0x6E3029), true); Window(m, V(-0.07f, 0.08f, -0.105f), 0.05f); Window(m, V(0.05f, 0.08f, -0.105f), 0.05f); break;
                case FactionArt.Elder:
                    if (i % 2 == 0)
                    {
                        // A hag's hut on stilts, leaning.
                        m.Box(V(-0.06f, 0, -0.05f), V(0.025f, 0.13f, 0.025f), C(0x2A2228)); m.Box(V(0.06f, 0, 0.05f), V(0.025f, 0.13f, 0.025f), C(0x2A2228));
                        m.Box(V(0.01f, 0.12f, 0), V(0.2f, 0.13f, 0.17f), C(0x4A3B45, k), 1.15f); m.Cone(V(0.015f, 0.25f, 0), 0.18f, 0f, 0.24f, 5, C(0x2E2534), false, 0.1f, false);
                        m.Glow = 1.5f; m.Box(V(0.02f, 0.16f, -0.1f), V(0.05f, 0.055f, 0.012f), C(0x9BE052)); m.Glow = 0f;
                    }
                    else for (int c = 0; c < 3; c++) m.Cone(V((c - 1) * 0.07f, 0, c == 1 ? 0.05f : -0.03f), 0.05f, 0f, 0.2f + 0.13f * (c & 1), 5, C(c == 1 ? 0xBFE2F2 : 0x8FC2DE), false, 0.1f * c, false);
                    break;
                default:
                    m.Box(Vector3.zero, V(0.24f, 0.13f, 0.18f), C(0xA39A8B, k)); m.Roof(V(0, 0.13f, 0), V(0.24f, 0.1f, 0.18f), C(0x7D7365), C(0x948A7B), 0.02f); break;
            }
        }

        static void Hall(TableMesh m, string people, bool capital)
        {
            switch (people)
            {
                case FactionArt.Compact:
                    m.Box(Vector3.zero, V(0.46f, 0.26f, 0.32f), C(0xB98A5A)); m.Roof(V(0, 0.26f, 0), V(0.46f, 0.2f, 0.32f), C(0x2F5E96), C(0xA87849), 0.04f);
                    m.Box(V(0, 0.26f, 0), V(0.15f, 0.34f, 0.15f), C(0xC59A68)); m.Cone(V(0, 0.6f, 0), 0.13f, 0f, 0.2f, 4, C(0x2A5186), false, 0.125f, false);
                    Window(m, V(-0.13f, 0.1f, -0.168f), 0.06f); Window(m, V(0.13f, 0.1f, -0.168f), 0.06f); Window(m, V(0, 0.46f, -0.082f), 0.055f);
                    if (capital) { m.Box(V(0.36f, 0, 0.1f), V(0.07f, 0.24f, 0.07f), C(0x6B4A33)); m.Cone(V(0.36f, 0.24f, 0.1f), 0.1f, 0.1f, 0.16f, 8, C(0x8F6A45), true); m.Cone(V(0.36f, 0.4f, 0.1f), 0.11f, 0f, 0.07f, 8, C(0x2F5E96)); }
                    break;
                case FactionArt.Saints:
                    m.Cone(Vector3.zero, 0.26f, 0.2f, 0.34f, 8, C(0x9A5430), true, 0f, false); m.Cone(V(0, 0.34f, 0), 0.15f, 0.12f, 0.24f, 8, C(0xB5653A), true, 0f, false);
                    m.Cone(V(0, 0.58f, 0), 0.12f, 0f, 0.34f, 8, C(0x6FA99A));
                    // The great gear, half sunk beside the tower.
                    for (int t = 0; t < 12; t++) { float a = t * Mathf.PI / 6f; m.Box(V(Mathf.Cos(a) * 0.23f, 0.14f + Mathf.Sin(a) * 0.23f, -0.26f), V(0.09f, 0.09f, 0.06f), C(t % 2 == 0 ? 0xC77B43 : 0x8F5230)); }
                    Window(m, V(0, 0.4f, -0.15f), 0.07f);
                    if (capital) for (int s = -1; s <= 1; s += 2) { m.Cone(V(s * 0.34f, 0, 0.12f), 0.07f, 0.055f, 0.6f, 7, C(0x6B4130), true); m.Cone(V(s * 0.34f, 0.6f, 0.12f), 0.075f, 0.075f, 0.05f, 7, C(0xC77B43), true); }
                    break;
                case FactionArt.Kin:
                    m.Cone(Vector3.zero, 0.3f, 0.25f, 0.14f, 10, C(0xF1E3C2), false, 0f, false); m.Cone(V(0, 0.14f, 0), 0.34f, 0.1f, 0.22f, 10, C(0xE0A52F), false, 0f, false); m.Cone(V(0, 0.36f, 0), 0.1f, 0f, 0.2f, 10, C(0x56408F), false, 0f, false);
                    m.Box(V(0, 0.01f, -0.28f), V(0.1f, 0.12f, 0.02f), C(0x4C3A7A));
                    for (int s = -1; s <= 1; s += 2) { m.Cone(V(s * 0.36f, 0, -0.14f), 0.015f, 0.012f, 0.34f, 4, C(0x5B4227)); m.Blob(V(s * 0.36f, 0.36f, -0.14f), V(0.11f, 0.05f, 0.11f), C(0x6E8B3D), 0.25f, 5 + s); }
                    if (capital) { m.Cone(V(0.02f, 0, 0.36f), 0.2f, 0.17f, 0.12f, 8, C(0xF1E3C2), false, 0f, false); m.Cone(V(0.02f, 0.12f, 0.36f), 0.22f, 0f, 0.24f, 8, C(0x56408F), false, 0f, false); }
                    break;
                case FactionArt.Dominion:
                    m.Box(Vector3.zero, V(0.5f, 0.3f, 0.34f), C(0x9B4339)); m.Box(V(0, 0.3f, 0), V(0.54f, 0.035f, 0.38f), C(0xC89B4A));
                    m.Cone(V(0, 0.33f, 0), 0.15f, 0.15f, 0.09f, 12, C(0x9B4339)); m.Blob(V(0, 0.42f, 0), V(0.16f, 0.16f, 0.16f), C(0xD9AC52), 0f, 1, true, 0.2f); m.Cone(V(0, 0.56f, 0), 0.02f, 0f, 0.14f, 5, C(0xE8C67A));
                    for (int s = -1; s <= 1; s += 2) m.Cone(V(s * 0.2f, 0.3f, 0.1f), 0.045f, 0.035f, capital ? 0.62f : 0.42f, 8, C(0x7A3630), true);
                    for (int w = -1; w <= 1; w++) Window(m, V(w * 0.15f, 0.11f, -0.178f), 0.065f);
                    break;
                case FactionArt.Elder:
                    float h = capital ? 1.5f : 0.85f;
                    m.Cone(Vector3.zero, 0.24f, 0.13f, h * 0.45f, 6, C(0x2B2733), false, 0f, false); m.Cone(V(0, h * 0.45f, 0), 0.17f, 0.07f, h * 0.35f, 6, C(0x373041), false, 0.05f, false); m.Cone(V(0, h * 0.8f, 0), 0.1f, 0f, h * 0.4f, 6, C(0x1F1B27), false, 0.1f, false);
                    for (int s = 0; s < 4; s++) { float a = s * Mathf.PI * 0.5f + 0.6f; m.Cone(V(Mathf.Cos(a) * 0.23f, 0, Mathf.Sin(a) * 0.23f), 0.06f, 0f, h * (0.4f + 0.1f * s), 5, C(0x2B2733), false, 0f, false); }
                    m.Glow = 1.5f; m.Box(V(0, h * 0.52f, -0.14f), V(0.05f, 0.14f, 0.02f), C(0xB48BFF)); m.Box(V(0, h * 0.2f, -0.215f), V(0.07f, 0.11f, 0.02f), C(0x9BE052)); m.Glow = 0f;
                    break;
                default: House(m, people, 0); break;
            }
        }

        static void Walls(TableMesh m, string people, int fort)
        {
            int posts = 22; float r = 0.94f, h = 0.10f + 0.045f * fort;
            for (int i = 0; i < posts; i++)
            {
                float a = (i + 0.5f) / posts * Mathf.PI * 2f, deg = -a * Mathf.Rad2Deg + 90f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 270f)) < 12f) continue; // the gate, towards the viewer
                m.At(V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), deg);
                switch (people)
                {
                    case FactionArt.Compact: for (int k = -1; k <= 1; k++) m.Cone(V(k * 0.085f, 0, 0), 0.042f, 0.012f, h + 0.02f * (k & 1), 5, C(0x7C5636, 0.9f + 0.1f * k)); break;
                    case FactionArt.Saints: m.Box(Vector3.zero, V(0.26f, h * (i % 2 == 0 ? 1f : 0.82f), 0.05f), C(i % 3 == 0 ? 0xB7683A : 0x7E4A30)); break;
                    case FactionArt.Kin: m.Box(Vector3.zero, V(0.28f, h * 0.8f, 0.07f), C(0xE0C189)); break;
                    case FactionArt.Dominion: m.Box(Vector3.zero, V(0.28f, h, 0.08f), C(0x84392F)); m.Box(V(0, h, 0), V(0.12f, 0.035f, 0.09f), C(0xC89B4A)); break;
                    case FactionArt.Elder: m.Cone(Vector3.zero, 0.07f, 0f, h * 1.5f, 5, C(i % 3 == 0 ? 0x9CCBE4 : 0x2E2836), false, 0.1f * i, false); break;
                    default: m.Box(Vector3.zero, V(0.27f, h, 0.06f), C(0x8F8676)); break;
                }
            }
            int towers = fort + 1;
            for (int i = 0; i < towers; i++)
            {
                float a = (i / (float)towers * 300f + 300f) * Mathf.Deg2Rad;
                m.At(V(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                int body = people == FactionArt.Compact ? 0x8C6440 : people == FactionArt.Saints ? 0x9A5430 : people == FactionArt.Kin ? 0xE5CB97 : people == FactionArt.Dominion ? 0x93413A : people == FactionArt.Elder ? 0x2B2733 : 0x8F8676;
                int top = people == FactionArt.Compact ? 0x2F5E96 : people == FactionArt.Saints ? 0x6FA99A : people == FactionArt.Kin ? 0x56408F : people == FactionArt.Dominion ? 0xD0A24E : 0x4C3C63;
                m.Cone(Vector3.zero, 0.1f, 0.08f, 0.34f, 6, C(body), true, 0f, false); m.Cone(V(0, 0.34f, 0), 0.13f, 0f, 0.16f, 6, C(top), false, 0f, false);
            }
        }

        /// <summary>A small ring of standing stones: the mark of land nobody holds.</summary>
        public static TableMesh Stones()
        {
            var m = new TableMesh { Grounding = 0.1f };
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                m.At(V(Mathf.Cos(a) * 0.36f, 0, Mathf.Sin(a) * 0.36f), i * 47f);
                m.Box(Vector3.zero, V(0.12f, 0.22f + 0.1f * WarLand.Hash(i, 1, 95), 0.08f), C(0xB9B2A2, 0.9f + 0.2f * WarLand.Hash(i, 2, 95)), 0.75f);
            }
            return m;
        }

        /// <summary>The flag over a town: a pole with a brass ball and a cloth that wears the emblem.</summary>
        public static TableMesh Flag()
        {
            var m = new TableMesh { Grounding = 0f };
            m.At(Vector3.zero); m.Cone(Vector3.zero, 0.055f, 0.04f, 2.5f, 6, C(0x54381F)); m.Blob(V(0, 2.54f, 0), V(0.09f, 0.09f, 0.09f), C(0xF0C766), 0f, 1);
            m.Kind = TableMesh.Cloth; m.Banner(V(0.04f, 2.42f, 0), 1.75f, 1.12f, new Color32(255, 255, 255, 255));
            return m;
        }

        // ---------------- Things that travel ----------------

        /// <summary>Two riders and a standard-bearer, heading along +z.</summary>
        public static TableMesh Riders()
        {
            var m = new TableMesh { Grounding = 0f };
            for (int k = 0; k < 3; k++)
            {
                var o = k == 0 ? V(0, 0, 0.16f) : V(k == 1 ? -0.13f : 0.13f, 0, -0.08f);
                int horse = k == 0 ? 0x6B4228 : k == 1 ? 0x3F2A1E : 0x8C6A45;
                m.At(o);
                m.Box(V(0, 0.1f, 0), V(0.07f, 0.08f, 0.2f), C(horse)); m.Box(V(0, 0.16f, 0.11f), V(0.045f, 0.1f, 0.06f), C(horse, 0.9f)); m.Box(V(0, 0.22f, 0.15f), V(0.04f, 0.045f, 0.08f), C(horse));
                for (int l = 0; l < 4; l++) m.Box(V(l % 2 == 0 ? -0.025f : 0.025f, 0, l < 2 ? -0.075f : 0.075f), V(0.02f, 0.11f, 0.02f), C(horse, 0.7f));
                m.Box(V(0, 0.18f, -0.01f), V(0.07f, 0.11f, 0.05f), C(k == 0 ? 0x8E3B2A : 0x4E5C6B)); m.Blob(V(0, 0.32f, -0.01f), V(0.03f, 0.03f, 0.03f), C(0xD8A87E), 0f, 1); m.Cone(V(0, 0.335f, -0.01f), 0.06f, 0.02f, 0.03f, 7, C(0x3A2A1C));
            }
            m.At(V(0, 0, 0.14f)); m.Cone(V(0.05f, 0.15f, 0), 0.012f, 0.01f, 0.62f, 4, C(0x54381F));
            m.Kind = TableMesh.Cloth; m.Banner(V(0.055f, 0.76f, 0), 0.4f, 0.27f, new Color32(255, 255, 255, 255));
            return m;
        }

        public static TableMesh Puff() { var m = new TableMesh { Grounding = 0f, Kind = TableMesh.Puff }; m.Blob(Vector3.zero, Vector3.one, new Color32(255, 255, 255, 255), 0.12f, 3, true, 0f); return m; }

        public static TableMesh Ship()
        {
            var m = new TableMesh { Grounding = 0f };
            m.Box(V(0, -0.04f, 0), V(0.2f, 0.14f, 0.56f), C(0x6B4326), 1.15f); m.Box(V(0, 0.1f, 0), V(0.16f, 0.015f, 0.5f), C(0xC29A62)); m.Box(V(0, 0.1f, -0.2f), V(0.15f, 0.09f, 0.14f), C(0x8A5A34));
            m.Box(V(0, 0.04f, 0.33f), V(0.05f, 0.06f, 0.2f), C(0x6B4326), 0.4f);
            for (int k = 0; k < 2; k++)
            {
                float z = k == 0 ? 0.12f : -0.08f, h = k == 0 ? 0.56f : 0.44f;
                m.Cone(V(0, 0.1f, z), 0.015f, 0.01f, h, 4, C(0x4A3120));
                m.Quad(V(-0.2f, 0.18f, z + 0.05f), V(-0.14f, 0.1f + h * 0.92f, z + 0.02f), V(0.14f, 0.1f + h * 0.92f, z + 0.02f), V(0.2f, 0.18f, z + 0.05f), C(0xF2E6C8));
            }
            return m;
        }

        public static TableMesh Engine(bool front)
        {
            var m = new TableMesh { Grounding = 0f };
            m.Box(V(0, 0.04f, 0), V(0.14f, 0.04f, 0.4f), C(0x2D2623));
            for (int l = 0; l < 4; l++) m.Box(V(l % 2 == 0 ? -0.075f : 0.075f, 0, l < 2 ? -0.11f : 0.11f), V(0.02f, 0.08f, 0.08f), C(0xA33327));
            if (!front) { m.Box(V(0, 0.08f, 0), V(0.16f, 0.14f, 0.36f), C(0x8A4A2C)); m.Box(V(0, 0.22f, 0), V(0.18f, 0.02f, 0.39f), C(0x4B3A30)); return m; }
            m.Box(V(0, 0.08f, 0.05f), V(0.11f, 0.12f, 0.25f), C(0x3A4650)); m.Box(V(0, 0.08f, -0.13f), V(0.15f, 0.2f, 0.12f), C(0xA33327)); m.Box(V(0, 0.28f, -0.13f), V(0.18f, 0.02f, 0.16f), C(0x2D2623));
            m.Cone(V(0, 0.2f, 0.12f), 0.025f, 0.05f, 0.14f, 7, C(0x2D2623), true); m.Cone(V(0, 0.2f, 0.02f), 0.03f, 0.02f, 0.05f, 7, C(0xE0B868), true);
            m.Box(V(0, 0.02f, 0.22f), V(0.14f, 0.05f, 0.05f), C(0xE0B868), 0.5f);
            return m;
        }

        public static TableMesh Bird()
        {
            var m = new TableMesh { Grounding = 0f };
            var c = C(0x2C2A2E);
            m.Face(V(0, 0, 0.09f), V(0.34f, 0.14f, -0.02f), V(0, 0, -0.07f), c); m.Face(V(0, 0, 0.09f), V(0, 0, -0.07f), V(-0.34f, 0.14f, -0.02f), c);
            return m;
        }

        // ---------------- The emblems, as small pictures for the flags ----------------

        const int Size = 96;

        /// <summary>A people's emblem in its second colour on clear ground, drawn here from the shapes of <see cref="FactionArt"/>.</summary>
        public static Color32[] Emblem(string id)
        {
            var px = new Color32[Size * Size];
            Color32 mark = id == FactionArt.Kin ? new Color32(0x33, 0x22, 0x66, 255) : id == FactionArt.Elder ? new Color32(0xDE, 0xF7, 0xB0, 255) : new Color32(0xFF, 0xF3, 0xD2, 255);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int hit = 0;
                    for (int k = 0; k < 9; k++) if (Inside(id, (x + (k % 3 + 0.5f) / 3f) / Size, 1f - (y + (k / 3 + 0.5f) / 3f) / Size)) hit++;
                    px[y * Size + x] = new Color32(mark.r, mark.g, mark.b, (byte)(hit * 255 / 9));
                }
            return px;
        }

        public static int EmblemSize { get { return Size; } }

        static bool Inside(string id, float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
            switch (id)
            {
                case FactionArt.Compact: // a star under a roof
                {
                    if (y < 0.36f && y > 0.1f) { float line = 0.12f + Mathf.Abs(dx) * 0.62f; if (Mathf.Abs(dx) < 0.36f && Mathf.Abs(y - line - 0.03f) < 0.05f) return true; }
                    float sy = y - 0.58f, sr = Mathf.Sqrt(dx * dx + sy * sy), sa = Mathf.Repeat(Mathf.Atan2(sy, dx) * Mathf.Rad2Deg + 90f, 72f); if (sa > 36f) sa = 72f - sa;
                    float outer = 0.31f, inner = 0.125f, ar = sa * Mathf.Deg2Rad;
                    Vector2 p0 = new Vector2(outer, 0), p1 = new Vector2(inner * Mathf.Cos(36f * Mathf.Deg2Rad), inner * Mathf.Sin(36f * Mathf.Deg2Rad)), q = new Vector2(sr * Mathf.Cos(ar), sr * Mathf.Sin(ar));
                    return (p1.x - p0.x) * (q.y - p0.y) - (p1.y - p0.y) * (q.x - p0.x) > 0f;
                }
                case FactionArt.Saints: // a gear round a spire
                {
                    bool tooth = Mathf.Repeat(a / (Mathf.PI * 2f) * 10f, 1f) < 0.5f;
                    if (r < (tooth ? 0.42f : 0.34f) && r > 0.25f) return true;
                    float h = (y - 0.29f) / 0.4f; return h > 0f && h < 1f && Mathf.Abs(dx) < 0.02f + h * 0.11f;
                }
                case FactionArt.Kin: // the sun over two dunes
                {
                    float sy = y - 0.38f, sr = Mathf.Sqrt(dx * dx + sy * sy), sa = Mathf.Repeat(Mathf.Atan2(sy, dx) * Mathf.Rad2Deg, 45f);
                    bool dune = y > 0.64f + Mathf.Sin(x * 9f + 0.4f) * 0.05f && y < 0.72f + Mathf.Sin(x * 9f + 0.4f) * 0.05f || y > 0.80f + Mathf.Sin(x * 9f + 1.7f) * 0.045f && y < 0.88f + Mathf.Sin(x * 9f + 1.7f) * 0.045f;
                    return sr < 0.15f || sy < 0.14f && sr > 0.2f && sr < 0.31f && (sa < 9f || sa > 36f) || dune && x > 0.1f && x < 0.9f;
                }
                case FactionArt.Dominion: // a winged wheel
                {
                    if (r < 0.22f && r > 0.155f || r < 0.06f) return true;
                    if (r < 0.2f && Mathf.Repeat(a * Mathf.Rad2Deg + 8f, 45f) < 16f) return true;
                    for (int i = 0; i < 3; i++) { float wy = 0.4f + i * 0.1f - (Mathf.Abs(dx) - 0.24f) * 0.25f; if (Mathf.Abs(dx) > 0.24f && Mathf.Abs(dx) < 0.46f - i * 0.06f && Mathf.Abs(y - wy) < 0.032f) return true; }
                    return false;
                }
                case FactionArt.Elder: // an eye under a crooked moon
                {
                    float ey = y - 0.62f, lid = 0.17f * (1f - dx * dx / 0.1444f); float er = Mathf.Sqrt(dx * dx + ey * ey);
                    if (Mathf.Abs(dx) < 0.38f && Mathf.Abs(ey) < lid && !(er < 0.135f && er > 0.06f)) return true;
                    float mx = x - 0.5f, my = y - 0.28f, nx = x - 0.57f, ny = y - 0.22f;
                    return mx * mx + my * my < 0.0361f && nx * nx + ny * ny > 0.0256f;
                }
                case FactionArt.Horseshoe: // open end up, with its nail holes
                {
                    bool nail = Mathf.Abs(r - 0.3f) < 0.022f && Mathf.Abs(Mathf.Repeat(a * Mathf.Rad2Deg + 54f, 48f) - 24f) < 4.5f;
                    return r > 0.2f && r < 0.4f && !nail && !(dy < 0f && Mathf.Abs(dx) < -0.6f * dy);
                }
                case FactionArt.Cactus: // a saguaro with two arms
                    return Stroke(x, y, 0.5f, 0.17f, 0.5f, 0.9f, 0.085f)
                        || Stroke(x, y, 0.5f, 0.66f, 0.25f, 0.66f, 0.06f) || Stroke(x, y, 0.25f, 0.66f, 0.25f, 0.4f, 0.06f)
                        || Stroke(x, y, 0.5f, 0.55f, 0.75f, 0.55f, 0.06f) || Stroke(x, y, 0.75f, 0.55f, 0.75f, 0.28f, 0.06f);
                default: return r < 0.3f && r > 0.2f;
            }
        }

        // Whether a point lies on a round-ended stroke that runs level or upright.
        static bool Stroke(float x, float y, float ax, float ay, float bx, float by, float half)
        {
            float dx = x - Mathf.Clamp(x, Mathf.Min(ax, bx), Mathf.Max(ax, bx)), dy = y - Mathf.Clamp(y, Mathf.Min(ay, by), Mathf.Max(ay, by));
            return dx * dx + dy * dy < half * half;
        }
    }
}
