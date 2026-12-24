using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// House rules, on the map: a gold sack where a hero fell, with a brass ring round it that shrinks as its time runs
    /// out (thin until the pointer is near it or its last seconds run), and the WANTED bill over each hero with a bounty on it (<see cref="HeroBars.SetWanted"/>). Figures are
    /// pooled and the rings are one mesh; nothing is made or drawn in a match without house rules. Added to the match
    /// runner by <see cref="HouseRulesHud"/>.
    /// </summary>
    public sealed class HouseRulesView : MonoBehaviour
    {
        MatchRunner runner;
        UnitViews units;
        QuadBatch rings;
        MarkNeeds needs;
        Mesh sackMesh;
        readonly List<Transform> sacks = new List<Transform>();
        readonly List<Transform> relics = new List<Transform>();
        Mesh relicMesh;
        readonly List<GameObject> camps = new List<GameObject>(); // the core game's camps: seat * trails + trail, each with its flag as a child
        int campTick = -1;
        readonly HeroBars[] wanted = new HeroBars[2];
        int shown;

        /// <summary>Sacks shown now, for tests.</summary>
        public int SacksShown { get { return shown; } }

        void Awake()
        {
            runner = GetComponent<MatchRunner>(); units = GetComponent<UnitViews>(); needs = MarkNeeds.On(gameObject);
            if (GetComponent<HawkView>() == null) gameObject.AddComponent<HawkView>(); // the core game's hawks
        }

        void OnDestroy()
        {
            if (sackMesh != null) Destroy(sackMesh);
            if (relicMesh != null) Destroy(relicMesh);
            for (int i = 0; i < relics.Count; i++) if (relics[i] != null) Destroy(relics[i].gameObject);
            foreach (var c in camps) foreach (var f in c.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
            for (int i = 0; i < sacks.Count; i++) if (sacks[i] != null) Destroy(sacks[i].gameObject);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            if (s.HouseRules.On == 0 && shown == 0) return;
            DrawSacks(s, m.Defs);
            DrawRelics(s);
            if (Stream.On(s) && s.Tick / 5 != campTick) { campTick = s.Tick / 5; DrawCamps(s, m.Defs); }
            for (int p = 0; p < wanted.Length; p++) Mark(s, p);
        }

        void Mark(MatchState s, int p)
        {
            int marked = BountyBoard.Marked(s, p);
            HeroBars now = null;
            if (marked >= 0 && s.Heroes[marked].UnitId != 0)
            {
                if (units != null && units.TryGet(s.Heroes[marked].UnitId, out var view) && view != null) now = view.Bars;
            }
            if (ReferenceEquals(now, wanted[p])) return;
            if (wanted[p] != null) wanted[p].SetWanted(false);
            wanted[p] = now;
            if (now != null) now.SetWanted(true);
        }

        void DrawSacks(MatchState s, GameDefs d)
        {
            var list = s.HouseRules.Sacks;
            if (list.Count == 0 && shown == 0) return;
            if (rings == null) rings = new QuadBatch("Gold sack rings", transform, ViewArt.Require().Overlay);
            rings.Begin();
            float life = d.houseRules != null && d.houseRules.goldRush != null ? Mathf.Max(1, d.houseRules.goldRush.sackLifeTicks) : 1f;
            for (int i = 0; i < list.Count; i++)
            {
                var at = WorldSpace.FromMilli(list[i].Pos);
                at.y = WorldGround.Height(at.x, at.z);
                var t = Sack(i);
                bool sees = FogOfWar.Sees(at);
                if (t.gameObject.activeSelf != sees) t.gameObject.SetActive(sees);
                if (!sees) continue;
                t.localPosition = at;
                t.localRotation = Quaternion.Euler(0f, list[i].Id * 67f, 0f);
                Ring(at, 0.75f + 0.05f * Mathf.Sin(ViewClock.Time * 3f), Mathf.Clamp01(list[i].Ticks / life),
                    GroundMarks.Always || list[i].Ticks < life * 0.3f || (needs.OnGround && (needs.Ground - at).sqrMagnitude < 2.2f));
            }
            rings.End();
            for (int i = list.Count; i < shown; i++) sacks[i].gameObject.SetActive(false);
            shown = list.Count;
        }

        // The core game's camps: a tent where the last enemy tower of a trail fell, with the side's flag up while it holds the spot.
        void DrawCamps(MatchState s, GameDefs d)
        {
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < s.Players.Length * lanes; i++)
            {
                if (camps.Count <= i)
                {
                    var tent = new MeshKit();
                    tent.Gable(new Vector3(0f, 0.1f, 0f), 2.2f, 2.4f, 1.7f, 0.1f, Swatch.Canvas, Swatch.Canvas);
                    tent.Beam(new Vector3(1.6f, 0f, 0f), new Vector3(1.6f, 3.6f, 0f), 0.1f, Swatch.TimberDark);
                    var flag = new MeshKit();
                    flag.Panel(new Vector3(2.3f, 2.6f, 0f), 1.3f, 0.9f, Swatches.Team(i / lanes));
                    camps.Add(Part("Camp", transform, tent));
                    Part("Flag", camps[i].transform, flag);
                    camps[i].SetActive(false);
                }
                int player = i / lanes;
                bool fell = Stream.Camp(s, d, player, i % lanes, out var tile);
                if (camps[i].activeSelf != fell) camps[i].SetActive(fell);
                if (!fell) continue;
                var at = WorldSpace.FromMilli(Geo.TileCenter(tile));
                at.y = WorldGround.Height(at.x, at.z);
                camps[i].transform.localPosition = at;
                camps[i].transform.GetChild(0).gameObject.SetActive(Stream.Holds(s, d, player, tile));
            }
        }

        static GameObject Part(string name, Transform parent, MeshKit kit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = kit.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
            return go;
        }

        // The core game's relics: a brass reliquary on a stone, seen through the fog; carried, it floats over its hero's
        // head; at home in a Monastery it is not drawn.
        void DrawRelics(MatchState s)
        {
            var list = s.HouseRules.Relics;
            for (int i = 0; i < list.Count; i++)
            {
                while (relics.Count <= i)
                {
                    var go = new GameObject("Relic");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = RelicMesh();
                    go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
                    relics.Add(go.transform);
                }
                var t = relics[i];
                bool show = list[i].Home == 0;
                if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
                if (!show) continue;
                // Carried, it goes with the drawn figure, which glides between the rules' ten steps a second.
                var at = list[i].Carrier >= 0 && units.TryGet(s.Heroes[list[i].Carrier].UnitId, out var carrier) ? carrier.transform.position : WorldSpace.FromMilli(list[i].Pos);
                at.y = WorldGround.Height(at.x, at.z) + (list[i].Carrier >= 0 ? 2.4f + 0.12f * Mathf.Sin(ViewClock.Time * 4f) : 0f);
                t.localPosition = at;
                t.localRotation = Quaternion.Euler(0f, ViewClock.Time * 40f + i * 72f, 0f);
                t.localScale = Vector3.one * (list[i].Carrier >= 0 ? 0.8f : 1.3f);
            }
            for (int i = list.Count; i < relics.Count; i++) if (relics[i].gameObject.activeSelf) relics[i].gameObject.SetActive(false);
        }

        // A small gilded casket with a cross-shaped lid knob, on a round stone.
        Mesh RelicMesh()
        {
            if (relicMesh != null) return relicMesh;
            var k = new MeshKit();
            k.Cylinder(Vector3.zero, 0.42f, 0.36f, 0.14f, 10, Swatch.Stone, Swatch.Stone);
            k.Cylinder(new Vector3(0, 0.14f, 0), 0.24f, 0.24f, 0.3f, 4, Swatch.Brass, Swatch.Brass);
            k.Cylinder(new Vector3(0, 0.44f, 0), 0.27f, 0.1f, 0.12f, 4, Swatch.Brass, Swatch.Brass);
            k.Cylinder(new Vector3(0, 0.56f, 0), 0.04f, 0.04f, 0.22f, 6, Swatch.Brass, Swatch.Brass);
            relicMesh = k.ToMesh("Relic");
            return relicMesh;
        }

        // The share of the ring that is left, clockwise from the far side.
        void Ring(Vector3 c, float radius, float share, bool strong)
        {
            const int Parts = 28;
            int n = Mathf.Max(1, Mathf.CeilToInt(Parts * share));
            Color32 col = new Color32(255, 209, 72, (byte)(strong ? 230 : 120));
            float width = strong ? 0.1f : 0.06f;
            c.y += 0.06f;
            var from = c + new Vector3(0f, 0f, radius);
            for (int i = 1; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / Parts;
                var to = c + new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                rings.GroundLine(from, to, width, col);
                from = to;
            }
        }

        Transform Sack(int index)
        {
            while (sacks.Count <= index)
            {
                var go = new GameObject("Gold sack");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = SackMesh();
                go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
                go.SetActive(false);
                sacks.Add(go.transform);
            }
            var t = sacks[index];
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            return t;
        }

        // A tied canvas sack, its neck open, with coins spilled at its foot.
        Mesh SackMesh()
        {
            if (sackMesh != null) return sackMesh;
            var k = new MeshKit();
            k.Cylinder(Vector3.zero, 0.27f, 0.34f, 0.2f, 9, Swatch.Canvas, Swatch.Canvas);
            k.Cylinder(new Vector3(0, 0.2f, 0), 0.34f, 0.12f, 0.26f, 9, Swatch.Canvas, Swatch.Canvas);
            k.Cylinder(new Vector3(0, 0.44f, 0), 0.13f, 0.13f, 0.06f, 8, Swatch.TimberDark, Swatch.TimberDark);
            k.Cylinder(new Vector3(0, 0.5f, 0), 0.11f, 0.2f, 0.13f, 8, Swatch.Canvas, Swatch.Brass);
            for (int i = 0; i < 6; i++)
            {
                float a = 0.4f + i * 0.55f, r = 0.42f + (i % 2) * 0.1f;
                k.Cylinder(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), 0.08f, 0.08f, 0.035f, 7, Swatch.Brass, Swatch.Brass);
            }
            sackMesh = k.ToMesh("Gold sack");
            return sackMesh;
        }
    }
}
