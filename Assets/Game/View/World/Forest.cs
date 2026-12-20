using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Cinematic round: draws the detailed trees. Every kind has a few shared meshes in two levels; a tree is only a
    /// place, a turn and a size, so thousands cost little memory and any of them can go (Set its chunk again). For each
    /// camera the chunks it sees are drawn many trees to a call: the full mesh near, the light one far off, and the
    /// light one for every shadow. Low never comes here: its trees are cheap models merged into the map's meshes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed class Forest : MonoBehaviour
    {
        const int Batch = 1000;
        static readonly int Kinds = System.Enum.GetValues(typeof(TreeKind)).Length;
        static Mesh[] meshes; // [kind * Variants * 2 + variant * 2 + (far ? 1 : 0)]

        /// <summary>How far from the camera trees keep their full mesh, on High and on Medium.</summary>
        public const float NearHigh = 44f, NearMedium = 34f;

        sealed class Chunk
        {
            public Bounds Box;
            public readonly List<int> Slots = new List<int>();
            public readonly List<Matrix4x4> Places = new List<Matrix4x4>();
        }

        // What one draw call takes: the trees of one mesh that one camera sees.
        sealed class Pile { public readonly Matrix4x4[] At = new Matrix4x4[Batch]; public int Count; }

        readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        readonly Plane[] planes = new Plane[6];
        Pile[] full, far, shade;
        Material material;
        float near;

        /// <summary>Trees drawn for the last camera: with their full mesh, and with the light one.</summary>
        public int DrawnNear { get; private set; }
        public int DrawnFar { get; private set; }
        public int Count { get { int n = 0; foreach (var c in chunks.Values) n += c.Places.Count; return n; } }

        /// <summary>Whether detailed trees are drawn at this graphics level and on this machine.</summary>
        /// <summary>Off until the detailed trees are proven in Unity: the first run lost most of them (only some chunks drawn).</summary>
        public static bool Enabled = false;

        public static bool Wanted(Material plain) { return Enabled && Flora.Detail > 0 && SystemInfo.supportsInstancing && Flora.Grand(plain) != null; }

        /// <summary>The forest of an object, empty and ready for a new map; null on Low, or when its material cannot be had.</summary>
        public static Forest On(GameObject owner, Material plain, string name)
        {
            // Each owner (the map view, the desert's scatter) has a forest of its own, on a child of that name.
            var child = owner.transform.Find(name);
            if (child == null && Wanted(plain)) { child = new GameObject(name).transform; child.SetParent(owner.transform, false); }
            var f = child == null ? null : child.GetComponent<Forest>();
            if (f != null) { f.chunks.Clear(); f.material = null; }
            if (!Wanted(plain)) return null;
            if (f == null) f = child.gameObject.AddComponent<Forest>();
            f.material = Flora.Grand(plain);
            f.near = Flora.Detail >= 2 ? NearHigh : NearMedium;
            return f;
        }

        /// <summary>Puts a chunk's trees in place of those it had.</summary>
        public void Set(int key, Grove grove)
        {
            chunks.Remove(key);
            if (grove == null || grove.Trees.Count == 0) return;
            var c = new Chunk();
            for (int i = 0; i < grove.Trees.Count; i++)
            {
                var t = grove.Trees[i];
                c.Slots.Add(((int)t.Kind * Grove.Variants + t.Variant) * 2);
                c.Places.Add(Matrix4x4.TRS(t.At, Quaternion.Euler(0f, t.Yaw, 0f), Vector3.one * t.Scale));
                var box = new Bounds(t.At + Vector3.up * (1.4f * t.Scale), new Vector3(2.6f, 3.2f, 2.6f) * t.Scale);
                if (i == 0) c.Box = box; else c.Box.Encapsulate(box);
            }
            chunks[key] = c;
        }

        /// <summary>The mesh of a kind of tree, made when it is first wanted.</summary>
        public static Mesh MeshOf(int slot)
        {
            if (meshes == null) meshes = new Mesh[Kinds * Grove.Variants * 2];
            if (meshes[slot] == null)
            {
                var kind = (TreeKind)(slot / (2 * Grove.Variants));
                int variant = slot / 2 % Grove.Variants;
                var k = new MeshKit();
                PlaceholderModels.GrandTree(k, kind, variant, (slot & 1) == 0 ? 2 : 1);
                meshes[slot] = k.ToMesh(kind + " " + variant + ((slot & 1) == 0 ? "" : " far"));
            }
            return meshes[slot];
        }

        // Once a frame, for every camera that renders in it, culled and graded by the main camera.
        void LateUpdate()
        {
            var cam = Camera.main;
            if (material == null || chunks.Count == 0 || cam == null) return;
            if (full == null) { int n = Kinds * Grove.Variants * 2; full = new Pile[n]; far = new Pile[n]; shade = new Pile[n]; }
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var eye = cam.transform.position;
            DrawnNear = DrawnFar = 0;
            foreach (var c in chunks.Values)
            {
                // A little wider than the chunk: a tree just outside the picture still throws its shadow into it.
                var box = c.Box;
                box.Expand(new Vector3(7f, 0f, 7f));
                if (!GeometryUtility.TestPlanesAABB(planes, box)) continue;
                for (int i = 0; i < c.Places.Count; i++)
                {
                    var m = c.Places[i];
                    float dx = m.m03 - eye.x, dy = m.m13 - eye.y, dz = m.m23 - eye.z;
                    int slot = c.Slots[i];
                    if (dx * dx + dy * dy + dz * dz < near * near)
                    {
                        Put(full, slot, m, cam, ShadowCastingMode.Off);
                        Put(shade, slot + 1, m, cam, ShadowCastingMode.ShadowsOnly);
                        DrawnNear++;
                    }
                    else { Put(far, slot + 1, m, cam, ShadowCastingMode.On); DrawnFar++; }
                }
            }
            Flush(full, cam, ShadowCastingMode.Off);
            Flush(shade, cam, ShadowCastingMode.ShadowsOnly);
            Flush(far, cam, ShadowCastingMode.On);
        }

        void Put(Pile[] piles, int slot, in Matrix4x4 m, Camera cam, ShadowCastingMode shadows)
        {
            var p = piles[slot];
            if (p == null) piles[slot] = p = new Pile();
            p.At[p.Count++] = m;
            if (p.Count == Batch) Send(p, slot, cam, shadows);
        }

        void Flush(Pile[] piles, Camera cam, ShadowCastingMode shadows)
        {
            for (int i = 0; i < piles.Length; i++) if (piles[i] != null && piles[i].Count > 0) Send(piles[i], i, cam, shadows);
        }

        void Send(Pile p, int slot, Camera cam, ShadowCastingMode shadows)
        {
            var how = new RenderParams(material)
            {
                layer = gameObject.layer,
                shadowCastingMode = shadows,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 2000f), // the chunks were culled already
            };
            Graphics.RenderMeshInstanced(how, MeshOf(slot), 0, p.At, p.Count);
            p.Count = 0;
        }
    }
}
