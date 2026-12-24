using UnityEngine;

namespace AgeOfVillages.View
{
    // The Glacians' looks of the build board (the table is in PlaceholderModels.BoardLooks.cs).
    //   icegate    the Deep Road: every roof a vault of blue ice like a tunnel's, a gate of ice blocks over a dark way down
    //   rimewall   the Frozen Wall: no gables but battlements, buttresses at the corners, a town built as a fort
    //   snowdrift  the Long Winter: dark logs under snow so deep that the roofs run down to the drifts, firs between them
    public static partial class PlaceholderModels
    {
        static void IceGateRoof(in LookRoof r)
        {
            CurvedRoof(r, t => new Vector2(Mathf.Sin(t * Mathf.PI * 0.5f), Mathf.Cos(t * Mathf.PI * 0.5f) * 1.1f), c => c % 2 == 0 ? Swatch.SkinGlacian : Swatch.IceStone, Swatch.IceDark, 5);
            float x = r.X + r.Over * 0.6f, z = r.Z * 0.34f; // snow lying along the top
            body.Taper(new Vector3(0f, r.Rise * 0.98f, 0f), new Vector2(2f * x, 2f * z), new Vector2(2f * x - 0.12f, z), r.Rise * 0.12f + 0.07f, Swatch.Snow, Swatch.Snow);
        }

        static void IceGateDress(LookSite at)
        {
            RoofTheFlat(at, IceGateRoof, Swatch.IceDark);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower) return;
            var back = at.Back(0.24f);
            if (!at.Big) { Cluster(back, 0.7f); return; }
            // The gate over the door: an arch of ice, snow on its head.
            var foot = DoorStep(at);
            float half = at.Kind == LookKind.Hall ? 0.78f : 0.56f, high = half * 2.1f;
            StreetArch(foot, half, high, 0.17f, Swatch.SkinGlacian);
            body.Taper(foot + Vector3.up * (high + 0.04f), new Vector2(half * 0.95f, 0.22f), new Vector2(half * 0.6f, 0.12f), 0.1f, Swatch.Snow, Swatch.Snow);
            // The way down at the back: a black mouth in a mound of ice, rails running out of it.
            body.Blob(back, new Vector3(0.36f, 0.5f, 0.34f), 7, 4, Swatch.IceStone);
            body.Block(back + new Vector3(0f, 0f, -0.33f), new Vector3(0.34f, 0.34f, 0.06f), Swatch.FeltBlack);
            Cluster(back + Vector3.up * 0.4f, 0.5f + 0.15f * at.Level);
            if (at.Kind != LookKind.Hall) return;
            // The hall's own shards stand over the whole town.
            var top = RoofTop(at) + Vector3.down * 0.1f;
            Cluster(top, 1.05f);
            at.Top = Mathf.Max(at.Top, top.y + 0.95f);
        }

        static void RimeRoof(in LookRoof r)
        {
            // A parapet round a flat top, merlons along it.
            float x = r.X + 0.03f, z = r.Z + 0.03f, h = Mathf.Max(0.22f, r.Rise * 0.55f);
            body.Block(Vector3.zero, new Vector3(2f * x, h, 2f * z), Swatch.IceStone, Swatch.Snow);
            int nx = Mathf.Max(2, Mathf.RoundToInt(x / 0.17f)), nz = Mathf.Max(2, Mathf.RoundToInt(z / 0.17f));
            var tooth = new Vector3(0.16f, 0.17f, 0.12f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < nx; i++) body.Block(new Vector3(Mathf.Lerp(-x, x, (i + 0.5f) / nx), h, side * (z - 0.05f)), tooth, Swatch.IceStone, Swatch.Snow);
                for (int i = 0; i < nz; i++) body.Block(new Vector3(side * (x - 0.05f), h, Mathf.Lerp(-z, z, (i + 0.5f) / nz)), new Vector3(tooth.z, tooth.y, tooth.x), Swatch.IceStone, Swatch.Snow);
            }
        }

        static void RimeDress(LookSite at)
        {
            RoofTheFlat(at, RimeRoof, Swatch.IceStone);
            if (at.Kind == LookKind.Field || at.Kind == LookKind.Tower || !at.Roofed) return;
            // A buttress at each corner of the roof, thick at the foot; on the big ones a spike of ice stands on each.
            float tall = at.Eave.y + (at.Big ? 0.42f : 0.1f), w = at.Big ? 0.3f : 0.2f;
            float x = Mathf.Min(at.RoofX, at.Hx - w * 0.4f), z = Mathf.Min(at.RoofZ, at.Hz - w * 0.4f);
            for (int i = 0; i < 4; i++)
            {
                var foot = new Vector3(Mathf.Clamp(at.Eave.x + (i % 2 == 0 ? x : -x), w * 0.5f - at.Hx, at.Hx - w * 0.5f), 0f, Mathf.Clamp(at.Eave.z + (i < 2 ? z : -z), w * 0.5f - at.Hz, at.Hz - w * 0.5f));
                body.Taper(foot, new Vector2(w * 1.35f, w * 1.35f), new Vector2(w, w), tall, Swatch.IceStone, Swatch.Snow);
                if (at.Big) Crystal(foot + Vector3.up * (tall - 0.05f), 0.4f + 0.1f * at.Level, Vector3.up, 0f);
            }
            at.Top = Mathf.Max(at.Top, tall + 0.4f);
            if (at.Kind != LookKind.Hall) return;
            // The keep: a square tower over the hall's back, with battlements of its own.
            var keep = new Vector3(at.Eave.x, at.Eave.y, at.Eave.z + at.RoofZ * 0.25f);
            body.Taper(keep, new Vector2(0.95f, 0.95f), new Vector2(0.82f, 0.82f), 1.35f, Swatch.IceStone, Swatch.Snow);
            Banner(keep + new Vector3(0f, 1.2f, -0.5f), 0.36f, 0.74f, at.Team);
            body.Push(keep + Vector3.up * 1.35f);
            RimeRoof(new LookRoof { X = 0.44f, Z = 0.44f, Rise = 0.3f });
            body.Pop();
            at.Top = Mathf.Max(at.Top, keep.y + 1.75f);
        }

        static void DriftRoof(in LookRoof r)
        {
            // Snow so deep it hangs off the eaves in a roll.
            CurvedRoof(r, t => new Vector2(t * 1.04f, 1.42f * Mathf.Pow(1f - t, 1.45f) - 0.2f * t * t), c => Swatch.Snow, Swatch.Snow);
            for (int side = -1; side <= 1; side += 2)
                body.Beam(new Vector3(-r.X - r.Over, -0.18f * r.Rise, side * (r.Z + r.Over)), new Vector3(r.X + r.Over, -0.18f * r.Rise, side * (r.Z + r.Over)), 0.15f, Swatch.Snow);
        }

        static void DriftDress(LookSite at)
        {
            RoofTheFlat(at, DriftRoof, Swatch.TimberDark);
            if (at.Kind == LookKind.Tower) return;
            // Drifts against both sides and the back.
            float k = at.Big ? 1f : 0.7f;
            for (int side = -1; side <= 1; side += 2)
                body.Blob(new Vector3(side * (at.Hx - 0.24f), -0.06f, at.Hz * 0.25f), new Vector3(0.38f, 0.34f * k, at.Hz * 0.66f), 8, 4, Swatch.Snow, 0.05f, 5 + side);
            body.Blob(new Vector3(0f, 0f, at.Hz - 0.12f), new Vector3(at.Hx * 0.7f, 0.36f * k, 0.22f), 8, 4, Swatch.Snow, 0.05f, 9);
            if (at.Kind == LookKind.Field) return;
            // A fir bowed under snow at a back corner; the hall has one each side.
            SnowFir(at.Back(0.26f), at.Big ? 1.5f : 1.05f);
            if (at.Kind == LookKind.Hall) SnowFir(at.Back(0.26f, -1f), 1.9f);
            if (!at.Big) return;
            var lamp = DoorStep(at) + Vector3.right * 0.62f;
            body.Beam(lamp, lamp + Vector3.up * 0.8f, 0.055f, Swatch.TimberDark);
            LampBox(lamp + Vector3.up * 0.8f);
        }

        static void SnowFir(Vector3 foot, float tall)
        {
            body.Cylinder(foot, 0.05f, 0.04f, tall * 0.3f, 6, Swatch.Bark, Swatch.Bark);
            for (int i = 0; i < 3; i++)
            {
                var at = foot + Vector3.up * tall * (0.16f + 0.24f * i);
                float r = tall * (0.23f - 0.055f * i);
                body.Cylinder(at, r, r * 0.25f, tall * 0.34f, 8, Swatch.Pine, Swatch.Pine, false);
                body.Cylinder(at + Vector3.up * tall * 0.09f, r * 0.98f, 0f, tall * 0.29f, 8, Swatch.Snow, Swatch.Snow, false);
            }
        }
    }
}
