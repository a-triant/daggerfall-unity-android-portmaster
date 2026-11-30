#if UNITY_EDITOR
using System.IO;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using NUnit.Framework;

namespace DaggerfallWorkshop
{
    public sealed class PortableRuntimeV2FaceUVDeterminismContractTests
    {
        private const int OutputPointIndex = 2;

        private static readonly Phase100Target[] Targets =
        {
            new Phase100Target(9841, 306, 4, 8, 7, 169, 0,
                -200f, -193f, -256f, 0f, -0.70703125f, -0.70703125f, 32f, 0f, 4),
            new Phase100Target(9828, 301, 4, 8, 7, 169, 0,
                -200f, -193f, -256f, 0f, -0.70703125f, -0.70703125f, 32f, 0f, 4),
            new Phase100Target(8096, 214, 6, 5, 7, 0, 74,
                256f, -129f, 320f, -0.4453125f, 0.89453125f, 0f, 63.9375f, 1.5f, 4),
            new Phase100Target(8100, 128, 2, 0, 7, 112, 1,
                64f, -129f, -192f, 0f, 0f, -1f, 63.9375f, 0f, 5),
            new Phase100Target(7545, 759, 7, 0, 8, 79, 0,
                192f, -129f, 192f, 0f, 0f, 1f, 6.5625f, 0f, 3),
            new Phase100Target(7626, 135, 0, 0, 7, 74, 0,
                -192f, 0f, -64f, -1f, 0f, 0f, 63.9375f, 128f, 4),
        };

        [Test]
        public void Phase100AndroidDivergencesPreserveEditorUVAndSourceGeometry()
        {
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || string.IsNullOrEmpty(dfUnity.Arena2Path))
                Assert.Ignore("Daggerfall Unity has no configured Arena2 path.");

            string archivePath = Path.Combine(dfUnity.Arena2Path, Arch3dFile.Filename);
            if (!File.Exists(archivePath))
                Assert.Ignore("ARCH3D.BSA is unavailable at " + archivePath);

            Arch3dFile arch3d = new Arch3dFile(archivePath, FileUsage.UseMemory, true);
            Assert.That(arch3d.Count, Is.GreaterThan(Targets[0].RecordIndex));

            for (int i = 0; i < Targets.Length; i++)
            {
                Phase100Target target = Targets[i];
                DFMesh mesh = arch3d.GetMesh(target.RecordIndex);
                Assert.That(mesh.ObjectId, Is.EqualTo(target.ModelId), target.Label);
                Assert.That(mesh.SubMeshes, Is.Not.Null, target.Label);
                Assert.That(mesh.SubMeshes.Length, Is.EqualTo(target.SubmeshCount), target.Label);

                DFMesh.DFSubMesh submesh = mesh.SubMeshes[target.SubmeshIndex];
                Assert.That(submesh.TextureArchive, Is.EqualTo(target.TextureArchive), target.Label);
                Assert.That(submesh.TextureRecord, Is.EqualTo(target.TextureRecord), target.Label);
                DFMesh.DFPlane plane = submesh.Planes[target.PlaneIndex];
                Assert.That(plane.UVGenerationMethod,
                    Is.EqualTo(DFMesh.UVGenerationMethods.ModifiedMatrixGenerator), target.Label);
                Assert.That(plane.Points, Is.Not.Null, target.Label);
                Assert.That(plane.Points.Length, Is.EqualTo(target.PlanePointCount), target.Label);

                DFMesh.DFPoint point = plane.Points[OutputPointIndex];
                Assert.That(point.X, Is.EqualTo(target.X), target.Label + " X");
                Assert.That(point.Y, Is.EqualTo(target.Y), target.Label + " Y");
                Assert.That(point.Z, Is.EqualTo(target.Z), target.Label + " Z");
                Assert.That(point.NX, Is.EqualTo(target.NX), target.Label + " normal X");
                Assert.That(point.NY, Is.EqualTo(target.NY), target.Label + " normal Y");
                Assert.That(point.NZ, Is.EqualTo(target.NZ), target.Label + " normal Z");
                Assert.That(point.U, Is.EqualTo(target.U), target.Label + " Editor U");
                Assert.That(point.V, Is.EqualTo(target.V), target.Label + " Editor V");
            }
        }

        private sealed class Phase100Target
        {
            public readonly int RecordIndex;
            public readonly int ModelId;
            public readonly int SubmeshIndex;
            public readonly int PlaneIndex;
            public readonly int SubmeshCount;
            public readonly int TextureArchive;
            public readonly int TextureRecord;
            public readonly float X;
            public readonly float Y;
            public readonly float Z;
            public readonly float NX;
            public readonly float NY;
            public readonly float NZ;
            public readonly float U;
            public readonly float V;
            public readonly int PlanePointCount;

            public string Label { get { return "ARCH3D record " + RecordIndex + " / model " + ModelId; } }

            public Phase100Target(
                int recordIndex,
                int modelId,
                int submeshIndex,
                int planeIndex,
                int submeshCount,
                int textureArchive,
                int textureRecord,
                float x,
                float y,
                float z,
                float nx,
                float ny,
                float nz,
                float u,
                float v,
                int planePointCount)
            {
                RecordIndex = recordIndex;
                ModelId = modelId;
                SubmeshIndex = submeshIndex;
                PlaneIndex = planeIndex;
                SubmeshCount = submeshCount;
                TextureArchive = textureArchive;
                TextureRecord = textureRecord;
                X = x;
                Y = y;
                Z = z;
                NX = nx;
                NY = ny;
                NZ = nz;
                U = u;
                V = v;
                PlanePointCount = planePointCount;
            }
        }
    }
}
#endif
