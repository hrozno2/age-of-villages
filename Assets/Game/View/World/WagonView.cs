using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Loop-shop round: each town's supply wagon on the road, the <see cref="PlaceholderModels.SupplyWagonMesh"/> in its
    /// team's colour, eased toward its sim position and turned the way it drives. Added to the match runner by
    /// <see cref="SupplyMoment"/>.
    /// </summary>
    public sealed class WagonView : MonoBehaviour
    {
        MatchRunner runner;
        readonly Dictionary<int, Transform> carts = new Dictionary<int, Transform>();
        readonly List<int> stale = new List<int>();
        readonly HashSet<int> seen = new HashSet<int>();

        /// <summary>How many wagons are shown (for tests).</summary>
        public int Shown { get { return carts.Count; } }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnEnable() { if (runner != null) runner.MatchStarted += Clear; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Clear; }

        // A new match (Play again, a load): the wagons are made again where they stand, not eased over from where the
        // last match had them (ids repeat across matches, possibly for the other side's wagon).
        void Clear()
        {
            foreach (var kv in carts) if (kv.Value != null) Destroy(kv.Value.gameObject);
            carts.Clear();
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            seen.Clear();
            if (m != null && m.State.Shop != null && m.Defs.shopLoop != null && m.Defs.shopLoop.wagon != null)
            {
                float step = Time.deltaTime * (m.Defs.shopLoop.wagon.speed / (float)Geo.Tile) * 10f * 1.5f;
                var all = m.State.Shop.Players;
                for (int p = 0; p < all.Length; p++)
                {
                    var cart = all[p].Wagon.Cart;
                    if (cart == null) continue;
                    seen.Add(cart.Id);
                    var target = WorldGround.On(WorldSpace.FromMilli(cart.Pos));
                    if (!carts.TryGetValue(cart.Id, out var t) || t == null)
                    {
                        t = Make(p);
                        t.position = target;
                        carts[cart.Id] = t;
                    }
                    var dir = target - t.position;
                    if (dir.sqrMagnitude > 9f) t.position = target;
                    else t.position = Vector3.MoveTowards(t.position, target, Mathf.Max(step, dir.magnitude * 0.2f));
                    if (dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)), 0.25f);
                }
            }
            stale.Clear();
            foreach (var kv in carts) if (!seen.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (var id in stale)
            {
                if (carts[id] != null) Destroy(carts[id].gameObject);
                carts.Remove(id);
            }
        }

        Transform Make(int owner)
        {
            var go = new GameObject("Supply wagon");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PlaceholderModels.SupplyWagonMesh(owner);
            go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (var kv in carts) if (kv.Value != null) Destroy(kv.Value.gameObject);
            carts.Clear();
        }
    }
}
