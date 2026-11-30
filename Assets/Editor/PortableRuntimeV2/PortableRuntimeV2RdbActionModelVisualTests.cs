using System;
using System.Linq;
using DaggerfallWorkshop.PortableRuntimeV2;
using NUnit.Framework;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2RdbActionModelVisualTests
    {
        Mesh source;
        [SetUp] public void Setup()
        {
            source = new Mesh();
            source.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.one };
            source.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray();
            source.uv = new[] { Vector2.zero, Vector2.right * 3, Vector2.up * 2, Vector2.one };
            source.subMeshCount = 2;
            source.SetTriangles(new[] { 0, 1, 2 }, 0);
            source.SetTriangles(new[] { 1, 3, 2 }, 1);
            source.RecalculateBounds();
        }
        [TearDown] public void Cleanup() { UnityEngine.Object.DestroyImmediate(source); }

        [Test] public void ConsolidationPreservesEveryCornerAndRepeatUV()
        {
            Mesh result;
            Assert.IsTrue(PortableRuntimeV2RdbActionModelVisual.TryBuildMesh(source, new[] { 0, 0 }, new[] { 2, 7 }, 1, out result));
            try
            {
                Assert.AreEqual(source.bounds, result.bounds);
                Assert.AreEqual(6, result.triangles.Length);
                Assert.AreEqual(6, result.vertexCount); // Shared corners split only for selectors.
                var selectors = new System.Collections.Generic.List<Vector4>(); result.GetUVs(1, selectors);
                int cursor = 0;
                for (int s = 0; s < 2; s++) foreach (int old in source.GetTriangles(s))
                {
                    int next = result.triangles[cursor++];
                    Assert.AreEqual(source.vertices[old], result.vertices[next]);
                    Assert.AreEqual(source.normals[old], result.normals[next]);
                    Assert.AreEqual(source.uv[old], result.uv[next]);
                    Assert.AreEqual(s == 0 ? 2 : 7, selectors[next].x);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(result); }
        }

        [Test] public void EqualSelectorDoesNotDuplicateSharedCorners()
        {
            Mesh result;
            Assert.IsTrue(PortableRuntimeV2RdbActionModelVisual.TryBuildMesh(source, new[] { 0, 0 }, new[] { 3, 3 }, 1, out result));
            try { Assert.AreEqual(4, result.vertexCount); Assert.AreEqual(source.vertices, result.vertices); }
            finally { UnityEngine.Object.DestroyImmediate(result); }
        }

        [TestCase(0, -1)] [TestCase(2, 0)] [TestCase(1, 2)]
        public void InvalidOrNonreducingMappingFallsBackWithoutChangingSource(int groupCount, int selector)
        {
            string before = PortableRuntimeV2RdbActionModelVisual.Digest(source); Mesh result;
            int secondGroup = selector == 2 ? 1 : 0;
            Assert.IsFalse(PortableRuntimeV2RdbActionModelVisual.TryBuildMesh(source, new[] { 0, secondGroup }, new[] { selector, selector }, groupCount, out result));
            Assert.IsNull(result); Assert.AreEqual(before, PortableRuntimeV2RdbActionModelVisual.Digest(source));
        }

        [Test] public void UnscopedObjectCannotAcquireActionVisualOrAlterCollider()
        {
            var go = new GameObject("Unscoped action visual test");
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = source;
                var renderer = go.AddComponent<MeshRenderer>();
                var collider = go.AddComponent<MeshCollider>(); collider.sharedMesh = source;
                var action = go.AddComponent<DaggerfallAction>(); action.LoadID = 123;
                var components = go.GetComponents<Component>();
                var materials = renderer.sharedMaterials;
                Assert.IsFalse(PortableRuntimeV2RdbActionModelVisual.IsScopedSource(go));
                PortableRuntimeV2RdbActionModelVisual.TryAttach(go, 61032);
                Assert.AreEqual(components, go.GetComponents<Component>());
                Assert.AreSame(source, collider.sharedMesh); Assert.AreSame(source, go.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreEqual(123, action.LoadID); Assert.AreEqual(materials, renderer.sharedMaterials);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test] public void PayloadHashDetectsChangedSliceAndMip()
        {
            var array = new Texture2DArray(2, 2, 2, TextureFormat.RGBA32, true, false);
            try
            {
                for (int s = 0; s < 2; s++) for (int m = 0; m < 2; m++) array.SetPixels32(Enumerable.Repeat(new Color32(1, 2, 3, 4), m == 0 ? 4 : 1).ToArray(), s, m);
                array.Apply(false, false); string before = PortableRuntimeV2RdbActionModelVisual.PayloadDigest(array);
                array.SetPixels32(new[] { new Color32(1, 2, 9, 4) }, 1, 1); array.Apply(false, false);
                Assert.AreNotEqual(before, PortableRuntimeV2RdbActionModelVisual.PayloadDigest(array));
            }
            finally { UnityEngine.Object.DestroyImmediate(array); }
        }
    }
}
