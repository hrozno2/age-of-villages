using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Barrels, crates, tools, washing and rubbish: what stands between a town's buildings, and the wrecks and camps
    /// along its roads. A thing that leans on a wall has its back to +z; long things run along x. Smooth where a cooper or a potter made them, bevelled where a carpenter did. Muted wood, iron and
    /// cloth only, lower than a soldier's hat, so people and the sides' colours stay the clearest thing in the picture.
    /// </summary>
    public static partial class PlaceholderModels
    {
        static readonly Swatch[] Boards = { Swatch.Plank, Swatch.Weathered, Swatch.Timber, Swatch.Cedar, Swatch.Plank };

        static Swatch Board(int seed, int i) { return Boards[(int)(Noise.Hash(seed, i, 8901) * Boards.Length)]; }

        static float Cr(int seed, int i) { return Noise.Hash(seed, i, 8902); }

        // How round things are: 2 on High (with bevelled edges), 1.5 on Medium, 1 on Low.
        static float clutterRound = 2f;

        static int Round(int sides) { return Mathf.RoundToInt(sides * clutterRound); }

        /// <summary>One thing people left, standing at the origin, its back to +z. Round things are smooth, carpenters'
        /// edges bevelled (on High). <see cref="ClutterLibrary"/> keeps the finished models.</summary>
        internal static void ClutterModel(MeshKit k, Clutter kind, int s, MapLook look, float round)
        {
            clutterRound = round;
            switch (kind)
            {
                case Clutter.Barrel: CBarrel(k, Vector3.zero, s); break;
                case Clutter.BarrelDown: CBarrelDown(k, Vector3.zero, s); break;
                case Clutter.Barrels:
                    CBarrel(k, new Vector3(-0.15f, 0, 0.08f), s);
                    CBarrel(k, new Vector3(0.16f, 0, 0.1f), s + 1);
                    if (Cr(s, 1) < 0.5f) CBarrel(k, new Vector3(0.01f, 0, -0.17f), s + 2);
                    else CBarrelDown(k, new Vector3(0.02f, 0f, -0.18f), s + 2);
                    break;
                case Clutter.Crate: CCrate(k, Vector3.zero, 0.32f, Cr(s, 1) * 60f, s); break;
                case Clutter.Crates:
                    CCrate(k, new Vector3(-0.15f, 0, 0.04f), 0.33f, 6f, s);
                    CCrate(k, new Vector3(0.2f, 0, 0), 0.28f, -14f, s + 1);
                    CCrate(k, new Vector3(-0.1f, 0.28f, 0.05f), 0.26f, 27f, s + 2);
                    break;
                case Clutter.Bottles:
                    OpenBox(k, Vector3.zero, new Vector3(0.36f, 0.16f, 0.26f), Swatch.Plank);
                    for (int i = 0; i < 6; i++)
                    {
                        if (Cr(s, i) < 0.15f) continue;
                        var b = new Vector3(-0.11f + i % 3 * 0.11f, 0.02f, i < 3 ? -0.06f : 0.06f);
                        var glass = Cr(s, i + 9) < 0.6f ? Swatch.Pine : Swatch.Leather;
                        CCyl(k, b, 0.035f, 0.032f, 0.15f, 5, glass, glass);
                        CCyl(k, b + Vector3.up * 0.15f, 0.016f, 0.013f, 0.07f, 4, glass, Swatch.Plank);
                    }
                    break;
                case Clutter.Sacks:
                    for (int i = 0; i < 3 + (s & 1); i++)
                    {
                        var b = new[] { new Vector3(-0.15f, 0.08f, 0.05f), new Vector3(0.15f, 0.08f, 0.02f), new Vector3(0.01f, 0.21f, 0.05f), new Vector3(0.02f, 0.07f, -0.19f) }[i];
                        k.Push(b - Vector3.up * 0.08f, Cr(s, i) * 70f - 35f);
                        if (i == 3) CSack(k, i == 1 ? Swatch.Canvas : Swatch.Duster, s + i); else CSackDown(k, i == 1 ? Swatch.Canvas : Swatch.Duster, s + i);
                        k.Pop();
                    }
                    break;
                case Clutter.Planks:
                    for (int i = 0; i < 5; i++)
                    {
                        k.Push(Matrix4x4.TRS(new Vector3((Cr(s, i) - 0.5f) * 0.2f, i * 0.028f, (Cr(s, i + 5) - 0.5f) * 0.34f), Quaternion.Euler(0, (Cr(s, i + 10) - 0.5f) * (i > 2 ? 100f : 26f), i == 4 ? 4f : 0f), Vector3.one));
                        CBox(k, Vector3.zero, new Vector3(0.62f + Cr(s, i + 15) * 0.36f, 0.026f, 0.085f), Board(s, i));
                        k.Pop();
                    }
                    break;
                case Clutter.ChopBlock:
                    CCyl(k, Vector3.zero, 0.14f, 0.125f, 0.2f, 8, Swatch.Bark, Swatch.Plank);
                    CPole(k, new Vector3(0.02f, 0.21f, 0), new Vector3(0.22f, 0.4f, 0.05f), 0.025f, Swatch.Plank);
                    CBox(k, new Vector3(0.0f, 0.18f, 0), new Vector3(0.11f, 0.06f, 0.025f), Swatch.Iron);
                    for (int i = 0; i < 4; i++) Billet(k, new Vector3(-0.2f + Cr(s, i) * 0.4f, 0.035f, (i < 2 ? -0.22f : 0.2f) + Cr(s, i + 4) * 0.08f), Cr(s, i + 8) * 180f, 0.2f, 0.04f);
                    break;
                case Clutter.Sawhorse:
                    for (int i = -1; i <= 1; i += 2)
                        for (int j = -1; j <= 1; j += 2) CPole(k, new Vector3(i * 0.26f, 0, j * 0.14f), new Vector3(i * 0.2f, 0.32f, 0), 0.035f, Swatch.Weathered);
                    CBox(k, new Vector3(0, 0.3f, 0), new Vector3(0.58f, 0.06f, 0.06f), Swatch.Timber);
                    k.Push(Matrix4x4.TRS(new Vector3(0.05f, 0.37f, 0.02f), Quaternion.Euler(0, 76f, 3f), Vector3.one));
                    CBox(k, Vector3.zero, new Vector3(0.8f, 0.03f, 0.1f), Swatch.Plank);
                    k.Pop();
                    break;
                case Clutter.HitchPost:
                    for (int i = -1; i <= 1; i += 2) CPole(k, new Vector3(i * 0.32f, 0, 0), new Vector3(i * 0.32f + (Cr(s, 1) - 0.5f) * 0.05f, 0.46f, 0), 0.06f, Swatch.TimberDark);
                    CPole(k, new Vector3(-0.42f, 0.4f, 0), new Vector3(0.42f, 0.42f, 0), 0.05f, Swatch.Weathered);
                    if (Cr(s, 2) < 0.5f) { CPole(k, new Vector3(0.12f, 0.42f, -0.03f), new Vector3(0.14f, 0.2f, -0.05f), 0.018f, Swatch.Canvas); CPole(k, new Vector3(0.19f, 0.42f, -0.03f), new Vector3(0.14f, 0.2f, -0.05f), 0.018f, Swatch.Canvas); }
                    break;
                case Clutter.Trough:
                    OpenBox(k, new Vector3(0, 0.05f, 0), new Vector3(0.74f, 0.17f, 0.26f), Swatch.Weathered);
                    CBox(k, new Vector3(0, 0.07f, 0), new Vector3(0.68f, 0.1f, 0.2f), Swatch.Denim, Swatch.Denim);
                    for (int i = -1; i <= 1; i += 2) CBox(k, new Vector3(i * 0.26f, 0, 0), new Vector3(0.06f, 0.08f, 0.3f), Swatch.TimberDark);
                    break;
                case Clutter.Barrow:
                    k.Taper(new Vector3(0, 0.15f, 0), new Vector2(0.26f, 0.2f), new Vector2(0.42f, 0.32f), 0.17f, Swatch.Weathered, Cr(s, 1) < 0.5f ? Swatch.Soil : Swatch.Hay);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        CPole(k, new Vector3(0.34f, 0.1f, i * 0.05f), new Vector3(-0.48f, 0.26f, i * 0.16f), 0.03f, Swatch.TimberDark);
                        CPole(k, new Vector3(-0.17f, 0.2f, i * 0.12f), new Vector3(-0.2f, 0, i * 0.14f), 0.03f, Swatch.TimberDark);
                    }
                    CWheel(k, new Vector3(0.34f, 0.12f, 0), Quaternion.identity, 0.11f);
                    break;
                case Clutter.Wheel:
                    k.Push(Matrix4x4.TRS(new Vector3(0, 0.25f, 0.08f), Quaternion.Euler(16f, 0, 0), Vector3.one));
                    CWheel(k, Vector3.zero, Quaternion.identity, 0.26f);
                    k.Pop();
                    if (Cr(s, 1) < 0.5f) CWheel(k, new Vector3(0.12f, 0.03f, -0.22f), Quaternion.Euler(90f, 0, 0), 0.22f);
                    break;
                case Clutter.Hay:
                    CBlob(k, new Vector3(0, 0.03f, 0.04f), new Vector3(0.3f, 0.3f, 0.26f), 8, 4, Swatch.Hay, 0.2f, s);
                    CBlob(k, new Vector3(0.2f, 0, -0.12f), new Vector3(0.18f, 0.09f, 0.15f), 6, 3, Swatch.Hay, 0.3f, s + 2);
                    CPole(k, new Vector3(-0.12f, 0.02f, -0.24f), new Vector3(-0.07f, 0.62f, 0.03f), 0.025f, Swatch.Weathered);
                    break;
                case Clutter.Ore:
                    Heap(k, s, 0.3f, 0.17f, Swatch.RockDark, 7, Swatch.Rock, Swatch.GoldFleck);
                    break;
                case Clutter.Coal:
                    Heap(k, s, 0.28f, 0.16f, Swatch.FeltBlack, 6, Swatch.Window, Swatch.Iron);
                    CPole(k, new Vector3(0.16f, 0.06f, -0.2f), new Vector3(0.02f, 0.5f, 0.02f), 0.025f, Swatch.Plank);
                    break;
                case Clutter.Anvil:
                    CCyl(k, Vector3.zero, 0.15f, 0.14f, 0.2f, 8, Swatch.Bark, Swatch.Plank);
                    k.Taper(new Vector3(0, 0.2f, 0), new Vector2(0.16f, 0.12f), new Vector2(0.1f, 0.08f), 0.07f, Swatch.Iron, Swatch.Iron);
                    CBox(k, new Vector3(0, 0.27f, 0), new Vector3(0.26f, 0.07f, 0.1f), Swatch.Iron, Swatch.Stone);
                    CPole(k, new Vector3(0.12f, 0.31f, 0), new Vector3(0.24f, 0.32f, 0), 0.05f, Swatch.Iron);
                    CPole(k, new Vector3(-0.22f, 0, -0.1f), new Vector3(-0.13f, 0.3f, -0.02f), 0.025f, Swatch.Plank);
                    break;
                case Clutter.Scrap:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = Cr(s, i) * 6.28f, d = Cr(s, i + 6) * 0.2f;
                        k.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * d, 0.02f + i * 0.02f, Mathf.Sin(a) * d), Quaternion.Euler(Cr(s, i + 12) * 40f - 20f, a * 90f, Cr(s, i + 18) * 40f - 20f), Vector3.one));
                        if (i % 3 == 0) CBox(k, Vector3.zero, new Vector3(0.34f, 0.015f, 0.2f), Swatch.Iron);
                        else CPole(k, new Vector3(-0.22f, 0, 0), new Vector3(0.22f, 0, 0), 0.035f, i % 3 == 1 ? Swatch.Iron : Swatch.Copper);
                        k.Pop();
                    }
                    break;
                case Clutter.Spool:
                    k.Push(Matrix4x4.TRS(new Vector3(-0.11f, 0.2f, 0), Quaternion.Euler(0, 0, -90f), Vector3.one));
                    CCyl(k, Vector3.zero, 0.2f, 0.2f, 0.03f, 10, Swatch.Plank, Swatch.Weathered);
                    CCyl(k, new Vector3(0, 0.03f, 0), 0.13f, 0.13f, 0.17f, 8, Swatch.Copper, Swatch.Copper, false);
                    CCyl(k, new Vector3(0, 0.2f, 0), 0.2f, 0.2f, 0.03f, 10, Swatch.Plank, Swatch.Weathered);
                    k.Pop();
                    break;
                case Clutter.Basket:
                    for (int i = 0; i < 2; i++)
                    {
                        var c = new Vector3(i == 0 ? -0.1f : 0.13f, 0, i == 0 ? 0.04f : -0.06f);
                        CCyl(k, c, 0.09f, 0.125f, 0.14f, 8, i == 0 ? Swatch.Hay : Swatch.Duster, Swatch.Leather);
                        CBlob(k, c + Vector3.up * 0.13f, new Vector3(0.1f, 0.055f, 0.1f), 6, 3, i == 0 ? Swatch.Crop : Swatch.Copper, 0.25f, s + i);
                    }
                    break;
                case Clutter.MilkCans:
                    for (int i = 0; i < 2; i++)
                    {
                        var c = new Vector3(i == 0 ? -0.09f : 0.11f, 0, i * -0.07f);
                        CCyl(k, c, 0.085f, 0.085f, 0.2f, 7, Swatch.Stone, Swatch.Stone, false);
                        CCyl(k, c + Vector3.up * 0.2f, 0.085f, 0.05f, 0.06f, 7, Swatch.Stone, Swatch.Stone, false);
                        CCyl(k, c + Vector3.up * 0.26f, 0.06f, 0.06f, 0.04f, 7, Swatch.Iron, Swatch.Stone);
                    }
                    break;
                case Clutter.Bucket:
                    CCyl(k, Vector3.zero, 0.075f, 0.1f, 0.15f, 7, Swatch.Weathered, Swatch.Denim);
                    CCyl(k, new Vector3(0, 0.09f, 0), 0.094f, 0.099f, 0.025f, 7, Swatch.Iron, Swatch.Iron, false);
                    break;
                case Clutter.Bench:
                    CBox(k, new Vector3(0, 0.18f, 0), new Vector3(0.7f, 0.035f, 0.2f), Swatch.Weathered);
                    for (int i = -1; i <= 1; i += 2) CBox(k, new Vector3(i * 0.26f, 0, 0), new Vector3(0.05f, 0.18f, 0.18f), Swatch.TimberDark);
                    if (Cr(s, 1) < 0.6f) CCyl(k, new Vector3(0.16f, 0.215f, 0), 0.04f, 0.035f, 0.08f, 6, Swatch.Iron, Swatch.Window);
                    break;
                case Clutter.Coffin:
                    // Pine boxes put out to dry, one stood against the wall.
                    CoffinBox(k, Matrix4x4.TRS(new Vector3(0.1f, 0.01f, -0.1f), Quaternion.Euler(0, 78f, 0), Vector3.one), Swatch.Plank);
                    CoffinBox(k, Matrix4x4.TRS(new Vector3(-0.22f, 0.36f, 0.16f), Quaternion.Euler(-76f, 8f, 0), Vector3.one), Swatch.Weathered);
                    break;
                case Clutter.Notice:
                    for (int i = -1; i <= 1; i += 2) CPole(k, new Vector3(i * 0.22f, 0, 0), new Vector3(i * 0.22f, 0.72f, 0), 0.05f, Swatch.TimberDark);
                    CBox(k, new Vector3(0, 0.34f, -0.02f), new Vector3(0.52f, 0.34f, 0.035f), Swatch.Weathered);
                    for (int i = 0; i < 4; i++) CBox(k, new Vector3(-0.17f + i * 0.115f, 0.39f + Cr(s, i) * 0.07f, -0.042f), new Vector3(0.085f, 0.14f, 0.01f), i == 2 ? Swatch.Duster : Swatch.Paint);
                    break;
                case Clutter.Target:
                    CPole(k, new Vector3(-0.2f, 0, -0.1f), new Vector3(0, 0.66f, 0.05f), 0.035f, Swatch.TimberDark);
                    CPole(k, new Vector3(0.2f, 0, -0.1f), new Vector3(0, 0.66f, 0.05f), 0.035f, Swatch.TimberDark);
                    CPole(k, new Vector3(0, 0, 0.22f), new Vector3(0, 0.62f, 0.05f), 0.035f, Swatch.TimberDark);
                    k.Push(Matrix4x4.TRS(new Vector3(0, 0.36f, -0.06f), Quaternion.Euler(-78f, 0, 0), Vector3.one));
                    CCyl(k, Vector3.zero, 0.21f, 0.21f, 0.05f, 10, Swatch.Hay, Swatch.Canvas);
                    CCyl(k, new Vector3(0, 0.05f, 0), 0.12f, 0.12f, 0.006f, 8, Swatch.Leather, Swatch.Leather);
                    CCyl(k, new Vector3(0, 0.056f, 0), 0.05f, 0.05f, 0.006f, 6, Swatch.Canvas, Swatch.Canvas);
                    k.Pop();
                    break;
                case Clutter.Stump:
                    CCyl(k, new Vector3(0, -0.02f, 0), 0.17f, 0.11f, 0.17f, 7, Swatch.Bark, Swatch.Plank, true, s % 50);
                    for (int i = 0; i < 3; i++) { float a = i * 2.1f + Cr(s, i); CPole(k, new Vector3(Mathf.Cos(a) * 0.09f, 0.06f, Mathf.Sin(a) * 0.09f), new Vector3(Mathf.Cos(a) * 0.25f, -0.01f, Mathf.Sin(a) * 0.25f), 0.05f, Swatch.Bark); }
                    break;
                case Clutter.Graves:
                    GraveCross(k, new Vector3(-0.14f, 0, -0.12f), 4f, 0.72f, s);
                    if (Cr(s, 1) < 0.6f) GraveCross(k, new Vector3(0.2f, 0, -0.06f), -8f, 0.62f, s + 1);
                    break;

                case Clutter.Lumber:
                    // Sawn boards stacked to dry, a batten between the courses, one slid off.
                    for (int i = -1; i <= 1; i += 2) CBox(k, new Vector3(i * 0.45f, 0, 0), new Vector3(0.07f, 0.06f, 0.44f), Swatch.TimberDark);
                    int rows = 3 + (s & 1);
                    for (int r = 0; r < rows; r++)
                        for (int i = 0; i < 4; i++)
                            CBox(k, new Vector3((Cr(s, r * 4 + i) - 0.5f) * 0.14f, 0.06f + r * 0.065f, -0.165f + i * 0.11f), new Vector3(1.28f + Cr(s, r * 4 + i + 20) * 0.2f, 0.05f, 0.098f), Board(s, r * 4 + i));
                    k.Push(Matrix4x4.TRS(new Vector3(0.1f, 0.1f, -0.28f), Quaternion.Euler(38f, 5f, 2f), Vector3.one));
                    CBox(k, Vector3.zero, new Vector3(1.2f, 0.026f, 0.1f), Swatch.Plank);
                    k.Pop();
                    break;
                case Clutter.Logs:
                    for (int i = 0; i < 6; i++)
                    {
                        int row = i < 3 ? 0 : i < 5 ? 1 : 2;
                        float z = row == 0 ? -0.2f + i * 0.2f : row == 1 ? -0.1f + (i - 3) * 0.2f : 0f;
                        CLog(k, new Vector3((Cr(s, i) - 0.5f) * 0.18f, 0.1f + row * 0.17f, z), 1.24f + Cr(s, i + 6) * 0.26f, 0.095f, (Cr(s, i + 12) - 0.5f) * 5f);
                    }
                    CPole(k, new Vector3(-0.35f, 0, -0.34f), new Vector3(-0.35f, 0.3f, -0.31f), 0.045f, Swatch.TimberDark);
                    CPole(k, new Vector3(0.38f, 0, -0.34f), new Vector3(0.38f, 0.27f, -0.31f), 0.045f, Swatch.TimberDark);
                    break;
                case Clutter.Firewood:
                    for (int i = -1; i <= 1; i += 2) CPole(k, new Vector3(i * 0.56f, 0, 0), new Vector3(i * 0.58f, 0.44f, 0), 0.045f, Swatch.TimberDark);
                    CBox(k, new Vector3(0, 0, 0.02f), new Vector3(1.06f, 0.3f, 0.2f), Swatch.Bark, Swatch.Bark);
                    for (int r = 0; r < 4; r++)
                        for (int i = 0; i < 9; i++)
                        {
                            if (r == 3 && Cr(s, i) < 0.4f) continue;
                            // Split rounds, their cut ends to the street.
                            float x = -0.5f + i * 0.12f + (r & 1) * 0.06f, y = 0.05f + r * 0.093f, front = -0.14f - Cr(s, r * 9 + i + 30) * 0.04f;
                            k.Push(Matrix4x4.TRS(new Vector3(x, y, front + 0.25f), Quaternion.Euler(-90f, 0, 0), Vector3.one));
                            k.Cylinder(Vector3.zero, 0.052f, 0.048f + 0.008f * Cr(s, r * 9 + i), 0.25f, Round(5), Swatch.Bark, Cr(s, r * 9 + i) < 0.3f ? Swatch.Cedar : Swatch.Plank, true, i * 40f);
                            k.Pop();
                        }
                    break;
                case Clutter.Cart: CCart(k, s); break;
                case Clutter.Fence:
                    FenceRun(k, new Vector3(-0.92f, 0, 0), new Vector3(0.92f, 0, (Cr(s, 1) - 0.5f) * 0.2f), s);
                    break;
                case Clutter.WashLine:
                    var l = new Vector3(-0.82f, 0.82f, 0); var e = new Vector3(0.82f, 0.8f, 0);
                    CPole(k, new Vector3(-0.8f, 0, 0), l, 0.05f, Swatch.TimberDark);
                    CPole(k, new Vector3(0.8f, 0, 0), e, 0.05f, Swatch.TimberDark);
                    CPole(k, new Vector3(-0.82f, 0.74f, -0.12f), new Vector3(-0.82f, 0.74f, 0.12f), 0.035f, Swatch.TimberDark);
                    CPole(k, new Vector3(0.82f, 0.72f, -0.12f), new Vector3(0.82f, 0.72f, 0.12f), 0.035f, Swatch.TimberDark);
                    Wire(k, l, e, 0.1f);
                    float from = -0.66f;
                    for (int i = 0; i < 4; i++)
                    {
                        float wide = 0.2f + Cr(s, i) * 0.14f, tall = 0.24f + Cr(s, i + 4) * 0.2f, u = (from + wide * 0.5f + 0.82f) / 1.64f, top = 0.81f - 0.4f * u * (1f - u) - 0.005f;
                        var cloth = i == 0 ? Swatch.Canvas : i == 1 ? Swatch.Paint : i == 2 ? (Cr(s, 9) < 0.5f ? Swatch.Denim : Swatch.Duster) : Swatch.Shirt;
                        float blow = 0.03f + Cr(s, i + 12) * 0.08f;
                        CCloth(k, new Vector3(from, top - tall, blow), new Vector3(from, top, 0), new Vector3(from + wide, top, 0), new Vector3(from + wide, top - tall * 0.95f, blow * 0.4f), cloth, 0.04f, s);
                        from += wide + 0.06f;
                    }
                    k.Push(new Vector3(0.45f, 0, -0.22f), 20f);
                    CCyl(k, Vector3.zero, 0.1f, 0.14f, 0.13f, 8, Swatch.Hay, Swatch.Canvas);
                    k.Pop();
                    break;

                case Clutter.TiedHorse:
                    // A saddled horse standing along the rail it is tied to.
                    for (int i = -1; i <= 1; i += 2) CPole(k, new Vector3(i * 0.5f, 0, 0.2f), new Vector3(i * 0.5f, 0.46f, 0.2f), 0.06f, Swatch.TimberDark);
                    CPole(k, new Vector3(-0.62f, 0.41f, 0.2f), new Vector3(0.62f, 0.42f, 0.2f), 0.05f, Swatch.Weathered);
                    k.Push(new Vector3(-0.06f, 0, -0.1f), 84f, 0.92f);
                    HorseShape(k, Cr(s, 1) < 0.5f ? Swatch.Duster : Swatch.Leather, true);
                    k.Pop();
                    CPole(k, new Vector3(0.36f, 0.55f, -0.06f), new Vector3(0.3f, 0.42f, 0.2f), 0.014f, Swatch.Canvas);
                    break;

                case Clutter.Weeds: CWeeds(k, s, look); break;
                case Clutter.Pebbles:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = Cr(s, i) * 6.28f, d = 0.04f + Cr(s, i + 4) * 0.2f, r = 0.025f + Cr(s, i + 8) * 0.035f;
                        k.Push(new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), a * 80f);
                        k.Blob(Vector3.zero, new Vector3(r * 1.2f, r * 0.8f, r * 0.9f), clutterRound > 1f ? 7 : 5, 3, Stone(look, Cr(s, i + 12)), 0.12f, s + i);
                        k.Pop();
                    }
                    break;

                case Clutter.BrokenWagon: BrokenWagon(k, Vector3.zero, 0f, s); break;
                case Clutter.Skeleton:
                    Skeleton(k, Vector3.zero, 0f, 1.15f, s);
                    Bones(k, new Vector3(-0.5f, 0, 0.3f), 40f, 1.2f, s + 1);
                    break;
                case Clutter.Signpost:
                    k.Push(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(4f, 0, 9f + Cr(s, 1) * 8f), Vector3.one));
                    CPole(k, new Vector3(0, -0.1f, 0), new Vector3(0, 1.02f, 0), 0.08f, Swatch.Weathered);
                    for (int i = 0; i < 2; i++)
                    {
                        k.Push(Matrix4x4.TRS(new Vector3(0, 0.84f - i * 0.22f, -0.05f), Quaternion.Euler(0, i * 24f - 6f, i == 0 ? -5f : 15f), Vector3.one));
                        float d = i == 0 ? 1f : -1f;
                        CBox(k, new Vector3(d * 0.16f, 0, 0), new Vector3(0.52f, 0.15f, 0.035f), i == 0 ? Swatch.Plank : Swatch.Weathered);
                        CBox(k, new Vector3(d * 0.16f, 0.05f, -0.02f), new Vector3(0.36f, 0.025f, 0.01f), Swatch.TimberDark);
                        k.Pop();
                    }
                    k.Pop();
                    for (int i = 0; i < 3; i++) Rock(k, new Vector3(Mathf.Cos(i * 2.1f) * 0.15f, 0, Mathf.Sin(i * 2.1f) * 0.15f), i * 80f, 0.45f, s + i);
                    CWeeds(k, s, look);
                    break;
                case Clutter.ColdFire: Campfire(k, Vector3.zero, 0f, s); Billet(k, new Vector3(-0.5f, 0.05f, -0.4f), 20f, 0.5f, 0.06f); break;
                case Clutter.OldFence:
                    FenceRun(k, new Vector3(-1.6f, 0, 0), new Vector3(0.2f, 0, 0.12f), s);
                    CPole(k, new Vector3(0.5f, 0.02f, 0.2f), new Vector3(1.5f, 0.03f, -0.05f), 0.04f, Swatch.Weathered);
                    CPole(k, new Vector3(0.95f, 0, 0.2f), new Vector3(1.22f, 0.4f, 0.26f), 0.06f, Swatch.TimberDark);
                    k.Push(new Vector3(-0.5f, 0, -0.15f), 0f, 1.4f); CWeeds(k, s + 1, look); k.Pop();
                    break;
                case Clutter.Grave:
                    GraveCross(k, Vector3.zero, 0f, 1.1f, s);
                    if (Cr(s, 2) < 0.6f) GraveCross(k, new Vector3(0.62f, 0, 0.1f), 6f, 0.9f, s + 1);
                    // A hat somebody hung there.
                    CCyl(k, new Vector3(0, 0.67f, 0), 0.13f, 0.14f, 0.02f, 8, Swatch.Felt, Swatch.Felt);
                    CCyl(k, new Vector3(0, 0.69f, 0), 0.075f, 0.065f, 0.08f, 7, Swatch.Felt, Swatch.Felt);
                    break;
                case Clutter.Strewn:
                    CCrate(k, new Vector3(-0.4f, 0, 0.2f), 0.32f, 20f, s);
                    k.Push(Matrix4x4.TRS(new Vector3(0.1f, 0.12f, -0.1f), Quaternion.Euler(0, 50f, 80f), Vector3.one));
                    OpenBox(k, new Vector3(0, -0.12f, 0), new Vector3(0.32f, 0.26f, 0.3f), Swatch.Plank);
                    k.Pop();
                    CBarrelDown(k, new Vector3(0.6f, 0, 0.3f), s + 1);
                    CBlob(k, new Vector3(0.42f, 0.06f, -0.35f), new Vector3(0.18f, 0.08f, 0.12f), 6, 3, Swatch.Canvas, 0.12f, s);
                    k.Push(new Vector3(-0.1f, 0.012f, 0.55f), 35f);
                    CBox(k, Vector3.zero, new Vector3(0.5f, 0.012f, 0.34f), Swatch.Duster);
                    k.Pop();
                    for (int i = 0; i < 3; i++) CPole(k, new Vector3(-0.8f + i * 0.5f, 0.02f, -0.4f - Cr(s, i) * 0.2f), new Vector3(-0.5f + i * 0.5f, 0.02f, -0.5f + Cr(s, i + 3) * 0.3f), 0.04f, Swatch.Weathered);
                    break;
                case Clutter.TornTent:
                    CPole(k, new Vector3(-0.6f, 0, 0), new Vector3(-0.56f, 0.72f, 0), 0.05f, Swatch.TimberDark);
                    CPole(k, new Vector3(0.62f, 0, 0), new Vector3(0.72f, 0.34f, 0.1f), 0.05f, Swatch.TimberDark);
                    CPole(k, new Vector3(-0.56f, 0.7f, 0), new Vector3(0.7f, 0.33f, 0.1f), 0.035f, Swatch.TimberDark);
                    CCloth(k, new Vector3(-0.64f, 0.01f, -0.46f), new Vector3(-0.56f, 0.7f, 0), new Vector3(0.1f, 0.5f, 0.05f), new Vector3(0.16f, 0.01f, -0.44f), Swatch.Canvas, 0.04f, s);
                    CCloth(k, new Vector3(0.66f, 0.01f, 0.5f), new Vector3(0.7f, 0.33f, 0.1f), new Vector3(-0.56f, 0.7f, 0), new Vector3(-0.66f, 0.01f, 0.46f), Swatch.Duster, 0.04f, s);
                    CCloth(k, new Vector3(0.2f, 0.012f, -0.7f), new Vector3(0.24f, 0.02f, -0.25f), new Vector3(0.78f, 0.05f, -0.3f), new Vector3(0.66f, 0.012f, -0.66f), Swatch.Canvas, 0.04f, s);
                    Skull(k, new Vector3(-0.95f, 0, -0.4f), 150f, 1f);
                    CBarrel(k, new Vector3(1.0f, 0, -0.1f), s);
                    break;
                case Clutter.LostWheel:
                    CWheel(k, new Vector3(0, 0.05f, 0), Quaternion.Euler(80f, 10f, 0), 0.34f);
                    CPole(k, new Vector3(0.35f, 0.02f, 0.3f), new Vector3(0.8f, 0.05f, -0.2f), 0.05f, Swatch.Weathered);
                    k.Push(new Vector3(-0.25f, 0, 0.2f), 0f, 1.3f); CWeeds(k, s, look); k.Pop();
                    break;
            }
            k.Smooth(44f, kind == Clutter.Weeds ? 0.75f : 0f);
        }

        static Swatch Stone(MapLook look, float pick)
        {
            if (look.Biome == MapBiome.Snow) return pick < 0.5f ? Swatch.IceStone : Swatch.Snow;
            if (look.Biome == MapBiome.Ash) return pick < 0.6f ? Swatch.Window : Swatch.RockDark;
            return pick < 0.45f ? Swatch.Rock : pick < 0.8f ? Swatch.RockDark : Swatch.Mesa;
        }

        // A staved barrel: belly, two iron hoops, a sunk lid.
        static void CBarrel(MeshKit k, Vector3 at, int seed)
        {
            var wood = Noise.Hash(seed, 3, 8903) < 0.6f ? Swatch.Timber : Swatch.Leather;
            Lathe(k, at, barrelShape, 10, wood);
            CCyl(k, at + Vector3.up * 0.34f, 0.117f, 0.117f, 0.012f, 10, Swatch.Weathered, Swatch.Weathered);
            for (int i = 0; i < 4; i++)
            {
                float y = i == 0 ? 0.035f : i == 1 ? 0.115f : i == 2 ? 0.245f : 0.325f, r = i == 0 || i == 3 ? 0.134f : 0.1505f;
                CCyl(k, at + Vector3.up * y, r, r, 0.026f, 10, Swatch.Iron, Swatch.Iron, false);
            }
        }

        // Radius and height from the foot up.
        static readonly Vector2[] barrelShape = { new Vector2(0f, 0.015f), new Vector2(0.104f, 0.015f), new Vector2(0.106f, 0f), new Vector2(0.118f, 0f), new Vector2(0.137f, 0.07f), new Vector2(0.148f, 0.14f), new Vector2(0.15f, 0.19f), new Vector2(0.148f, 0.24f), new Vector2(0.137f, 0.31f), new Vector2(0.12f, 0.38f), new Vector2(0.106f, 0.38f), new Vector2(0.106f, 0.34f) };
        static readonly Vector2[] sackShape = { new Vector2(0.08f, 0f), new Vector2(0.125f, 0.025f), new Vector2(0.14f, 0.1f), new Vector2(0.13f, 0.18f), new Vector2(0.09f, 0.235f), new Vector2(0.035f, 0.262f), new Vector2(0.03f, 0.28f), new Vector2(0.06f, 0.32f), new Vector2(0.03f, 0.31f), new Vector2(0f, 0.29f) };

        // A shape turned on a wheel.
        static void Lathe(MeshKit k, Vector3 at, Vector2[] shape, int sides, Swatch s, float flat = 1f, float lump = 0f, int seed = 0)
        {
            sides = Round(sides);
            for (int r = 0; r + 1 < shape.Length; r++)
                for (int i = 0; i < sides; i++)
                    k.Quad(Turned(at, shape[r], i, r, sides, flat, lump, seed), Turned(at, shape[r + 1], i, r + 1, sides, flat, lump, seed),
                        Turned(at, shape[r + 1], i + 1, r + 1, sides, flat, lump, seed), Turned(at, shape[r], i + 1, r, sides, flat, lump, seed),
                        s, (float)r / (shape.Length - 1), (float)(r + 1) / (shape.Length - 1));
        }

        static Vector3 Turned(Vector3 at, Vector2 p, int i, int r, int sides, float flat, float lump, int seed)
        {
            float a = Mathf.PI * 2f * i / sides, b = 1f + lump * (Mathf.Sin(a * 3f + seed + r * 0.7f) + 0.6f * Mathf.Sin(a * 5f + seed * 2.1f));
            return at + new Vector3(Mathf.Cos(a) * p.x * b, p.y, Mathf.Sin(a) * p.x * b * flat);
        }

        // A filled sack tied at the neck, standing; or slumped on its side.
        static void CSack(MeshKit k, Swatch cloth, int seed)
        {
            Lathe(k, Vector3.zero, sackShape, 9, cloth, 0.86f, 0.035f, seed);
            CCyl(k, new Vector3(0, 0.262f, 0), 0.036f, 0.036f, 0.016f, 6, Swatch.Leather, Swatch.Leather, false);
        }

        static void CSackDown(MeshKit k, Swatch cloth, int seed)
        {
            k.Push(Matrix4x4.TRS(new Vector3(-0.14f, 0.085f, 0), Quaternion.Euler(0, 0, -86f), new Vector3(0.68f, 1f, 1.05f)));
            CSack(k, cloth, seed);
            k.Pop();
        }

        // A box whose edges a plane has taken off, so they catch the light (High; a plain box below).
        static void CBox(MeshKit k, Vector3 at, Vector3 size, Swatch s) { CBox(k, at, size, s, s); }

        static void CBox(MeshKit k, Vector3 at, Vector3 size, Swatch side, Swatch top)
        {
            float b = Mathf.Min(0.012f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.22f);
            if (clutterRound < 2f || b < 0.004f) { k.Block(at, size, side, top); return; }
            float x = size.x * 0.5f, z = size.z * 0.5f, h = size.y;
            for (int i = 0; i < 4; i++)
            {
                // Each side in turn, seen from outside: the face, the bevel up its right edge, over its top, and the corner.
                k.Push(at, i * 90f);
                float w = i % 2 == 0 ? x : z, d = i % 2 == 0 ? z : x;
                k.Quad(new Vector3(-w + b, 0, -d), new Vector3(-w + b, h - b, -d), new Vector3(w - b, h - b, -d), new Vector3(w - b, 0, -d), side);
                k.Quad(new Vector3(w - b, 0, -d), new Vector3(w - b, h - b, -d), new Vector3(w, h - b, -d + b), new Vector3(w, 0, -d + b), side, 0.8f, 1f);
                k.Quad(new Vector3(-w + b, h - b, -d), new Vector3(-w + b, h, -d + b), new Vector3(w - b, h, -d + b), new Vector3(w - b, h - b, -d), side, 0.85f, 1f);
                k.Tri(new Vector3(w - b, h - b, -d), new Vector3(w - b, h, -d + b), new Vector3(w, h - b, -d + b), side, 0.85f, 1f);
                k.Pop();
            }
            k.Quad(at + new Vector3(-x + b, h, -z + b), at + new Vector3(-x + b, h, z - b), at + new Vector3(x - b, h, z - b), at + new Vector3(x - b, h, -z + b), top);
        }

        // A round pole from a to b.
        static void CPole(MeshKit k, Vector3 a, Vector3 b, float thick, Swatch s)
        {
            if (clutterRound < 1.5f) { k.Beam(a, b, thick, s); return; }
            var d = b - a;
            k.Push(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d), Vector3.one));
            k.Cylinder(Vector3.zero, thick * 0.56f, thick * 0.5f, d.magnitude, thick < 0.03f ? 5 : 8, s, s);
            k.Pop();
        }

        static void CCyl(MeshKit k, Vector3 at, float r0, float r1, float h, int sides, Swatch side, Swatch cap, bool capTop = true, float yaw = 0f)
        {
            k.Cylinder(at, r0, r1, h, Round(sides), side, cap, capTop, yaw);
        }

        static void CBlob(MeshKit k, Vector3 at, Vector3 radii, int sides, int rings, Swatch s, float jitter = 0f, int seed = 0)
        {
            k.Blob(at, radii, Round(sides), Round(rings), s, jitter / clutterRound, seed);
        }

        // A cart wheel in the xy plane: iron tyre, wooden felloe, ten spokes, a turned hub.
        static void CWheel(MeshKit k, Vector3 hub, Quaternion rot, float r)
        {
            if (clutterRound < 1.5f) { Wheel(k, hub, rot, r); return; }
            k.Push(Matrix4x4.TRS(hub, rot, Vector3.one));
            int n = 24;
            float t = r * 0.085f, inner = r * 0.82f;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * 2f * i / n, a1 = Mathf.PI * 2f * (i + 1) / n;
                Vector3 c0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0), c1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0), z = new Vector3(0, 0, t);
                k.Quad(c0 * r - z, c1 * r - z, c1 * r + z, c0 * r + z, Swatch.Iron, 0.2f, 0.8f);
                k.Quad(c0 * inner + z, c1 * inner + z, c1 * inner - z, c0 * inner - z, Swatch.Weathered, 0.2f, 0.8f);
                k.Quad(c0 * inner - z, c1 * inner - z, c1 * r - z, c0 * r - z, Swatch.Weathered, 0.1f, 0.9f);
                k.Quad(c0 * r + z, c1 * r + z, c1 * inner + z, c0 * inner + z, Swatch.Weathered, 0.1f, 0.9f);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * 2f * i / 10f;
                var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                CPole(k, d * (r * 0.12f), d * (r * 0.85f), r * 0.09f, Swatch.Weathered);
            }
            k.Push(Matrix4x4.TRS(new Vector3(0, 0, r * 0.24f), Quaternion.Euler(-90f, 0, 0), Vector3.one * r));
            Lathe(k, Vector3.zero, hubShape, 6, Swatch.TimberDark);
            k.Pop();
            k.Pop();
        }

        static readonly Vector2[] hubShape = { new Vector2(0f, 0f), new Vector2(0.09f, 0f), new Vector2(0.1f, 0.06f), new Vector2(0.16f, 0.14f), new Vector2(0.16f, 0.34f), new Vector2(0.1f, 0.42f), new Vector2(0.09f, 0.48f), new Vector2(0f, 0.48f) };

        // A cloth between four corners (low left, high left, high right, low right) that sags and folds.
        static void CCloth(MeshKit k, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Swatch s, float fold, int seed)
        {
            int n = clutterRound < 1.5f ? 1 : 5;
            var way = Vector3.Cross(b - a, d - a).normalized;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    k.Quad(Hung(a, b, c, d, way, x, y, n, fold, seed), Hung(a, b, c, d, way, x, y + 1, n, fold, seed), Hung(a, b, c, d, way, x + 1, y + 1, n, fold, seed), Hung(a, b, c, d, way, x + 1, y, n, fold, seed),
                        s, (float)y / n, (float)(y + 1) / n, true);
        }

        static Vector3 Hung(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 way, int x, int y, int n, float fold, int seed)
        {
            float u = (float)x / n, v = (float)y / n;
            var p = Vector3.Lerp(Vector3.Lerp(a, b, v), Vector3.Lerp(d, c, v), u);
            if (n == 1) return p;
            // Folds deepen away from the line it hangs by; a belly in the middle.
            return p + way * (fold * ((1f - v) * Mathf.Sin(u * 11f + seed) * 0.7f + 4f * v * (1f - v) * 4f * u * (1f - u) * -0.8f));
        }

        static void CBarrelDown(MeshKit k, Vector3 at, int seed)
        {
            k.Push(Matrix4x4.TRS(at + new Vector3(-0.1f, 0.14f, 0), Quaternion.Euler(0, Cr(seed, 4) * 60f, -90f), Vector3.one));
            CBarrel(k, Vector3.zero, seed);
            k.Pop();
        }

        // A nailed crate: boards, with darker battens round its top and corners.
        static void CCrate(MeshKit k, Vector3 at, float size, float yaw, int seed)
        {
            k.Push(at, yaw);
            float h = size * 0.86f, c = size * 0.5f - 0.012f;
            CBox(k, Vector3.zero, new Vector3(size, h, size), Cr(seed, 6) < 0.5f ? Swatch.Plank : Swatch.Weathered, Swatch.Plank);
            for (int i = 0; i < 4; i++)
                CBox(k, new Vector3(i % 2 == 0 ? -c : c, 0, i < 2 ? -c : c), new Vector3(0.05f, h + 0.012f, 0.05f), Swatch.Timber);
            for (int i = -1; i <= 1; i += 2) CBox(k, new Vector3(0, h - 0.045f, i * c), new Vector3(size, 0.055f, 0.05f), Swatch.Timber);
            k.Pop();
        }

        static void OpenBox(MeshKit k, Vector3 at, Vector3 size, Swatch s)
        {
            const float t = 0.025f;
            CBox(k, at, new Vector3(size.x, t, size.z), s);
            for (int i = -1; i <= 1; i += 2)
            {
                CBox(k, at + new Vector3(0, 0, i * (size.z - t) * 0.5f), new Vector3(size.x, size.y, t), s);
                CBox(k, at + new Vector3(i * (size.x - t) * 0.5f, 0, 0), new Vector3(t, size.y, size.z), s);
            }
        }

        static void CLog(MeshKit k, Vector3 centre, float length, float r, float yaw)
        {
            k.Push(Matrix4x4.TRS(centre, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, -90f), Vector3.one));
            CCyl(k, new Vector3(0, -length * 0.5f, 0), r, r * 0.92f, length, 7, Swatch.Bark, Swatch.Plank);
            k.Pop();
            // The other sawn end.
            k.Push(Matrix4x4.TRS(centre, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, 90f), Vector3.one));
            CCyl(k, new Vector3(0, length * 0.5f - 0.01f, 0), r * 0.96f, r * 0.96f, 0.012f, 7, Swatch.Bark, Swatch.Plank);
            k.Pop();
        }

        static void Billet(MeshKit k, Vector3 centre, float yaw, float length, float thick)
        {
            k.Push(centre - Vector3.up * thick, yaw);
            CBox(k, Vector3.zero, new Vector3(length, thick * 1.6f, thick * 1.8f), Swatch.Bark, Swatch.Plank);
            k.Pop();
        }

        static void Heap(MeshKit k, int seed, float r, float high, Swatch heap, int lumps, Swatch lump, Swatch fleck)
        {
            CBlob(k, new Vector3(0, 0, 0.03f), new Vector3(r, high, r * 0.85f), 8, 4, heap, 0.18f, seed);
            for (int i = 0; i < lumps; i++)
            {
                float a = i * 6.28f / lumps + Cr(seed, i), d = r * (0.35f + 0.75f * Cr(seed, i + 7)), up = high * Mathf.Max(0f, 1f - d * d / (r * r)) * 0.85f, w = 0.05f + Cr(seed, i + 14) * 0.045f;
                k.Push(Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * d, up, Mathf.Sin(a) * d), Quaternion.Euler(Cr(seed, i) * 50f, a * 60f, 20f), Vector3.one));
                k.Taper(new Vector3(0, -w * 0.4f, 0), new Vector2(w * 1.6f, w * 1.3f), new Vector2(w, w * 0.7f), w * 1.2f, i % 4 == 1 ? fleck : lump, i % 4 == 1 ? fleck : lump);
                k.Pop();
            }
        }

        static void CoffinBox(MeshKit k, Matrix4x4 place, Swatch wood)
        {
            k.Push(place);
            // Narrow foot, wide shoulders, narrow head; the length runs along z.
            k.Push(Matrix4x4.TRS(new Vector3(0, 0, 0.02f), Quaternion.Euler(90f, 0, 0), Vector3.one));
            k.Taper(new Vector3(0, -0.38f, -0.075f), new Vector2(0.15f, 0.15f), new Vector2(0.29f, 0.15f), 0.52f, wood, wood, default, true);
            k.Taper(new Vector3(0, 0.14f, -0.075f), new Vector2(0.29f, 0.15f), new Vector2(0.17f, 0.15f), 0.2f, wood, wood);
            k.Pop();
            CBox(k, new Vector3(0, 0.145f, 0.02f), new Vector3(0.03f, 0.02f, 0.34f), Swatch.TimberDark);
            CBox(k, new Vector3(0, 0.145f, 0.1f), new Vector3(0.14f, 0.02f, 0.03f), Swatch.TimberDark);
            k.Pop();
        }

        // A two-wheeled hand cart tipped on its shafts, with what was on it.
        static void CCart(MeshKit k, int s)
        {
            k.Push(Matrix4x4.TRS(new Vector3(-0.1f, 0.3f, 0), Quaternion.Euler(0, 0, -9f), Vector3.one));
            CBox(k, Vector3.zero, new Vector3(0.95f, 0.05f, 0.54f), Swatch.Weathered, Swatch.Plank);
            for (int i = -1; i <= 1; i += 2)
            {
                CBox(k, new Vector3(0, 0.05f, i * 0.26f), new Vector3(0.95f, 0.15f, 0.03f), Swatch.Weathered);
                CPole(k, new Vector3(0.45f, 0.01f, i * 0.2f), new Vector3(1.08f, -0.08f, i * 0.16f), 0.04f, Swatch.TimberDark);
            }
            CBox(k, new Vector3(-0.46f, 0.05f, 0), new Vector3(0.03f, 0.15f, 0.5f), Swatch.Timber);
            float load = Cr(s, 1);
            if (load < 0.35f)
                for (int i = 0; i < 4; i++)
                {
                    k.Push(new Vector3(-0.32f + i * 0.17f, i == 3 ? 0.16f : 0.05f, (i % 2 - 0.5f) * 0.16f), i * 50f);
                    if (i == 3) CSackDown(k, Swatch.Canvas, s); else CSack(k, Swatch.Duster, s + i);
                    k.Pop();
                }
            else if (load < 0.65f) CBlob(k, new Vector3(-0.05f, 0.08f, 0), new Vector3(0.42f, 0.24f, 0.25f), 8, 3, Swatch.Hay, 0.2f, s);
            else if (load < 0.9f) { CCrate(k, new Vector3(-0.22f, 0.05f, 0), 0.3f, 8f, s); CBarrel(k, new Vector3(0.14f, 0.05f, 0.04f), s); }
            k.Pop();
            for (int i = -1; i <= 1; i += 2) CWheel(k, new Vector3(-0.14f, 0.29f, i * 0.32f), Quaternion.Euler(0, 0, s % 36), 0.29f);
        }

        // A clump of dry blades and broad leaves in the map's own growth.
        static void CWeeds(MeshKit k, int s, MapLook look)
        {
            Swatch a = Swatch.Tuft, b = Swatch.Juniper;
            switch (look.Biome)
            {
                case MapBiome.Snow: a = Swatch.Snow; b = Swatch.Tuft; break;
                case MapBiome.Ash: a = Swatch.Bark; b = Swatch.FeltBlack; break;
                case MapBiome.Prairie: case MapBiome.River: a = Swatch.Crop; b = Swatch.Juniper; break;
                case MapBiome.Salt: case MapBiome.Canyon: a = Swatch.Tuft; b = Swatch.Hay; break;
            }
            int blades = Round(8);
            for (int i = 0; i < blades; i++)
            {
                float ang = i * 2.4f + Cr(s, i), lean = 0.05f + Cr(s, i + 20) * 0.13f, high = 0.1f + Cr(s, i + 40) * 0.17f;
                var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                var wide = new Vector3(-dir.z, 0, dir.x) * (0.012f + 0.01f * Cr(s, i + 60));
                // Each blade bends over as it thins.
                var foot = dir * (0.07f * Cr(s, i + 80)); var mid = foot + dir * (lean * 0.35f) + Vector3.up * (high * 0.62f); var tip = foot + dir * lean + Vector3.up * high;
                var sw = i % 3 == 1 ? b : a;
                k.Quad(foot - wide, mid - wide * 0.8f, mid + wide * 0.8f, foot + wide, sw, 0f, 0.6f, true);
                k.Tri(mid - wide * 0.8f, tip, mid + wide * 0.8f, sw, 0.6f, 1f);
                k.Tri(mid + wide * 0.8f, tip, mid - wide * 0.8f, sw, 0.6f, 1f);
            }
        }
    }
}
