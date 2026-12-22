using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's hawks (<see cref="HouseRuleState.Hawks"/>), in the sky: a small bird circling high over the spot it
    /// watches, its tail in its town's colour. Its own side always sees it; the other side only where it has sight.
    /// One pooled mesh each, at most <see cref="Most"/>; nothing is made in a match without hawks. Added by <see cref="HouseRulesView"/>.
    /// </summary>
    public sealed class HawkView : MonoBehaviour
    {
        public const int Most = 40;
        const float Height = 2.8f, Radius = 1.3f, Turn = 0.9f, Size = 1.4f;

        MatchRunner runner;
        readonly List<Transform> birds = new List<Transform>();
        readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        int shown;

        /// <summary>Hawks drawn now, for tests.</summary>
        public int Shown { get { return shown; } }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnDestroy()
        {
            foreach (var m in meshes.Values) if (m != null) Destroy(m);
            for (int i = 0; i < birds.Count; i++) if (birds[i] != null) Destroy(birds[i].gameObject);
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var hawks = m.State.HouseRules.Hawks;
            if (hawks.Count == 0 && shown == 0) return;
            int n = 0;
            float now = ViewClock.Time;
            for (int i = 0; i < hawks.Count && n < Most; i++)
            {
                var h = hawks[i];
                var at = WorldSpace.FromMilli(h.Pos);
                if (!HudArt.Friend(h.Owner, runner.HumanPlayer) && !FogOfWar.Sees(at)) continue;
                // Each circles its own way round, starting where its spot puts it, so a flock does not move as one.
                float dir = i % 2 == 0 ? 1f : -1f, a = now * Turn * dir + h.Pos.X * 0.0007f + h.Pos.Y * 0.0011f;
                var c = new Vector3(at.x + Mathf.Cos(a) * Radius, WorldGround.Height(at.x, at.z) + Height + 0.25f * Mathf.Sin(now * 1.7f + i), at.z + Mathf.Sin(a) * Radius);
                var t = Bird(n++, h.Owner);
                t.localPosition = c;
                t.localScale = Vector3.one * Size;
                float heading = Mathf.Atan2(-Mathf.Sin(a) * dir, Mathf.Cos(a) * dir) * Mathf.Rad2Deg;
                t.localRotation = Quaternion.Euler(0f, heading, dir * 24f + 8f * Mathf.Sin(now * 9f + i)); // banked into the turn, rocking a little
            }
            for (int i = n; i < shown; i++) birds[i].gameObject.SetActive(false);
            shown = n;
        }

        Transform Bird(int index, int owner)
        {
            while (birds.Count <= index)
            {
                var go = new GameObject("Hawk");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().TravelMaterial;
                go.SetActive(false);
                birds.Add(go.transform);
            }
            var t = birds[index];
            var mf = t.GetComponent<MeshFilter>();
            var mesh = MeshOf(owner);
            if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            return t;
        }

        // A hawk with its wings spread: a dark body along +z, broad swept wings, and a fanned tail in the town's colour.
        Mesh MeshOf(int owner)
        {
            if (meshes.TryGetValue(owner, out var mesh)) return mesh;
            var k = new MeshKit();
            k.Blob(Vector3.zero, new Vector3(0.09f, 0.08f, 0.26f), 7, 4, Swatch.TimberDark);
            k.Blob(new Vector3(0f, 0.03f, 0.25f), new Vector3(0.065f, 0.065f, 0.075f), 6, 3, Swatch.Leather);
            k.Blob(new Vector3(0f, 0.02f, 0.33f), new Vector3(0.02f, 0.02f, 0.04f), 4, 2, Swatch.Hay);
            for (int side = -1; side <= 1; side += 2)
            {
                var root0 = new Vector3(side * 0.06f, 0.02f, 0.1f); var root1 = new Vector3(side * 0.06f, 0.02f, -0.1f);
                var tip = new Vector3(side * 0.62f, 0.08f, -0.14f); var elbow = new Vector3(side * 0.34f, 0.05f, 0.08f);
                Both(k, root0, elbow, root1, Swatch.Leather);
                Both(k, elbow, tip, root1, Swatch.TimberDark);
            }
            var tail = Swatches.Team(owner);
            Both(k, new Vector3(0f, 0f, -0.2f), new Vector3(0.14f, 0f, -0.42f), new Vector3(-0.14f, 0f, -0.42f), tail);
            mesh = k.ToMesh("Hawk " + owner);
            meshes[owner] = mesh;
            return mesh;
        }

        static void Both(MeshKit k, Vector3 a, Vector3 b, Vector3 c, Swatch s) { k.Tri(a, b, c, s); k.Tri(a, c, b, s); }
    }
}
