#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FAR_MESH_STAGE_TRACE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Bounded raw-value trace for the six RMBs whose final stock meshes differ
    /// between Windows Editor and the R36S Android player. This class records
    /// data only while an explicitly armed Editor capture or the diagnostic
    /// Android build is active.
    /// </summary>
    public static class PortableRuntimeV2FarMeshStageTrace
    {
        private const string EditorArmPreference = "PortableRuntimeV2.FarMeshStageTrace.ArmNextAwayLoad";
        private const string EditorOutputPrefix = "far-mesh-stage-trace-editor-";
        private const string PlayerOutputName = "far-mesh-stage-trace-v1.bin";
        private const int FormatVersion = 1;
        private const int StageCount = 5;
        private const ulong FnvOffset = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        private const int StageArch3dDecoded = 1;
        private const int StageMeshReaderLoaded = 2;
        private const int StageCombinerTransformed = 3;
        private const int StageCombinerApplied = 4;
        private const int StageUnityMeshFinal = 5;

        private static readonly string[] TargetBlocks =
        {
            "BOOKAL02.RMB",
            "ALCHAL03.RMB",
            "THIEAL00.RMB",
            "BANKAL02.RMB",
            "CUSTAA00.RMB",
            "PAWNAL00.RMB",
        };

        private static readonly HashSet<string> capturedBlocks =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            [FieldOffset(0)] public float value;
            [FieldOffset(0)] public int bits;
        }

        private sealed class BlockCapture
        {
            public string Name;
            public int BlockIndex;
            public int LayoutX;
            public int LayoutY;
            public int Sequence;
            public long FileOffset;
            public readonly ulong[] StageHashes = new ulong[StageCount + 1];
            public readonly int[] StageRecords = new int[StageCount + 1];

            public BlockCapture()
            {
                for (int i = 0; i < StageHashes.Length; i++)
                    StageHashes[i] = FnvOffset;
            }
        }

        private static FileStream outputStream;
        private static BinaryWriter outputWriter;
        private static BlockCapture activeCapture;
        private static string outputPath;
        private static int nextSequence;
        private static bool traceDisabled;

        public static bool IsCapturing
        {
            get { return activeCapture != null && !traceDisabled; }
        }

        /// <summary>
        /// Arms the Editor-only one-shot trace before loading the Away save.
        /// The Android diagnostic build arms itself through its build define.
        /// </summary>
        public static void ArmForNextEditorCapture()
        {
#if UNITY_EDITOR
            CloseOutput();
            capturedBlocks.Clear();
            nextSequence = 0;
            traceDisabled = false;
            outputPath = null;
            activeCapture = null;
            EditorPrefs.SetBool(EditorArmPreference, true);
#endif
        }

        internal static void BeginBlock(
            string blockName,
            int blockIndex,
            int layoutX,
            int layoutY,
            MeshReader meshReader,
            bool combineRmb)
        {
            if (traceDisabled || activeCapture != null || !IsArmed())
                return;

            string normalizedName = NormalizeBlockName(blockName);
            if (!IsTargetBlock(normalizedName) || capturedBlocks.Contains(normalizedName))
                return;

            try
            {
                EnsureOutput();
                BlockCapture capture = new BlockCapture
                {
                    Name = normalizedName,
                    BlockIndex = blockIndex,
                    LayoutX = layoutX,
                    LayoutY = layoutY,
                    Sequence = nextSequence++,
                    FileOffset = outputWriter.BaseStream.Position,
                };
                activeCapture = capture;

                outputWriter.Write((byte)0x42); // Block begin.
                outputWriter.Write(capture.Name);
                outputWriter.Write(capture.BlockIndex);
                outputWriter.Write(capture.LayoutX);
                outputWriter.Write(capture.LayoutY);
                outputWriter.Write(capture.Sequence);
                outputWriter.Write(Time.frameCount);
                WritePlainFloat(MeshReader.GlobalScale);
                outputWriter.Write(meshReader != null && meshReader.AddMeshTangents);
                outputWriter.Write(meshReader != null && meshReader.AddMeshLightmapUVs);
                outputWriter.Write(combineRmb);
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void RecordDecodedModel(uint modelId, int archiveRecordIndex, DFMesh mesh)
        {
            if (!IsCapturing)
                return;

            try
            {
                BeginStageRecord(StageArch3dDecoded, unchecked((int)modelId));
                WriteStageInt(StageArch3dDecoded, archiveRecordIndex);
                WriteStageInt(StageArch3dDecoded, mesh.ObjectId);
                WriteStageFloat(StageArch3dDecoded, mesh.Radius);
                WriteStageVector(StageArch3dDecoded, mesh.Size.X, mesh.Size.Y, mesh.Size.Z);
                WriteStageVector(StageArch3dDecoded, mesh.Centre.X, mesh.Centre.Y, mesh.Centre.Z);
                WriteStageInt(StageArch3dDecoded, mesh.TotalVertices);
                WriteStageInt(StageArch3dDecoded, mesh.TotalTriangles);

                DFMesh.DFSubMesh[] subMeshes = mesh.SubMeshes;
                WriteStageInt(StageArch3dDecoded, subMeshes == null ? 0 : subMeshes.Length);
                if (subMeshes == null)
                    return;

                for (int subMeshIndex = 0; subMeshIndex < subMeshes.Length; subMeshIndex++)
                {
                    DFMesh.DFSubMesh subMesh = subMeshes[subMeshIndex];
                    WriteStageInt(StageArch3dDecoded, subMesh.TextureArchive);
                    WriteStageInt(StageArch3dDecoded, subMesh.TextureRecord);
                    WriteStageInt(StageArch3dDecoded, subMesh.TotalTriangles);
                    DFMesh.DFPlane[] planes = subMesh.Planes;
                    WriteStageInt(StageArch3dDecoded, planes == null ? 0 : planes.Length);
                    if (planes == null)
                        continue;

                    for (int planeIndex = 0; planeIndex < planes.Length; planeIndex++)
                    {
                        DFMesh.DFPlane plane = planes[planeIndex];
                        WriteStageInt(StageArch3dDecoded, (int)plane.UVGenerationMethod);
                        DFMesh.DFPoint[] points = plane.Points;
                        WriteStageInt(StageArch3dDecoded, points == null ? 0 : points.Length);
                        if (points == null)
                            continue;

                        for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                        {
                            DFMesh.DFPoint point = points[pointIndex];
                            WriteStageVector(StageArch3dDecoded, point.X, point.Y, point.Z);
                            WriteStageVector(StageArch3dDecoded, point.NX, point.NY, point.NZ);
                            WriteStageVector(StageArch3dDecoded, point.U, point.V);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void RecordLoadedModel(
            uint modelId,
            ModelData model,
            MaterialReader materialReader)
        {
            if (!IsCapturing)
                return;

            try
            {
                BeginStageRecord(StageMeshReaderLoaded, unchecked((int)modelId));
                WriteStageInt(StageMeshReaderLoaded, model.Vertices == null ? 0 : model.Vertices.Length);
                WriteStageInt(StageMeshReaderLoaded, model.Normals == null ? 0 : model.Normals.Length);
                WriteStageInt(StageMeshReaderLoaded, model.UVs == null ? 0 : model.UVs.Length);
                WriteStageInt(StageMeshReaderLoaded, model.Indices == null ? 0 : model.Indices.Length);

                ModelData.SubMeshData[] subMeshes = model.SubMeshes;
                WriteStageInt(StageMeshReaderLoaded, subMeshes == null ? 0 : subMeshes.Length);
                if (subMeshes != null)
                {
                    for (int i = 0; i < subMeshes.Length; i++)
                    {
                        ModelData.SubMeshData subMesh = subMeshes[i];
                        WriteStageInt(StageMeshReaderLoaded, subMesh.StartIndex);
                        WriteStageInt(StageMeshReaderLoaded, subMesh.PrimitiveCount);
                        WriteStageInt(StageMeshReaderLoaded, subMesh.TextureArchive);
                        WriteStageInt(StageMeshReaderLoaded, subMesh.TextureRecord);

                        Vector2 recordSize = new Vector2(-1, -1);
                        try
                        {
                            CachedMaterial cachedMaterial;
                            if (materialReader != null && materialReader.GetCachedMaterial(
                                subMesh.TextureArchive,
                                subMesh.TextureRecord,
                                0,
                                out cachedMaterial) &&
                                cachedMaterial.recordSizes != null &&
                                cachedMaterial.recordSizes.Length > 0)
                            {
                                recordSize = cachedMaterial.recordSizes[0];
                            }
                        }
                        catch
                        {
                            // A failed diagnostic lookup is represented by -1 sizes.
                        }

                        WriteStageVector(StageMeshReaderLoaded, recordSize.x, recordSize.y);
                    }
                }

                WriteStageVectorArray(StageMeshReaderLoaded, model.Vertices);
                WriteStageVectorArray(StageMeshReaderLoaded, model.Normals);
                WriteStageVector2Array(StageMeshReaderLoaded, model.UVs);
                WriteStageIntArray(StageMeshReaderLoaded, model.Indices);
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void RecordCombinerSubmesh(
            int modelId,
            int textureKey,
            Matrix4x4 matrix,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs)
        {
            if (!IsCapturing)
                return;

            try
            {
                BeginStageRecord(StageCombinerTransformed, modelId);
                WriteStageInt(StageCombinerTransformed, textureKey);
                for (int i = 0; i < 16; i++)
                    WriteStageFloat(StageCombinerTransformed, matrix[i]);
                int count = vertices == null ? 0 : vertices.Count;
                WriteStageInt(StageCombinerTransformed, count);
                for (int i = 0; i < count; i++)
                {
                    Vector3 position = vertices[i];
                    Vector3 normal = normals[i];
                    Vector2 uv = uvs[i];
                    WriteStageVector(StageCombinerTransformed, position.x, position.y, position.z);
                    WriteStageVector(StageCombinerTransformed, normal.x, normal.y, normal.z);
                    WriteStageVector(StageCombinerTransformed, uv.x, uv.y);
                }
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void RecordCombinedModel(ModelCombiner.CombinedModel model)
        {
            if (!IsCapturing)
                return;

            try
            {
                BeginStageRecord(StageCombinerApplied, -1);
                WriteStageVectorArray(StageCombinerApplied, model.Vertices);
                WriteStageVectorArray(StageCombinerApplied, model.Normals);
                WriteStageVector2Array(StageCombinerApplied, model.UVs);
                WriteStageIntArray(StageCombinerApplied, model.Indices);
                ModelCombiner.SubMesh[] subMeshes = model.SubMeshes;
                WriteStageInt(StageCombinerApplied, subMeshes == null ? 0 : subMeshes.Length);
                if (subMeshes != null)
                {
                    for (int i = 0; i < subMeshes.Length; i++)
                    {
                        WriteStageInt(StageCombinerApplied, subMeshes[i].StartIndex);
                        WriteStageInt(StageCombinerApplied, subMeshes[i].PrimitiveCount);
                        WriteStageInt(StageCombinerApplied, subMeshes[i].TextureArchive);
                        WriteStageInt(StageCombinerApplied, subMeshes[i].TextureRecord);
                    }
                }
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void RecordFinalUnityMesh(Mesh mesh)
        {
            if (!IsCapturing || mesh == null)
                return;

            try
            {
                BeginStageRecord(StageUnityMeshFinal, -1);
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Vector4[] tangents = mesh.tangents;
                Vector2[] uvs = mesh.uv;
                Color[] colors = mesh.colors;
                WriteStageVectorArray(StageUnityMeshFinal, vertices);
                WriteStageVectorArray(StageUnityMeshFinal, normals);
                WriteStageVector4Array(StageUnityMeshFinal, tangents);
                WriteStageVector2Array(StageUnityMeshFinal, uvs);
                WriteStageInt(StageUnityMeshFinal, colors == null ? 0 : colors.Length);
                if (colors != null)
                {
                    for (int i = 0; i < colors.Length; i++)
                        WriteStageVector(StageUnityMeshFinal, colors[i].r, colors[i].g, colors[i].b, colors[i].a);
                }

                Bounds bounds = mesh.bounds;
                WriteStageVector(StageUnityMeshFinal, bounds.center.x, bounds.center.y, bounds.center.z);
                WriteStageVector(StageUnityMeshFinal, bounds.size.x, bounds.size.y, bounds.size.z);
                WriteStageInt(StageUnityMeshFinal, mesh.subMeshCount);
                for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                {
                    WriteStageInt(StageUnityMeshFinal, (int)mesh.GetTopology(subMesh));
                    WriteStageIntArray(StageUnityMeshFinal, mesh.GetTriangles(subMesh));
                }
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        internal static void EndBlock()
        {
            if (!IsCapturing)
                return;

            BlockCapture capture = activeCapture;
            try
            {
                outputWriter.Write((byte)0x45); // Block end.
                for (int stage = 1; stage <= StageCount; stage++)
                {
                    outputWriter.Write(capture.StageRecords[stage]);
                    outputWriter.Write(capture.StageHashes[stage]);
                }
                outputWriter.Flush();
                capturedBlocks.Add(capture.Name);
                activeCapture = null;

                long bytes = outputWriter.BaseStream.Position - capture.FileOffset;
                Debug.Log(
                    "farMeshStageTrace.complete block=" + capture.Name +
                    " record=" + capture.BlockIndex +
                    " layout=" + capture.LayoutX + "," + capture.LayoutY +
                    " sequence=" + capture.Sequence +
                    " bytes=" + bytes +
                    " path=\"" + outputPath + "\"" +
                    " arch3d=" + FormatStage(capture, StageArch3dDecoded) +
                    " meshReader=" + FormatStage(capture, StageMeshReaderLoaded) +
                    " modelCombinerAdd=" + FormatStage(capture, StageCombinerTransformed) +
                    " modelCombinerApply=" + FormatStage(capture, StageCombinerApplied) +
                    " unityMesh=" + FormatStage(capture, StageUnityMeshFinal));

#if UNITY_EDITOR
                bool complete = capturedBlocks.Count == TargetBlocks.Length;
                if (complete)
                    EditorPrefs.SetBool(EditorArmPreference, false);
#else
                bool complete = capturedBlocks.Count == TargetBlocks.Length;
#endif
                if (complete)
                    CloseOutput();
            }
            catch (Exception exception)
            {
                DisableTrace(exception);
            }
        }

        private static bool IsArmed()
        {
#if UNITY_EDITOR
            return EditorPrefs.GetBool(EditorArmPreference, false);
#else
            return true;
#endif
        }

        private static string NormalizeBlockName(string blockName)
        {
            if (string.IsNullOrEmpty(blockName))
                return string.Empty;
            return blockName.EndsWith(".RMB", StringComparison.OrdinalIgnoreCase)
                ? blockName
                : blockName + ".RMB";
        }

        private static bool IsTargetBlock(string blockName)
        {
            for (int i = 0; i < TargetBlocks.Length; i++)
            {
                if (string.Equals(blockName, TargetBlocks[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void EnsureOutput()
        {
            if (outputWriter != null)
                return;

#if UNITY_EDITOR
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            outputPath = Path.Combine(
                projectRoot,
                EditorOutputPrefix + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture) + ".bin");
#else
            outputPath = Path.Combine(Application.persistentDataPath, PlayerOutputName);
#endif
            string directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            outputStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            outputWriter = new BinaryWriter(outputStream, Encoding.UTF8, true);
            outputWriter.Write(Encoding.ASCII.GetBytes("DFUFMST1"));
            outputWriter.Write(FormatVersion);
        }

        private static void BeginStageRecord(int stage, int modelId)
        {
            WriteStageByte(stage, 0x53);
            WriteStageByte(stage, (byte)stage);
            WriteStageInt(stage, modelId);
            activeCapture.StageRecords[stage]++;
        }

        private static void WriteStageByte(int stage, byte value)
        {
            outputWriter.Write(value);
            HashByte(activeCapture, stage, value);
        }

        private static void WriteStageInt(int stage, int value)
        {
            outputWriter.Write(value);
            uint bits = unchecked((uint)value);
            HashByte(activeCapture, stage, (byte)bits);
            HashByte(activeCapture, stage, (byte)(bits >> 8));
            HashByte(activeCapture, stage, (byte)(bits >> 16));
            HashByte(activeCapture, stage, (byte)(bits >> 24));
        }

        private static void WriteStageUInt(int stage, uint value)
        {
            outputWriter.Write(value);
            HashByte(activeCapture, stage, (byte)value);
            HashByte(activeCapture, stage, (byte)(value >> 8));
            HashByte(activeCapture, stage, (byte)(value >> 16));
            HashByte(activeCapture, stage, (byte)(value >> 24));
        }

        private static void WriteStageFloat(int stage, float value)
        {
            FloatBits bits = new FloatBits { value = value };
            WriteStageInt(stage, bits.bits);
        }

        private static void WriteStageVector(int stage, float x, float y)
        {
            WriteStageFloat(stage, x);
            WriteStageFloat(stage, y);
        }

        private static void WriteStageVector(int stage, float x, float y, float z)
        {
            WriteStageFloat(stage, x);
            WriteStageFloat(stage, y);
            WriteStageFloat(stage, z);
        }

        private static void WriteStageVector(int stage, float x, float y, float z, float w)
        {
            WriteStageFloat(stage, x);
            WriteStageFloat(stage, y);
            WriteStageFloat(stage, z);
            WriteStageFloat(stage, w);
        }

        private static void WriteStageVectorArray(int stage, Vector3[] values)
        {
            WriteStageInt(stage, values == null ? 0 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                WriteStageVector(stage, values[i].x, values[i].y, values[i].z);
        }

        private static void WriteStageVector2Array(int stage, Vector2[] values)
        {
            WriteStageInt(stage, values == null ? 0 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                WriteStageVector(stage, values[i].x, values[i].y);
        }

        private static void WriteStageVector4Array(int stage, Vector4[] values)
        {
            WriteStageInt(stage, values == null ? 0 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                WriteStageVector(stage, values[i].x, values[i].y, values[i].z, values[i].w);
        }

        private static void WriteStageIntArray(int stage, int[] values)
        {
            WriteStageInt(stage, values == null ? 0 : values.Length);
            if (values == null)
                return;
            for (int i = 0; i < values.Length; i++)
                WriteStageInt(stage, values[i]);
        }

        private static void WritePlainFloat(float value)
        {
            FloatBits bits = new FloatBits { value = value };
            outputWriter.Write(bits.bits);
        }

        private static void HashByte(BlockCapture capture, int stage, byte value)
        {
            capture.StageHashes[stage] ^= value;
            capture.StageHashes[stage] *= FnvPrime;
        }

        private static string FormatStage(BlockCapture capture, int stage)
        {
            return capture.StageRecords[stage].ToString(CultureInfo.InvariantCulture) + ":" +
                capture.StageHashes[stage].ToString("X16", CultureInfo.InvariantCulture);
        }

        private static void DisableTrace(Exception exception)
        {
            traceDisabled = true;
            activeCapture = null;
            CloseOutput();
#if UNITY_EDITOR
            EditorPrefs.SetBool(EditorArmPreference, false);
#endif
            Debug.LogError("farMeshStageTrace.disabled reason=" + exception.GetType().Name + ":" + exception.Message);
        }

        private static void CloseOutput()
        {
            try
            {
                if (outputWriter != null)
                    outputWriter.Dispose();
                if (outputStream != null)
                    outputStream.Dispose();
            }
            catch
            {
                // Diagnostic cleanup must not affect the game.
            }
            outputWriter = null;
            outputStream = null;
        }
    }
}
#endif
