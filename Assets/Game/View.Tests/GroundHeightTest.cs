using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Feet stand on what is drawn: over the railway and the bridges the ground's height is the top of the bank and of the planks.
    public class GroundHeightTest
    {
        [UnityTest]
        public IEnumerator TheTrailsCrossTheRailwayOnTopOfItsBank([Values(MapLayout.Badlands, MapLayout.BitterFlats)] MapLayout layout)
        {
            yield return MatchScene.Load(layout); yield return SimWait.SceneStarted();
            var s = Object.FindAnyObjectByType<MatchRunner>().Match.State;
            var railway = Solid("Railway");
            var crossings = TrainSystem.Crossings(s);
            Assert.AreEqual(s.Map.Lanes.Length, crossings.Count);
            foreach (var c in crossings)
            {
                TrainSystem.Project(s, c, out long along, out _);
                for (int across = -800; across <= 800; across += 100) Compare(railway, WorldSpace.FromMilli(TrainSystem.PointAt(s, along, across)));
            }
        }

        [UnityTest]
        public IEnumerator ABridgeCarriesFeetOnItsPlanks()
        {
            yield return MatchScene.Load(MapLayout.Splitwater); yield return SimWait.SceneStarted();
            var planks = Solid("Terrain tints");
            int bridges = 0;
            foreach (var c in Object.FindAnyObjectByType<MatchRunner>().Match.State.Map.Features.Crossings)
                if (c.Bridge) { Compare(planks, WorldSpace.TileCenter(c.Centre), 0.05f); bridges++; }
            Assert.Greater(bridges, 0);
        }

        static void Compare(MeshCollider drawn, Vector3 at, float within = 0.15f)
        {
            Assert.IsTrue(drawn.Raycast(new Ray(at + Vector3.up * 2f, Vector3.down), out var hit, 4f), "it is drawn at " + at);
            Assert.AreEqual(hit.point.y, WorldGround.Height(at.x, at.z), within, "at " + at);
        }

        // The drawn mesh as a solid thing (its own data can no longer be read once it is on the graphics card).
        static MeshCollider Solid(string name)
        {
            var drawn = GameObject.Find(name);
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
#if UNITY_EDITOR
            using (var read = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(drawn.GetComponent<MeshFilter>().sharedMesh))
            {
                var corners = new NativeArray<Vector3>(read[0].vertexCount, Allocator.Temp);
                var triangles = new NativeArray<int>(read[0].GetSubMesh(0).indexCount, Allocator.Temp);
                read[0].GetVertices(corners);
                read[0].GetIndices(triangles, 0);
                mesh.SetVertices(corners);
                mesh.SetIndices(triangles, MeshTopology.Triangles, 0);
            }
#endif
            var solid = drawn.AddComponent<MeshCollider>();
            solid.sharedMesh = mesh;
            return solid;
        }
    }
}
