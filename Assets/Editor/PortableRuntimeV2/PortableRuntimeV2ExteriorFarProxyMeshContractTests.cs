using System.Reflection;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    public class PortableRuntimeV2ExteriorFarProxyMeshContractTests
    {
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            for (int i = ownedMeshes.Count - 1; i >= 0; i--)
            {
                if (ownedMeshes[i] != null)
                    Object.DestroyImmediate(ownedMeshes[i]);
            }

            ownedMeshes.Clear();
        }

        [Test]
        public void BuildsOneSubmeshAndPreservesVerticesBoundsTrianglesAndWinding()
        {
            Mesh source = MakeTwoSubmeshSource();
            Color32[] colors =
            {
                new Color32(210, 90, 45, 255),
                new Color32(35, 130, 190, 255),
            };
            int[] expectedIndices = Combine(source.GetTriangles(0, true), source.GetTriangles(1, true));
            Vector3[] expectedVertices = source.vertices;
            Bounds expectedBounds = source.bounds;

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(source, colors);

            Assert.IsTrue(result.Succeeded, result.FailureDetail);
            Assert.AreEqual(PortableRuntimeV2ExteriorFarProxyMeshFailure.None, result.Failure);
            Assert.IsNotNull(result.Mesh);
            ownedMeshes.Add(result.Mesh);
            Assert.AreEqual(1, result.Mesh.subMeshCount);
            Assert.AreEqual(MeshTopology.Triangles, result.Mesh.GetTopology(0));
            Assert.AreEqual(expectedVertices.Length, result.Mesh.vertexCount);
            Assert.AreEqual(1, result.ProxySubmeshCount);
            Assert.AreEqual(expectedIndices.Length, result.SourceIndexCount);
            Assert.AreEqual(expectedIndices.Length, result.ProxyIndexCount);
            Assert.AreEqual(expectedIndices.Length / 3, result.SourceTriangleCount);
            Assert.AreEqual(result.SourceTriangleCount, result.ProxyTriangleCount);
            CollectionAssert.AreEqual(expectedVertices, result.Mesh.vertices);
            CollectionAssert.AreEqual(expectedIndices, result.Mesh.GetTriangles(0, true));
            AssertBoundsEqual(expectedBounds, result.Mesh.bounds);
            AssertBoundsEqual(expectedBounds, result.PreservedBounds);
            Assert.Greater(result.EstimatedProxyMeshBytes, 0L);
        }

        [Test]
        public void AlternateFirstCollapseKeepsDefaultOrderingAndCanSelectAnotherSafeEdge()
        {
            Vector3[] vertices =
            {
                Vector3.zero,
                new Vector3(0f, 0f, -3f),
                new Vector3(-2f, 0f, -2f),
                new Vector3(-3f, 0f, 0f),
                new Vector3(-2f, 0f, 2f),
                new Vector3(0f, 0f, 3f),
                new Vector3(2f, 0f, 2f),
                new Vector3(3f, 0f, 0f),
            };
            int[] indices = new int[7 * 3];
            for (int triangle = 0; triangle < 7; triangle++)
            {
                indices[triangle * 3] = 0;
                indices[triangle * 3 + 1] = triangle + 1;
                indices[triangle * 3 + 2] = (triangle + 1) % 7 + 1;
            }

            Vector3[] normals = new Vector3[vertices.Length];
            Color32[] colors = new Color32[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                normals[i] = Vector3.up;
                colors[i] = new Color32(255, 255, 255, 255);
            }
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            for (int i = 1; i < vertices.Length; i++)
                bounds.Encapsulate(vertices[i]);

            PortableRuntimeV2FarMeshSimplificationResult defaultOrder =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, colors, indices, bounds,
                    0.85f, 1f, 0, 1, null, 0);
            PortableRuntimeV2FarMeshSimplificationResult explicitDefault =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, colors, indices, bounds,
                    0.85f, 1f, 0, 1, null);
            PortableRuntimeV2FarMeshSimplificationResult alternateFirstEdge =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, colors, indices, bounds,
                    0.85f, 1f, 0, 1, null, 1);
            PortableRuntimeV2FarMeshSimplificationResult roundedTargetWithoutReduction =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, colors, indices, bounds,
                    0.975f, 1f, 0, 1, null);
            PortableRuntimeV2FarMeshSimplificationResult roundedTargetWithRequiredReduction =
                PortableRuntimeV2FarMeshSimplifier.SimplifyConservativelyData(
                    vertices, normals, colors, indices, bounds,
                    0.975f, 1f, 0, 1, null, 1, 1);

            Assert.AreEqual(1, defaultOrder.EdgeCollapses);
            Assert.AreEqual(6, defaultOrder.Indices.Length / 3);
            Assert.AreEqual(defaultOrder.EdgeCollapses, explicitDefault.EdgeCollapses);
            CollectionAssert.AreEqual(defaultOrder.Vertices, explicitDefault.Vertices,
                "The default overload must preserve the original deterministic edge ordering.");
            Assert.AreEqual(1, alternateFirstEdge.EdgeCollapses);
            Assert.AreEqual(6, alternateFirstEdge.Indices.Length / 3);
            Assert.AreEqual(bounds, alternateFirstEdge.Bounds);
            CollectionAssert.AreNotEqual(defaultOrder.Vertices, alternateFirstEdge.Vertices,
                "A nonzero offset must be able to select a different topology-valid collapse.");
            Assert.AreEqual(7, roundedTargetWithoutReduction.TargetTriangles);
            Assert.AreEqual(0, roundedTargetWithoutReduction.EdgeCollapses,
                "The default simplifier should retain its existing behavior when the ratio rounds up to the source count.");
            Assert.AreEqual(7, roundedTargetWithRequiredReduction.TargetTriangles,
                "The recorded ratio target remains the unchanged rounded target.");
            Assert.AreEqual(1, roundedTargetWithRequiredReduction.EdgeCollapses,
                "The bounded fallback may attempt the required strict reduction even when ceil(targetRatio) equals the source count.");
            Assert.Less(roundedTargetWithRequiredReduction.Indices.Length / 3, 7);
            Assert.AreEqual(0, roundedTargetWithRequiredReduction.TargetTriangleOverrun);
            Assert.AreEqual(0.975f, roundedTargetWithRequiredReduction.TargetTriangleRatio);
            Assert.AreEqual(bounds, roundedTargetWithRequiredReduction.Bounds);
        }

        [Test]
        public void ExactGeometryFarMergeRequiresSmallMultiSubmeshSourceAndExactRecord()
        {
            Mesh source = MakeTwoSubmeshSource();
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult proxyBuild =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    new[]
                    {
                        new Color32(210, 90, 45, 255),
                        new Color32(35, 130, 190, 255),
                    });
            Assert.IsTrue(proxyBuild.Succeeded, proxyBuild.FailureDetail);
            Mesh proxy = proxyBuild.Mesh;
            ownedMeshes.Add(proxy);
            Mesh candidate = Object.Instantiate(proxy);
            ownedMeshes.Add(candidate);

            System.Type cookerType = typeof(PortableRuntimeV2RuntimeCookerPoc);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            MethodInfo canUse = cookerType.GetMethod("CanUseExactGeometryFarMaterialMerge", flags);
            MethodInfo tryCanUse = cookerType.GetMethod("TryCanUseExactGeometryFarMaterialMerge", flags);
            MethodInfo computeHash = cookerType.GetMethod("ComputeMeshHash", flags);
            MethodInfo captureRecord = cookerType.GetMethod("CaptureFarRecord", flags);
            MethodInfo serializeRecord = cookerType.GetMethod("SerializeFarRecord", flags);
            MethodInfo deserializeRecord = cookerType.GetMethod("TryDeserializeFarRecord", flags);
            MethodInfo validateRecord = cookerType.GetMethod("IsExactGeometryFarMaterialMergeRecord", flags);
            Assert.IsNotNull(canUse);
            Assert.IsNotNull(tryCanUse);
            Assert.IsNotNull(computeHash);
            Assert.IsNotNull(captureRecord);
            Assert.IsNotNull(serializeRecord);
            Assert.IsNotNull(deserializeRecord);
            Assert.IsNotNull(validateRecord);

            Assert.IsTrue((bool)canUse.Invoke(null, new object[] { source, proxy, null, 2 }));
            Assert.IsTrue((bool)canUse.Invoke(null, new object[] { source, proxy, null, 1 }),
                "A single resolved archive is eligible when exact geometry lets multiple nonempty submeshes collapse to one FAR submission.");
            Assert.IsFalse((bool)canUse.Invoke(null, new object[] { source, proxy, null, 0 }),
                "Exact geometry must still have at least one resolved source archive.");
            object[] rejectionArgs = { source, proxy, null, 0, null };
            Assert.IsFalse((bool)tryCanUse.Invoke(null, rejectionArgs));
            Assert.AreEqual("no-resolved-texture-archive", rejectionArgs[4],
                "Exact-merge rejection diagnostics must identify the failed archive gate.");
            Assert.IsFalse((bool)canUse.Invoke(null, new object[] { source, proxy, proxy, 2 }));

            ulong sourceHash = (ulong)computeHash.Invoke(null, new object[] { proxy });
            int proxyTriangles = (int)(proxy.GetIndexCount(0) / 3);
            object record = captureRecord.Invoke(null, new object[]
            {
                candidate, sourceHash, 0, 0, proxyTriangles, 0, 0f, 1f,
            });
            byte[] serializedRecord = (byte[])serializeRecord.Invoke(null, new[] { record });
            object[] deserializeArgs = { serializedRecord, null };
            Assert.IsTrue((bool)deserializeRecord.Invoke(null, deserializeArgs));
            record = deserializeArgs[1];
            object[] validationArgs =
            {
                record, source, proxy, null, candidate, 1, sourceHash, sourceHash,
            };
            Assert.IsTrue((bool)validateRecord.Invoke(null, validationArgs));

            FieldInfo targetRatio = record.GetType().GetField("TargetTriangleRatio", BindingFlags.Instance | BindingFlags.Public);
            Assert.IsNotNull(targetRatio);
            targetRatio.SetValue(record, 0.975f);
            Assert.IsFalse((bool)validateRecord.Invoke(null, validationArgs),
                "A reduced-geometry ratio cannot masquerade as an exact-geometry record.");
            targetRatio.SetValue(record, 1f);

            validationArgs[7] = sourceHash ^ 1UL;
            Assert.IsFalse((bool)validateRecord.Invoke(null, validationArgs),
                "A cache candidate with a source-mismatched hash must remain rejected.");

            Mesh capSource = MakeTwoSubmeshSourceWithTriangles(27, 27);
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult capProxy =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    capSource,
                    new[]
                    {
                        new Color32(210, 90, 45, 255),
                        new Color32(35, 130, 190, 255),
                    });
            Assert.IsTrue(capProxy.Succeeded, capProxy.FailureDetail);
            ownedMeshes.Add(capProxy.Mesh);
            Assert.IsTrue((bool)canUse.Invoke(null,
                new object[] { capSource, capProxy.Mesh, null, 2 }),
                "The evidence-bounded exact path includes the 54-triangle edge of its cap.");

            Mesh overCapSource = MakeTwoSubmeshSourceWithTriangles(28, 27);
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult overCapProxy =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    overCapSource,
                    new[]
                    {
                        new Color32(210, 90, 45, 255),
                        new Color32(35, 130, 190, 255),
                    });
            Assert.IsTrue(overCapProxy.Succeeded, overCapProxy.FailureDetail);
            ownedMeshes.Add(overCapProxy.Mesh);
            Assert.IsFalse((bool)canUse.Invoke(null,
                new object[] { overCapSource, overCapProxy.Mesh, null, 2 }),
                "The exact path must stay bounded above 54 triangles.");
        }

        [Test]
        public void AssignsSuppliedColorToEveryVertexUsedByItsSourceSubmesh()
        {
            Mesh source = MakeTwoSubmeshSource();
            Color32 first = new Color32(240, 30, 20, 255);
            Color32 second = new Color32(10, 40, 230, 255);

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    new[] { first, second });

            Assert.IsTrue(result.Succeeded, result.FailureDetail);
            ownedMeshes.Add(result.Mesh);
            Color32[] actual = result.Mesh.colors32;
            Assert.AreEqual(source.vertexCount, actual.Length);
            CollectionAssert.AreEqual(
                new[] { first, first, first, second, second, second },
                actual);
        }

        [Test]
        public void RejectsVertexSharedAcrossSubmeshesWhenSuppliedColorsConflict()
        {
            Mesh source = MakeSharedVertexSource();

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult result =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    new[]
                    {
                        new Color32(255, 0, 0, 255),
                        new Color32(0, 0, 255, 255),
                    });

            Assert.IsFalse(result.Succeeded);
            Assert.IsNull(result.Mesh);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.ConflictingSubmeshVertexColors,
                result.Failure);
        }

        [Test]
        public void RejectsSourceWhenVertexCapOrColorCountIsInvalid()
        {
            Mesh source = MakeTwoSubmeshSource();
            Color32[] colors =
            {
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
            };

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult capResult =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    colors,
                    new PortableRuntimeV2ExteriorFarProxyMeshLimits(5, 2, 6));

            Assert.IsFalse(capResult.Succeeded);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.VertexLimitExceeded,
                capResult.Failure);

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult colorsResult =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    new[] { colors[0] });

            Assert.IsFalse(colorsResult.Succeeded);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.SubmeshColorCountMismatch,
                colorsResult.Failure);

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult alphaResult =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    source,
                    new[]
                    {
                        new Color32(255, 255, 255, 254),
                        colors[1],
                    });
            Assert.IsFalse(alphaResult.Succeeded);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.NonOpaqueSubmeshColor,
                alphaResult.Failure);
        }

        [Test]
        public void RejectsUnreadableAndNonTriangleSources()
        {
            Mesh unreadable = MakeTwoSubmeshSource();
            unreadable.UploadMeshData(true);
            PortableRuntimeV2ExteriorFarProxyMeshBuildResult unreadableResult =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    unreadable,
                    new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
            Assert.IsFalse(unreadableResult.Succeeded);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.SourceNotReadable,
                unreadableResult.Failure);
            Object.DestroyImmediate(unreadable);
            ownedMeshes.Remove(unreadable);

            Mesh lineMesh = new Mesh();
            ownedMeshes.Add(lineMesh);
            lineMesh.vertices = new[] { Vector3.zero, Vector3.right };
            lineMesh.normals = new[] { Vector3.up, Vector3.up };
            lineMesh.subMeshCount = 1;
            lineMesh.SetIndices(new[] { 0, 1 }, MeshTopology.Lines, 0);

            PortableRuntimeV2ExteriorFarProxyMeshBuildResult topologyResult =
                PortableRuntimeV2ExteriorFarProxyMeshBuilder.Build(
                    lineMesh,
                    new[] { new Color32(255, 255, 255, 255) });
            Assert.IsFalse(topologyResult.Succeeded);
            Assert.AreEqual(
                PortableRuntimeV2ExteriorFarProxyMeshFailure.UnsupportedTopology,
                topologyResult.Failure);
        }

        private Mesh MakeTwoSubmeshSource()
        {
            Mesh mesh = new Mesh();
            ownedMeshes.Add(mesh);
            mesh.name = "FarProxyContractSource";
            mesh.vertices = new[]
            {
                new Vector3(-2f, 0f, -1f),
                new Vector3(-1f, 0f, 1f),
                new Vector3(0f, 0f, -1f),
                new Vector3(1f, 0f, -1f),
                new Vector3(2f, 0f, 1f),
                new Vector3(3f, 0f, -1f),
            };
            mesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up,
                Vector3.up, Vector3.up, Vector3.up,
            };
            mesh.uv = new[]
            {
                Vector2.zero, Vector2.up, Vector2.right,
                Vector2.zero, Vector2.up, Vector2.right,
            };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            // Deliberately reverse this triangle's winding to prove the builder
            // concatenates exact indices instead of recalculating orientation.
            mesh.SetTriangles(new[] { 3, 5, 4 }, 1, false);
            mesh.bounds = new Bounds(new Vector3(0.5f, 2f, 0f), new Vector3(9f, 8f, 7f));
            return mesh;
        }

        private Mesh MakeTwoSubmeshSourceWithTriangles(int firstSubmeshTriangles, int secondSubmeshTriangles)
        {
            Mesh mesh = new Mesh();
            ownedMeshes.Add(mesh);
            mesh.name = "FarProxyBoundedTriangleSource";

            int totalTriangles = firstSubmeshTriangles + secondSubmeshTriangles;
            Vector3[] vertices = new Vector3[totalTriangles * 3];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] first = new int[firstSubmeshTriangles * 3];
            int[] second = new int[secondSubmeshTriangles * 3];
            for (int triangle = 0; triangle < totalTriangles; triangle++)
            {
                int vertex = triangle * 3;
                float x = triangle * 2f;
                vertices[vertex] = new Vector3(x, 0f, 0f);
                vertices[vertex + 1] = new Vector3(x + 1f, 0f, 0f);
                vertices[vertex + 2] = new Vector3(x, 1f, 0f);
                normals[vertex] = Vector3.forward;
                normals[vertex + 1] = Vector3.forward;
                normals[vertex + 2] = Vector3.forward;

                int[] destination = triangle < firstSubmeshTriangles ? first : second;
                int destinationTriangle = triangle < firstSubmeshTriangles
                    ? triangle
                    : triangle - firstSubmeshTriangles;
                destination[destinationTriangle * 3] = vertex;
                destination[destinationTriangle * 3 + 1] = vertex + 1;
                destination[destinationTriangle * 3 + 2] = vertex + 2;
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(first, 0, false);
            mesh.SetTriangles(second, 1, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh MakeSharedVertexSource()
        {
            Mesh mesh = new Mesh();
            ownedMeshes.Add(mesh);
            mesh.name = "FarProxySharedVertexSource";
            mesh.vertices = new[]
            {
                Vector3.zero,
                Vector3.right,
                Vector3.up,
            };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward };
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0, false);
            mesh.SetTriangles(new[] { 0, 2, 1 }, 1, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int[] Combine(int[] first, int[] second)
        {
            int[] combined = new int[first.Length + second.Length];
            first.CopyTo(combined, 0);
            second.CopyTo(combined, first.Length);
            return combined;
        }

        private static void AssertBoundsEqual(Bounds expected, Bounds actual)
        {
            Assert.AreEqual(expected.center, actual.center);
            Assert.AreEqual(expected.size, actual.size);
        }
    }
}
