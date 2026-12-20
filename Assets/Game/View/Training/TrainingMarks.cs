using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a lesson points at in the world: a pulsing light on the ground, a ring round a building, arrows running
    /// along the road, and the ghost of the building to put up. A step names them in its "world" text, joined by ";":
    /// "ground x y", "building id k", "arrow x y x y", "ghost id x y", "reach id k" (how far a tower shoots).
    /// </summary>
    public sealed class TrainingMarks
    {
        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly QuadBatch batch;
        readonly List<TrainingTerm> marks = new List<TrainingTerm>();
        static readonly Color Light = new Color(1f, 0.85f, 0.42f);
        bool drawn;

        public TrainingMarks(MatchRunner runner, PlacementController placement)
        {
            this.runner = runner;
            this.placement = placement;
            batch = new QuadBatch("Lesson marks", runner.transform, ViewArt.Require().Overlay);
        }

        /// <summary>Where the view should look for these marks; false when they name no place.</summary>
        public bool Show(string world, out Vector3 at)
        {
            marks.Clear();
            at = default(Vector3);
            bool placed = false, ghost = false;
            foreach (var part in (world ?? "").Split(';'))
            {
                if (part.Trim().Length == 0) continue;
                var t = TrainingTerm.Parse(part);
                marks.Add(t);
                if (t.Word == "ghost" && placement != null)
                {
                    ghost = true;
                    placement.Suggest(DefIndex.Building(runner.Match.Defs, t.Text(0)), new TilePos(t.Int(1), t.Int(2)));
                }
                if (!placed && Spot(t, out at)) placed = true;
            }
            if (!ghost && placement != null) placement.Suggest(-1, default(TilePos));
            return placed;
        }

        bool Spot(TrainingTerm t, out Vector3 at)
        {
            at = default(Vector3);
            switch (t.Word)
            {
                case "ground": at = new Vector3(t.Int(0) + 0.5f, 0f, t.Int(1) + 0.5f); return true;
                case "arrow": at = new Vector3((t.Int(0) + t.Int(2)) * 0.5f, 0f, (t.Int(1) + t.Int(3)) * 0.5f); return true;
                case "ghost":
                {
                    int def = DefIndex.Building(runner.Match.Defs, t.Text(0));
                    if (def < 0) return false;
                    at = WorldSpace.FootprintCenter(new TilePos(t.Int(1), t.Int(2)), runner.Match.Defs.buildings[def].width, runner.Match.Defs.buildings[def].height);
                    return true;
                }
                case "building": case "reach":
                {
                    var b = Building(t);
                    if (b == null) return false;
                    var bd = runner.Match.Defs.buildings[b.Def];
                    at = WorldSpace.FootprintCenter(b.Origin, bd.width, bd.height);
                    return true;
                }
            }
            return false;
        }

        Building Building(TrainingTerm t)
        {
            int def = DefIndex.Building(runner.Match.Defs, t.Text(0)), k = t.Int(1);
            foreach (var b in runner.Match.State.Buildings)
                if (b.Owner == runner.HumanPlayer && b.Def == def && k-- == 0) return b;
            return null;
        }

        public void Draw(bool visible)
        {
            if (!visible || marks.Count == 0)
            {
                if (drawn) { batch.Begin(); batch.End(); drawn = false; }
                return;
            }
            drawn = true;
            batch.Begin();
            float beat = Mathf.Repeat(Time.unscaledTime * 0.9f, 1f);
            foreach (var t in marks)
            {
                if (!Spot(t, out var at)) continue;
                at.y = 0.07f;
                if (t.Word == "arrow") Arrows(new Vector3(t.Int(0) + 0.5f, 0.07f, t.Int(1) + 0.5f), new Vector3(t.Int(2) + 0.5f, 0.07f, t.Int(3) + 0.5f));
                else if (t.Word == "reach")
                {
                    var b = Building(t);
                    Ring(at, runner.Match.Defs.buildings[b.Def].towerRange / (float)Geo.Tile + 0.5f, 0.14f, 0.8f);
                }
                else
                {
                    float r = t.Word == "ground" ? 2.2f : 1.9f;
                    Ring(at, r, 0.16f, 0.9f);
                    Ring(at, r + beat * 1.3f, 0.12f, 0.8f * (1f - beat));
                }
            }
            batch.End();
        }

        void Ring(Vector3 at, float radius, float width, float alpha)
        {
            const int n = 40;
            var col = Light; col.a = alpha;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, b = (i + 1) * Mathf.PI * 2f / n;
                batch.GroundLine(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, at + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius, width, col);
            }
        }

        // Chevrons running from one point to the other.
        void Arrows(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = way.magnitude;
            if (length < 0.5f) return;
            way /= length;
            var side = new Vector3(-way.z, 0f, way.x);
            float run = Mathf.Repeat(Time.unscaledTime * 2.4f, 2.5f);
            for (float d = run; d < length; d += 2.5f)
            {
                var col = Light; col.a = 0.9f * Mathf.Clamp01(Mathf.Min(d, length - d) + 0.2f);
                var tip = from + way * d;
                batch.GroundLine(tip, tip - way * 0.8f + side * 0.7f, 0.2f, col);
                batch.GroundLine(tip, tip - way * 0.8f - side * 0.7f, 0.2f, col);
            }
        }

        public void Dispose() { if (placement != null) placement.Suggest(-1, default(TilePos)); Draw(false); }
    }
}
