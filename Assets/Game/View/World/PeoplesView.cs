using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Peoples round, on the map. The Supply Line: each town's roads as pale tracks on the ground (the player's own
    /// in cream, the rival's in its colour, so the player sees where to stand to cut one), and a frame round each of
    /// the player's training and hero buildings, green while it is supplied and red while it is not. The roads lie faint
    /// and the green frames unseen until the player builds or points at or picks a Depot or such a building
    /// (<see cref="MarkNeeds"/>); a red frame always shows. The Armoured
    /// Freight: a stripe down its lane from the call, and an engine with cars that follows the rules' run. The roads
    /// and frames are one mesh, made again only when the rules work the roads out again or a road is cut or mended;
    /// nothing is drawn, and nothing made, in a match without a Depot. Added to the match runner by
    /// <see cref="PeoplesHud"/>. Purely visual: it only reads the match.
    /// </summary>
    public sealed class PeoplesView : MonoBehaviour
    {
        const float CarStep = 1.5f, RoadY = 0.035f;

        MatchRunner runner;
        QuadBatch roads, frames, cut, stripe;
        MarkNeeds needs;
        float seen;
        Mesh carMesh, engineMesh;
        readonly List<Transform> cars = new List<Transform>();
        int shownVersion = -1, shownCuts = -1, shownBuildings = -1, carsShown;
        object shownMap;
        bool stripeDrawn, roadsDrawn;

        /// <summary>Road tiles and building frames in the mesh now, for tests.</summary>
        public int RoadTiles { get; private set; }
        public int Frames { get; private set; }
        /// <summary>Freight cars on the map now, for tests.</summary>
        public int CarsShown { get { return carsShown; } }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            needs = MarkNeeds.On(gameObject);
            var art = ViewArt.Require();
            roads = new QuadBatch("Supply roads", transform, art.Overlay);
            frames = new QuadBatch("Supplied frames", transform, art.Overlay);
            cut = new QuadBatch("Unsupplied frames", transform, art.Overlay);
            stripe = new QuadBatch("Freight stripe", transform, art.Overlay);
        }

        void OnDestroy()
        {
            if (carMesh != null) Destroy(carMesh);
            if (engineMesh != null) Destroy(engineMesh);
            for (int i = 0; i < cars.Count; i++) if (cars[i] != null) Destroy(cars[i].gameObject);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.Defs.peoples == null || m.Defs.peoples.supply == null) return;
            var s = m.State; var d = m.Defs;
            if (!SupplyLine.Active(s))
            {
                if (roadsDrawn) { roads.Begin(); roads.End(); frames.Begin(); frames.End(); cut.Begin(); cut.End(); roadsDrawn = false; RoadTiles = Frames = 0; shownVersion = -1; }
                HideFreight();
                return;
            }
            int version = SupplyLine.RoadsVersion(s, d), cuts = s.Peoples.Supply.CutIds.Count;
            if (version != shownVersion || FogOfWar.Slow != shownFog || cuts != shownCuts || s.Buildings.Count != shownBuildings || !ReferenceEquals(shownMap, s.Map))
            {
                shownFog = FogOfWar.Slow; shownVersion = version; shownCuts = cuts; shownBuildings = s.Buildings.Count; shownMap = s.Map;
                DrawRoads(s, d);
            }
            seen = MarkNeeds.Fade(seen, GroundMarks.Always || needs.Placing >= 0 || OnTheLine(s, d, needs.Selected) || OnTheLine(s, d, needs.HoveredBuilding));
            float near = Mathf.Max(seen, needs.Zone);
            roads.Fade(Mathf.Lerp(0.3f, 1f, near));
            frames.Fade(near);
            DrawFreights(s, d);
        }

        int shownFog; // fog of war: the enemy's roads show where they are in sight

        // A Depot or a building it supplies, of either town.
        static bool OnTheLine(MatchState s, GameDefs d, int id)
        {
            if (id == 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id)
                    return s.Buildings[i].Def == PeoplesSystem.DepotDef(s, d) || SupplyLine.IsTraining(d, s.Buildings[i].Def) || SupplyLine.IsHeroBuilding(d, s.Buildings[i].Def);
            return false;
        }

        void DrawRoads(MatchState s, GameDefs d)
        {
            int me = runner.HumanPlayer;
            roads.Begin(); frames.Begin(); cut.Begin();
            RoadTiles = Frames = 0;
            Color32 own = Tint(HudArt.Cream, 120), their = Tint(HudArt.Enemy, 110);
            for (int y = 0; y < s.Map.Height; y++)
                for (int x = 0; x < s.Map.Width; x++)
                    for (int p = 0; p < s.Players.Length; p++)
                    {
                        if (!HudArt.Friend(p, me) && FogOfWar.On && !FogOfWar.Sees(new Vector3(x + 0.5f, 0f, y + 0.5f))) continue;
                        if (!SupplyLine.RoadAt(s, d, p, x, y)) continue;
                        float h = WorldGround.Height(x + 0.5f, y + 0.5f) + RoadY;
                        const float a = 0.22f, b = 0.78f;
                        roads.Quad(new Vector3(x + a, h, y + a), new Vector3(x + a, h, y + b), new Vector3(x + b, h, y + b), new Vector3(x + b, h, y + a), HudArt.Friend(p, me) ? own : their);
                        RoadTiles++;
                        break;
                    }
            int depot = PeoplesSystem.DepotDef(s, d);
            Color32 good = Tint(Palette.GhostOk, 200), bad = Tint(Palette.GhostBad, 220);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != me || b.Def == depot || !b.Complete || b.Hp <= 0) continue;
                if (!SupplyLine.IsTraining(d, b.Def) && !SupplyLine.IsHeroBuilding(d, b.Def)) continue;
                var bd = d.buildings[b.Def];
                float x0 = b.Origin.X + 0.04f, z0 = b.Origin.Y + 0.04f, x1 = b.Origin.X + bd.width - 0.04f, z1 = b.Origin.Y + bd.height - 0.04f;
                float h = WorldGround.Height((x0 + x1) * 0.5f, (z0 + z1) * 0.5f) + RoadY + 0.01f;
                bool fed = SupplyLine.Supplied(s, d, b);
                var col = fed ? good : bad;
                var into = fed ? frames : cut;
                into.GroundLine(new Vector3(x0, h, z0), new Vector3(x1, h, z0), 0.09f, col);
                into.GroundLine(new Vector3(x1, h, z0), new Vector3(x1, h, z1), 0.09f, col);
                into.GroundLine(new Vector3(x1, h, z1), new Vector3(x0, h, z1), 0.09f, col);
                into.GroundLine(new Vector3(x0, h, z1), new Vector3(x0, h, z0), 0.09f, col);
                Frames++;
            }
            roads.End(); frames.End(); cut.End();
            roadsDrawn = true;
        }

        static Color32 Tint(Color c, byte alpha) { Color32 k = c; k.a = alpha; return k; }

        void DrawFreights(MatchState s, GameDefs d)
        {
            var list = s.Peoples.Supply.Freights;
            var f = d.peoples.supply.freight;
            if (list.Count == 0 || f == null) { HideFreight(); return; }
            stripe.Begin();
            int used = 0;
            int perRun = Mathf.Max(1, Mathf.RoundToInt(f.length / 1000f / CarStep));
            for (int i = 0; i < list.Count; i++)
            {
                var run = list[i];
                var wp = s.Map.Lanes[run.Lane].Waypoints;
                Color32 col = Tint(HudArt.Friend(run.Owner, runner.HumanPlayer) ? HudArt.Noon : HudArt.Enemy, 150);
                for (int k = 0; k + 1 < wp.Length; k++)
                {
                    var a = WorldSpace.TileCenter(wp[k]); var b = WorldSpace.TileCenter(wp[k + 1]);
                    a.y = WorldGround.Height(a.x, a.z) + RoadY + 0.02f; b.y = WorldGround.Height(b.x, b.z) + RoadY + 0.02f;
                    stripe.GroundLine(a, b, 0.22f, col);
                }
                if (s.Tick < run.StartTick) continue;
                long length = SupplyLine.LaneLength(s, run.Lane);
                for (int c = 0; c < perRun; c++)
                {
                    long along = run.Front - (long)(c * CarStep * 1000f);
                    if (along < 0 || along > length) continue;
                    var at = SupplyLine.PointAlong(s, run.Owner, run.Lane, along, out Vec2i dir);
                    var t = Car(used++, c == 0);
                    var pos = WorldSpace.FromMilli(at);
                    pos.y = WorldGround.Height(pos.x, pos.z);
                    t.localPosition = pos;
                    if (dir.X != 0 || dir.Y != 0) t.localRotation = Quaternion.LookRotation(new Vector3(dir.X, 0f, dir.Y));
                }
            }
            stripe.End();
            stripeDrawn = true;
            for (int i = used; i < carsShown; i++) cars[i].gameObject.SetActive(false);
            carsShown = used;
        }

        void HideFreight()
        {
            if (stripeDrawn) { stripe.Begin(); stripe.End(); stripeDrawn = false; }
            for (int i = 0; i < carsShown; i++) cars[i].gameObject.SetActive(false);
            carsShown = 0;
        }

        // The pooled car at this index, shown, wearing the engine's or a car's mesh.
        Transform Car(int index, bool engine)
        {
            while (cars.Count <= index)
            {
                var go = new GameObject("Freight car");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
                go.SetActive(false);
                cars.Add(go.transform);
            }
            var t = cars[index];
            var filter = t.GetComponent<MeshFilter>();
            var mesh = engine ? EngineMesh() : CarMesh();
            if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            return t;
        }

        // An armoured car: an iron box on a dark bed, a brass band round it; it faces +z.
        Mesh CarMesh()
        {
            if (carMesh != null) return carMesh;
            var kit = new MeshKit();
            kit.Block(new Vector3(0, 0.12f, 0), new Vector3(0.8f, 0.14f, 1.3f), Swatch.TimberDark);
            kit.Block(new Vector3(0, 0.26f, 0), new Vector3(0.74f, 0.62f, 1.2f), Swatch.Iron);
            kit.Block(new Vector3(0, 0.5f, 0), new Vector3(0.78f, 0.08f, 1.24f), Swatch.Brass);
            carMesh = kit.ToMesh("Freight car");
            return carMesh;
        }

        // The engine: a boiler ahead of an iron cab, a brass stack and a wedge plate in front.
        Mesh EngineMesh()
        {
            if (engineMesh != null) return engineMesh;
            var kit = new MeshKit();
            kit.Block(new Vector3(0, 0.12f, 0), new Vector3(0.8f, 0.14f, 1.4f), Swatch.TimberDark);
            kit.Block(new Vector3(0, 0.26f, -0.35f), new Vector3(0.76f, 0.78f, 0.6f), Swatch.Iron);
            kit.Block(new Vector3(0, 0.26f, 0.25f), new Vector3(0.56f, 0.5f, 0.8f), Swatch.Iron);
            kit.Cylinder(new Vector3(0, 0.76f, 0.4f), 0.1f, 0.14f, 0.34f, 8, Swatch.Brass, Swatch.FeltBlack);
            kit.Block(new Vector3(0, 0.1f, 0.74f), new Vector3(0.84f, 0.3f, 0.1f), Swatch.Brass);
            engineMesh = kit.ToMesh("Freight engine");
            return engineMesh;
        }
    }
}
