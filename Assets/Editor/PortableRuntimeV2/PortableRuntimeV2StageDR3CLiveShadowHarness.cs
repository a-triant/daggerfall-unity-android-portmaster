#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DiagnosticsProcess = System.Diagnostics.Process;
using DiagnosticsStopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    /// <summary>
    /// Session-only storage for the exact D-R3A source-side preparation
    /// handoff. SessionState is intentionally used instead of an asset or
    /// cooked pack; the next Play Mode session can consume the audited plan
    /// without re-enumerating the global world.
    /// </summary>
    public static class PortableRuntimeV2StageDR3CLiveManifestStore
    {
        private const string KeyPrefix = "PortableRuntimeV2.StageDR3C.LiveManifest.";

        public static void Store(PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest)
        {
            if (manifest == null || !manifest.IsValid)
                throw new InvalidOperationException("Cannot store an invalid D-R3C live manifest.");
            SessionState.SetString(KeyPrefix + manifest.Season, JsonUtility.ToJson(manifest));
        }

        public static bool TryLoad(
            PortableRuntimeV2ExteriorSeason season,
            out PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            out string error)
        {
            manifest = null;
            error = null;
            string json = SessionState.GetString(KeyPrefix + season, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                error = "No D-R3C authoritative " + season + " live manifest is available in this Editor session.";
                return false;
            }
            try
            {
                manifest = JsonUtility.FromJson<PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest>(json);
            }
            catch (Exception exception)
            {
                error = "D-R3C live manifest could not be decoded: " + exception.Message;
                return false;
            }
            if (manifest == null || !manifest.IsValid)
            {
                error = "D-R3C live manifest is missing or failed its structural contract.";
                manifest = null;
                return false;
            }
            if (manifest.Season != season)
            {
                error = "D-R3C live manifest season " + manifest.Season +
                    " does not match requested " + season + ".";
                manifest = null;
                return false;
            }
            return true;
        }

        internal static string ReadRawForTests(PortableRuntimeV2ExteriorSeason season)
        {
            return SessionState.GetString(KeyPrefix + season, string.Empty);
        }

        internal static void WriteRawForTests(
            PortableRuntimeV2ExteriorSeason season,
            string json)
        {
            if (string.IsNullOrEmpty(json))
                SessionState.EraseString(KeyPrefix + season);
            else
                SessionState.SetString(KeyPrefix + season, json);
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CLiveRmbRecord
    {
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public Matrix4x4 LocalToLocation;
        public int UnityInstanceId;
        public int RendererCount;

        public string RmbIdentity
        {
            get
            {
                return PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    LayoutX,
                    LayoutY,
                    BlockName);
            }
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CLiveTargetValidation
    {
        public string SceneName;
        public int MapId;
        public string RegionName;
        public string LocationName;
        public bool Outside;
        public bool AssetInjection;
        public PortableRuntimeV2ExteriorSeason EffectiveSeason;
        public ulong WorldGenerationId;
        public ulong VisibilityRevision;
        public ulong ExteriorVisualContentRevision;
        public int CanonicalRmbCount;
        public int FullMappedCount;
        public int AmbiguousFullCount;
        public int MissingFullCount;
        public int MirroredFullCount;
        public float MaximumPlacementDelta;
        public bool HasPlacementFailure;
        public string PlacementFailureRmbIdentity;
        public int PlacementFailureLayoutX;
        public int PlacementFailureLayoutY;
        public string PlacementFailureComponent;
        public float PlacementFailureDelta;
        public float PlacementFailureDeterminant;
        public Vector3 PlacementFailureExpectedPosition;
        public Vector3 PlacementFailureObservedPosition;
        public Matrix4x4 PlacementFailureExpectedMatrix;
        public Matrix4x4 PlacementFailureObservedMatrix;
        public List<PortableRuntimeV2StageDR3CLiveRmbRecord> Blocks =
            new List<PortableRuntimeV2StageDR3CLiveRmbRecord>();
        public PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest Manifest;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CPlacementObservation
    {
        public string RmbIdentity;
        public int LayoutX;
        public int LayoutY;
        public Matrix4x4 ExpectedLocalToLocation;
        public Matrix4x4 ActualLocalToLocation;
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CPlacementValidation
    {
        public int MappedCount;
        public int AmbiguousCount;
        public int MissingCount;
        public int MirroredCount;
        public float MaximumComponentDelta;
        public bool HasFailure;
        public string FailedRmbIdentity;
        public int FailedLayoutX;
        public int FailedLayoutY;
        public string FailedComponent;
        public float FailedDelta;
        public float FailedDeterminant;
        public Vector3 FailedExpectedPosition;
        public Vector3 FailedActualPosition;
        public Matrix4x4 FailedExpectedMatrix;
        public Matrix4x4 FailedActualMatrix;
    }

    /// <summary>
    /// Pure identity and placement gates used by the Editor live harness.
    /// They intentionally know nothing about Renderer counts, CombinedModels,
    /// Unity instance IDs, or hierarchy enumeration order.
    /// </summary>
    public static class PortableRuntimeV2StageDR3CLiveMapping
    {
        public const int CanonicalMapId = 1291010263;
        public const int CanonicalWidth = 8;
        public const int CanonicalHeight = 8;
        public const float PlacementTolerance = 0.01f;
        public const float StreamingBlockVerticalOffset = 2.0f * MeshReader.GlobalScale;

        /// <summary>
        /// Mirrors the stock StreamingWorld.UpdateLocation block-origin
        /// formula without changing stock placement. The tile origin is part
        /// of the enclosing streaming location; layout coordinates are the
        /// RMB grid coordinates within that location.
        /// </summary>
        public static Vector3 GetExpectedStreamingBlockPosition(
            int tileX,
            int tileY,
            int layoutX,
            int layoutY)
        {
            return new Vector3(
                tileX * RMBLayout.RMBTileSide + layoutX * RMBLayout.RMBSide,
                StreamingBlockVerticalOffset,
                tileY * RMBLayout.RMBTileSide + layoutY * RMBLayout.RMBSide);
        }

        public static Matrix4x4 BuildExpectedStreamingLocalToLocation(
            int tileX,
            int tileY,
            int layoutX,
            int layoutY)
        {
            return Matrix4x4.TRS(
                GetExpectedStreamingBlockPosition(tileX, tileY, layoutX, layoutY),
                Quaternion.identity,
                Vector3.one);
        }

        /// <summary>
        /// Canonical payload metadata uses the Daggerfall location's tile
        /// origin. A future live owner must still use the natural loaded
        /// block transform rather than baking this metadata into vertices.
        /// </summary>
        public static Matrix4x4 BuildCanonicalRmbLocalToLocation(int layoutX, int layoutY)
        {
            return BuildExpectedStreamingLocalToLocation(0, 0, layoutX, layoutY);
        }

        public static string BuildRmbIdentity(int layoutX, int layoutY, string blockName)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Daggerfall/Daggerfall/block({0},{1})/{2}",
                layoutX,
                layoutY,
                blockName ?? string.Empty);
        }

        public static bool TryValidateCanonicalTarget(
            int mapId,
            string regionName,
            string locationName,
            bool outside,
            bool assetInjection,
            IList<string> canonicalBlockNames,
            IList<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks,
            IList<string> requiredFullIdentities,
            out PortableRuntimeV2StageDR3CLiveTargetValidation validation,
            out string error)
        {
            validation = new PortableRuntimeV2StageDR3CLiveTargetValidation
            {
                MapId = mapId,
                RegionName = regionName,
                LocationName = locationName,
                Outside = outside,
                AssetInjection = assetInjection,
            };
            error = null;
            if (mapId != CanonicalMapId || !string.Equals(regionName, "Daggerfall", StringComparison.Ordinal) ||
                !string.Equals(locationName, "Daggerfall", StringComparison.Ordinal))
                return Fail("D-R3C live target is not Daggerfall/Daggerfall MapID 1291010263.", out error);
            if (!outside)
                return Fail("D-R3C live target is interior; the Full exterior bridge remains unloaded.", out error);
            if (assetInjection)
                return Fail("D-R3C live target has AssetInjection enabled.", out error);
            if (canonicalBlockNames == null || canonicalBlockNames.Count != CanonicalWidth * CanonicalHeight)
                return Fail("D-R3C live target did not expose the canonical 8x8 source identity grid.", out error);
            if (blocks == null || blocks.Count != canonicalBlockNames.Count)
                return Fail("D-R3C live target did not expose exactly 64 canonical RMB blocks.", out error);

            Dictionary<string, PortableRuntimeV2StageDR3CLiveRmbRecord> byGrid =
                new Dictionary<string, PortableRuntimeV2StageDR3CLiveRmbRecord>(StringComparer.Ordinal);
            for (int i = 0; i < blocks.Count; i++)
            {
                PortableRuntimeV2StageDR3CLiveRmbRecord block = blocks[i];
                if (block == null || string.IsNullOrEmpty(block.BlockName) ||
                    block.LayoutX < 0 || block.LayoutX >= CanonicalWidth ||
                    block.LayoutY < 0 || block.LayoutY >= CanonicalHeight)
                    return Fail("D-R3C live target contains an invalid canonical RMB identity.", out error);
                string grid = block.LayoutX.ToString(CultureInfo.InvariantCulture) + "," +
                    block.LayoutY.ToString(CultureInfo.InvariantCulture);
                if (byGrid.ContainsKey(grid))
                    return Fail("D-R3C live target contains an ambiguous RMB grid coordinate " + grid + ".", out error);
                byGrid.Add(grid, block);
                int expectedIndex = block.LayoutY * CanonicalWidth + block.LayoutX;
                if (!string.Equals(block.BlockName, canonicalBlockNames[expectedIndex], StringComparison.OrdinalIgnoreCase))
                    return Fail("D-R3C live RMB block filename does not match the authoritative source grid at " + grid + ".", out error);
            }

            if (requiredFullIdentities == null || requiredFullIdentities.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                return Fail("D-R3C did not receive exactly the authoritative Full-30 identity set.", out error);
            HashSet<string> uniqueRequired = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < requiredFullIdentities.Count; i++)
            {
                string required = requiredFullIdentities[i];
                if (string.IsNullOrEmpty(required) || !uniqueRequired.Add(required))
                    return Fail("D-R3C Full-30 identity set is duplicated or invalid.", out error);
                int matches = 0;
                for (int b = 0; b < blocks.Count; b++)
                    if (string.Equals(blocks[b].RmbIdentity, required, StringComparison.Ordinal))
                        matches++;
                if (matches == 0)
                {
                    validation.MissingFullCount++;
                    return Fail("D-R3C required Full identity is missing: " + required, out error);
                }
                if (matches != 1)
                {
                    validation.AmbiguousFullCount++;
                    return Fail("D-R3C required Full identity is ambiguous: " + required, out error);
                }
                validation.FullMappedCount++;
            }

            validation.CanonicalRmbCount = blocks.Count;
            validation.Outside = true;
            return true;
        }

        public static bool TryValidatePlacements(
            IList<PortableRuntimeV2StageDR3CPlacementObservation> observations,
            float maxAllowedDelta,
            out PortableRuntimeV2StageDR3CPlacementValidation validation,
            out string error)
        {
            validation = new PortableRuntimeV2StageDR3CPlacementValidation();
            error = null;
            if (observations == null || observations.Count != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                return Fail("D-R3C placement validation did not receive exactly 30 Full observations.", out error);
            HashSet<string> identities = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < observations.Count; i++)
            {
                PortableRuntimeV2StageDR3CPlacementObservation observation = observations[i];
                if (observation == null || string.IsNullOrEmpty(observation.RmbIdentity) ||
                    !identities.Add(observation.RmbIdentity))
                {
                    validation.AmbiguousCount++;
                    RecordFailure(validation, observation, 0f, "identity", 0f);
                    return Fail("D-R3C placement mapping is missing or ambiguous.", out error);
                }
                if (!IsFinite(observation.ExpectedLocalToLocation) ||
                    !IsFinite(observation.ActualLocalToLocation))
                {
                    RecordFailure(
                        validation,
                        observation,
                        LinearDeterminant(observation.ActualLocalToLocation),
                        "non-finite",
                        0f);
                    return Fail("D-R3C placement matrix is non-finite.", out error);
                }
                float determinant = LinearDeterminant(observation.ActualLocalToLocation);
                if (!IsFinite(determinant) || determinant <= 0f)
                {
                    validation.MirroredCount++;
                    RecordFailure(
                        validation,
                        observation,
                        determinant,
                        "determinant",
                        0f);
                    return Fail("D-R3C placement matrix is mirrored or singular for " + observation.RmbIdentity + ".", out error);
                }
                int maximumRow;
                int maximumColumn;
                float delta = MaxComponentDelta(
                    observation.ExpectedLocalToLocation,
                    observation.ActualLocalToLocation,
                    out maximumRow,
                    out maximumColumn);
                validation.MaximumComponentDelta = Mathf.Max(validation.MaximumComponentDelta, delta);
                if (delta > maxAllowedDelta)
                {
                    string component = MatrixComponentName(maximumRow, maximumColumn);
                    RecordFailure(
                        validation,
                        observation,
                        determinant,
                        component,
                        delta);
                    return Fail(
                        string.Format(
                            CultureInfo.InvariantCulture,
                            "D-R3C loaded RMB placement exceeded the supported matrix delta for {0}: {1}={2:F6}.",
                            observation.RmbIdentity,
                            component,
                            delta),
                        out error);
                }
                validation.MappedCount++;
            }
            return true;
        }

        public static float MaxComponentDelta(Matrix4x4 left, Matrix4x4 right)
        {
            int row;
            int column;
            return MaxComponentDelta(left, right, out row, out column);
        }

        public static float MaxComponentDelta(
            Matrix4x4 left,
            Matrix4x4 right,
            out int maximumRow,
            out int maximumColumn)
        {
            float maximum = 0f;
            maximumRow = 0;
            maximumColumn = 0;
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                {
                    float delta = Mathf.Abs(left[row, column] - right[row, column]);
                    if (delta > maximum)
                    {
                        maximum = delta;
                        maximumRow = row;
                        maximumColumn = column;
                    }
                }
            return maximum;
        }

        public static bool IsFinite(Matrix4x4 matrix)
        {
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                    if (!IsFinite(matrix[row, column]))
                        return false;
            return true;
        }

        public static float LinearDeterminant(Matrix4x4 matrix)
        {
            return matrix.m00 * (matrix.m11 * matrix.m22 - matrix.m12 * matrix.m21) -
                matrix.m01 * (matrix.m10 * matrix.m22 - matrix.m12 * matrix.m20) +
                matrix.m02 * (matrix.m10 * matrix.m21 - matrix.m11 * matrix.m20);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void RecordFailure(
            PortableRuntimeV2StageDR3CPlacementValidation validation,
            PortableRuntimeV2StageDR3CPlacementObservation observation,
            float determinant,
            string component,
            float delta)
        {
            validation.HasFailure = true;
            validation.FailedRmbIdentity = observation == null ? null : observation.RmbIdentity;
            validation.FailedLayoutX = observation == null ? -1 : observation.LayoutX;
            validation.FailedLayoutY = observation == null ? -1 : observation.LayoutY;
            validation.FailedComponent = component;
            validation.FailedDelta = delta;
            validation.FailedDeterminant = determinant;
            validation.FailedExpectedMatrix = observation == null
                ? Matrix4x4.zero
                : observation.ExpectedLocalToLocation;
            validation.FailedActualMatrix = observation == null
                ? Matrix4x4.zero
                : observation.ActualLocalToLocation;
            validation.FailedExpectedPosition = observation == null
                ? Vector3.zero
                : observation.ExpectedLocalToLocation.GetColumn(3);
            validation.FailedActualPosition = observation == null
                ? Vector3.zero
                : observation.ActualLocalToLocation.GetColumn(3);
        }

        private static string MatrixComponentName(int row, int column)
        {
            return "m" + row.ToString(CultureInfo.InvariantCulture) +
                column.ToString(CultureInfo.InvariantCulture);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            return false;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CLiveShadowSnapshot
    {
        public bool HasTarget;
        public string SceneName;
        public int MapId;
        public string RegionName;
        public string LocationName;
        public bool Outside;
        public bool AssetInjection;
        public PortableRuntimeV2ExteriorSeason EffectiveSeason;
        public ulong WorldGenerationId;
        public ulong VisibilityRevision;
        public ulong ExteriorVisualContentRevision;
        public int CanonicalRmbCount;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int FullStockCandidateBuckets;
        public int FullCandidateUnits;
        public long FullCandidateTriangles;
        public int FullBindingCount;
        public int FullMappedCount;
        public int AmbiguousFullCount;
        public int MissingFullCount;
        public int MirroredFullCount;
        public float MaximumPlacementDelta;
        public bool HasPlacementFailure;
        public string PlacementFailureRmbIdentity;
        public int PlacementFailureLayoutX;
        public int PlacementFailureLayoutY;
        public string PlacementFailureComponent;
        public float PlacementFailureDelta;
        public float PlacementFailureDeterminant;
        public Vector3 PlacementFailureExpectedPosition;
        public Vector3 PlacementFailureObservedPosition;
        public Matrix4x4 PlacementFailureExpectedMatrix;
        public Matrix4x4 PlacementFailureObservedMatrix;
        public PortableRuntimeV2ExteriorShadowReadiness ManagerState;
        public int QueuedDemandCount;
        public int ActiveLeaseCount;
        public int FailedCount;
        public int StaleCount;
        public PortableRuntimeV2ExteriorVisualAuthority VisualAuthority;
        public int MeshCount;
        public int AtlasTextureCount;
        public int NativeTextureCount;
        public int H1BindingCount;
        public int AtlasBindingCount;
        public int NativeBindingCount;
        public int SharedResourceCount;
        public int SharedLeaseCount;
        public int ZeroReferenceResidentCount;
        public long AtlasLogicalBytes;
        public long NativeLogicalBytes;
        public long TextureLogicalBytes;
        public long MeshVertexBytes;
        public long MeshIndexBytes;
        public long MetadataBytes;
        public long StagingBytes;
        public long TotalV2AccountedBytes;
        public long UnityMeshObservedBytes;
        public long UnityTextureObservedBytes;
        public long GcBytes;
        public long UnityTotalAllocatedBytes;
        public long UnityTotalReservedBytes;
        public long UnityMonoUsedBytes;
        public long UnityMonoHeapBytes;
        public long ProcessWorkingSetBytes;
        public long ProcessPrivateBytes;
        public int CreatedCount;
        public int AcquiredCount;
        public int RetiredCount;
        public bool Disposed;
        public bool CleanupComplete;
        public bool ValidateAllocatedV2Resources;
        public int PumpCalls;
        public int LastPumpBound;
        public int LastPumpProcessed;
        public long LastBuildMilliseconds;
        public long LastClearMilliseconds;
        public string LastError;

        public string FormatSummary()
        {
            string summary = string.Format(
                CultureInfo.InvariantCulture,
                "D-R3C target={0}/{1}/{2} map={3} outside={4} assetInjection={5} season={6} gen={7} vis={8} content={9}; source RMB={10} Full={11} Partial={12} buckets={13} units={14} triangles={15} bindings={16}; placement mapped={17} ambiguous={18} missing={19} mirrored={20} maxDelta={21:F6}; manager={22} queued={23} active={24} failed={25} stale={26} authority={27}; resources mesh={28} atlas={29} native={30} h1Bindings={31}({32}/{33}) shared={34}/{35} zeroRef={36}; bytes total={37:N0} texture={38:N0} mesh={39:N0} metadata={40:N0} staging={41:N0}; lifetime created={42} acquired={43} retired={44} disposed={45} cleanup={46}; timing build={47}ms clear={48}ms; error={49}",
                RegionName ?? string.Empty,
                LocationName ?? string.Empty,
                SceneName ?? string.Empty,
                MapId,
                Outside,
                AssetInjection,
                EffectiveSeason,
                WorldGenerationId,
                VisibilityRevision,
                ExteriorVisualContentRevision,
                CanonicalRmbCount,
                FullRmbCount,
                PartialRmbCount,
                FullStockCandidateBuckets,
                FullCandidateUnits,
                FullCandidateTriangles,
                FullBindingCount,
                FullMappedCount,
                AmbiguousFullCount,
                MissingFullCount,
                MirroredFullCount,
                MaximumPlacementDelta,
                ManagerState,
                QueuedDemandCount,
                ActiveLeaseCount,
                FailedCount,
                StaleCount,
                VisualAuthority,
                MeshCount,
                AtlasTextureCount,
                NativeTextureCount,
                H1BindingCount,
                AtlasBindingCount,
                NativeBindingCount,
                SharedResourceCount,
                SharedLeaseCount,
                ZeroReferenceResidentCount,
                TotalV2AccountedBytes,
                TextureLogicalBytes,
                MeshVertexBytes + MeshIndexBytes,
                MetadataBytes,
                StagingBytes,
                CreatedCount,
                AcquiredCount,
                RetiredCount,
                Disposed,
                CleanupComplete,
                LastBuildMilliseconds,
                LastClearMilliseconds,
                LastError ?? string.Empty);
            if (!HasPlacementFailure)
                return summary;
            return summary + string.Format(
                CultureInfo.InvariantCulture,
                " placementFailure={0} layout=({1},{2}) component={3} delta={4:F6} determinant={5:F6} expectedPos={6} observedPos={7} expectedMatrix={8} observedMatrix={9}",
                PlacementFailureRmbIdentity ?? string.Empty,
                PlacementFailureLayoutX,
                PlacementFailureLayoutY,
                PlacementFailureComponent ?? string.Empty,
                PlacementFailureDelta,
                PlacementFailureDeterminant,
                FormatVector(PlacementFailureExpectedPosition),
                FormatVector(PlacementFailureObservedPosition),
                FormatMatrix(PlacementFailureExpectedMatrix),
                FormatMatrix(PlacementFailureObservedMatrix));
        }

        private static string FormatVector(Vector3 value)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "({0:F6},{1:F6},{2:F6})",
                value.x,
                value.y,
                value.z);
        }

        private static string FormatMatrix(Matrix4x4 value)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "[{0:F6},{1:F6},{2:F6},{3:F6};{4:F6},{5:F6},{6:F6},{7:F6};{8:F6},{9:F6},{10:F6},{11:F6};{12:F6},{13:F6},{14:F6},{15:F6}]",
                value.m00, value.m01, value.m02, value.m03,
                value.m10, value.m11, value.m12, value.m13,
                value.m20, value.m21, value.m22, value.m23,
                value.m30, value.m31, value.m32, value.m33);
        }
    }

    /// <summary>
    /// Editor-only, on-demand D-R3C live bridge. It owns only the provider,
    /// the existing bounded production shadow manager, and qualification
    /// snapshots. It never creates a scene host, renderer, material, camera,
    /// visible object, or stock suppression state.
    /// </summary>
    [InitializeOnLoad]
    public static class PortableRuntimeV2StageDR3CLiveShadowHarness
    {
        private const int FullPumpBound = PortableRuntimeV2ExteriorH1Contract.FullRmbCount;
        private static PortableRuntimeV2StageDR3AEditorAdapter provider;
        private static PortableRuntimeV2ExteriorShadowManager manager;
        private static PortableRuntimeV2StageDR3CLiveTargetValidation target;
        private static PortableRuntimeV2StageDR3CLiveTargetValidation lastFailedTarget;
        private static PortableRuntimeV2StageDR3CLiveShadowSnapshot lastSnapshot =
            new PortableRuntimeV2StageDR3CLiveShadowSnapshot();
        private static PortableRuntimeV2OwnershipSnapshot lastOwnership;
        private static PortableRuntimeV2ExteriorShadowMemorySnapshot lastMemory;
        private static int failureCount;
        private static int createdCount;
        private static int acquiredCount;
        private static int retiredCount;
        private static int pumpCalls;
        private static int lastPumpBound;
        private static int lastPumpProcessed;
        private static long lastBuildMilliseconds;
        private static long lastClearMilliseconds;
        private static bool disposed;

        static PortableRuntimeV2StageDR3CLiveShadowHarness()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("Portable Runtime V2/Stage D-R3C/Capture Validate Current Daggerfall Full Target")]
        public static void CaptureValidateCurrentDaggerfallFullShadowTarget()
        {
            string error;
            if (!TryCaptureCurrent(out error))
                Debug.LogError("D-R3C target validation failed closed: " + error);
            else
                Debug.Log("D-R3C target validation passed: " + lastSnapshot.FormatSummary());
        }

        [MenuItem("Portable Runtime V2/Stage D-R3C/Build Current Daggerfall Full Shadow")]
        public static void BuildCurrentDaggerfallFullShadow()
        {
            string error;
            if (!TryBuildCurrent(FullPumpBound, out error))
                Debug.LogError("D-R3C live shadow build failed closed: " + error);
            else
                Debug.Log("D-R3C live shadow build step completed: " + lastSnapshot.FormatSummary());
        }

        [MenuItem("Portable Runtime V2/Stage D-R3C/Inspect Current Daggerfall Full Shadow")]
        public static void InspectCurrentDaggerfallFullShadow()
        {
            Debug.Log("D-R3C live shadow inspection: " + CaptureSnapshot().FormatSummary());
        }

        [MenuItem("Portable Runtime V2/Stage D-R3C/Clear Current Daggerfall Full Shadow")]
        public static void ClearCurrentDaggerfallFullShadow()
        {
            string error;
            if (!TryClearCurrent(out error))
                Debug.LogError("D-R3C live shadow clear completed with an error: " + error);
            else
                Debug.Log("D-R3C live shadow cleared: " + lastSnapshot.FormatSummary());
        }

        public static PortableRuntimeV2StageDR3CLiveShadowSnapshot LastSnapshot
        {
            get { return CaptureSnapshot(); }
        }

        public static bool TryGetCapturedManifest(
            PortableRuntimeV2ExteriorSeason season,
            out PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            out string error)
        {
            manifest = target == null ? null : target.Manifest;
            error = null;
            if (manifest == null || !manifest.IsValid || manifest.Season != season)
            {
                manifest = null;
                return Fail(
                    "D-R3C current live target does not contain a valid " +
                    season + " authoritative manifest.",
                    out error);
            }
            return true;
        }

        public static bool TryCaptureCurrent(out string error)
        {
            error = null;
            lastFailedTarget = null;
            PortableRuntimeV2StageDR3CLiveTargetValidation captured;
            if (!TryReadCurrentTarget(out captured, out error))
            {
                lastFailedTarget = captured;
                failureCount++;
                lastSnapshot = CaptureSnapshot();
                lastSnapshot.LastError = error;
                return false;
            }
            target = captured;
            lastFailedTarget = null;
            lastSnapshot = CaptureSnapshot();
            return true;
        }

        public static bool TryBuildCurrent(int maxItems, out string error)
        {
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R3C Build is callable only while Play Mode is running.", out error);
            if (maxItems <= 0 || maxItems > FullPumpBound)
                return Fail("D-R3C Build requires a positive bounded pump maximum no greater than 30.", out error);
            if (manager != null || provider != null)
                return Fail("D-R3C live shadow state already exists; inspect or clear it before rebuilding.", out error);
            if (!TryCaptureCurrent(out error))
                return false;

            PortableRuntimeV2GenerationToken generation = new PortableRuntimeV2GenerationToken(
                PortableRuntimeV2Generation.CurrentWorldGenerationId,
                PortableRuntimeV2Generation.CurrentVisibilityRevision);
            if (!generation.IsValid)
                return Fail("D-R3C requires valid current world and visibility generations.", out error);
            PortableRuntimeV2ExteriorVisualContentToken token =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(generation);
            if (!token.IsValid || token.EffectiveSeason != target.EffectiveSeason ||
                token.ContentRevision.Value != target.ExteriorVisualContentRevision)
                return Fail("D-R3C shared exterior content token is invalid or changed during capture.", out error);

            DiagnosticsStopwatch stopwatch = DiagnosticsStopwatch.StartNew();
            try
            {
                provider = PortableRuntimeV2StageDR3AEditorAdapter.BuildLiveFullShadow(token);
                if (provider == null || provider.LastResult == null || !provider.LastResult.Passed)
                {
                    failureCount++;
                    error = provider == null || provider.LastResult == null
                        ? "D-R3C live provider returned no result."
                        : provider.LastResult.Failure;
                    lastSnapshot = CaptureSnapshot();
                    lastSnapshot.LastError = error;
                    return false;
                }
                createdCount = provider.PreparedPayloads.Count;
                if (createdCount != PortableRuntimeV2ExteriorH1Contract.FullRmbCount)
                    return Fail("D-R3C live provider did not expose exactly 30 prepared Full payloads.", out error);

                manager = new PortableRuntimeV2ExteriorShadowManager(provider);
                if (!manager.SetDemandToken(token, out error))
                    return false;
                manager.StartObservation();

                HashSet<string> prepared = new HashSet<string>(provider.PreparedPayloadIdentities, StringComparer.Ordinal);
                for (int i = 0; i < target.Manifest.FullRmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = target.Manifest.FullRmbs[i];
                    string identity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                        plan.LayoutX,
                        plan.LayoutY,
                        plan.BlockName);
                    if (!prepared.Contains(identity))
                        return Fail("D-R3C live provider omitted validated Full identity " + identity + ".", out error);
                    PortableRuntimeV2ExteriorH1PreparedPayloadRequest request =
                        new PortableRuntimeV2ExteriorH1PreparedPayloadRequest
                        {
                            RmbIdentity = identity,
                            Token = token,
                            RequireExactVisibilityRevision = true,
                        };
                    if (!manager.QueueDemand(request, out error))
                        return false;
                }

                int processed = manager.Pump(maxItems, out error);
                pumpCalls++;
                lastPumpBound = maxItems;
                lastPumpProcessed = processed;
                acquiredCount += manager.ActiveDemandCount;
                lastSnapshot = CaptureSnapshot();
                lastSnapshot.LastError = error;
                lastSnapshot.LastPumpBound = maxItems;
                lastSnapshot.LastPumpProcessed = processed;
                lastSnapshot.LastError = error;
                if (!string.IsNullOrEmpty(error))
                {
                    failureCount++;
                    return false;
                }
                return true;
            }
            finally
            {
                stopwatch.Stop();
                lastBuildMilliseconds = stopwatch.ElapsedMilliseconds;
                lastSnapshot = CaptureSnapshot();
                lastSnapshot.LastError = error;
            }
        }

        public static bool TryPumpCurrent(int maxItems, out string error)
        {
            error = null;
            if (manager == null)
                return Fail("D-R3C has no live shadow manager to pump.", out error);
            if (maxItems <= 0 || maxItems > FullPumpBound)
                return Fail("D-R3C pump requires a positive maximum no greater than 30.", out error);
            int processed = manager.Pump(maxItems, out error);
            pumpCalls++;
            lastPumpBound = maxItems;
            lastPumpProcessed = processed;
            if (!string.IsNullOrEmpty(error))
                failureCount++;
            lastSnapshot = CaptureSnapshot();
            lastSnapshot.LastError = error;
            return string.IsNullOrEmpty(error);
        }

        public static bool TryClearCurrent(out string error)
        {
            error = null;
            string firstError = null;
            DiagnosticsStopwatch stopwatch = DiagnosticsStopwatch.StartNew();
            if (manager != null)
            {
                try
                {
                    retiredCount += manager.ActiveDemandCount;
                    manager.Dispose();
                    lastOwnership = manager.CaptureOwnershipSnapshot();
                    lastMemory = manager.CaptureMemorySnapshot();
                }
                catch (Exception exception)
                {
                    firstError = exception.Message;
                }
                manager = null;
            }
            if (provider != null)
            {
                try
                {
                    provider.Dispose();
                }
                catch (Exception exception)
                {
                    if (firstError == null)
                        firstError = exception.Message;
                }
                provider = null;
            }
            target = null;
            disposed = true;
            error = firstError;
            stopwatch.Stop();
            lastClearMilliseconds = stopwatch.ElapsedMilliseconds;
            lastSnapshot = CaptureSnapshot();
            lastSnapshot.LastError = error;
            return firstError == null;
        }

        private static bool TryReadCurrentTarget(
            out PortableRuntimeV2StageDR3CLiveTargetValidation result,
            out string error)
        {
            result = null;
            error = null;
            if (!EditorApplication.isPlaying)
                return Fail("D-R3C target capture is callable only while Play Mode is running.", out error);
            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null || !dfUnity.IsReady || dfUnity.WorldTime == null)
                return Fail("D-R3C requires a ready DaggerfallUnity and WorldTime.", out error);
            if (!PortableRuntimeV2ExteriorVisualContentAuthority.EnsureCurrentExteriorContentObserved(out error))
                return Fail("D-R3C could not initialize the shared exterior content owner: " + error, out error);
            PortableRuntimeV2GenerationToken currentGeneration =
                PortableRuntimeV2Generation.CaptureToken();
            PortableRuntimeV2ExteriorVisualContentToken currentContentToken =
                PortableRuntimeV2ExteriorVisualContentAuthority.Capture(currentGeneration);
            if (!currentContentToken.IsValid)
                return Fail("D-R3C shared exterior content token is uninitialized or invalid.", out error);
            GameManager gameManager = GameManager.Instance;
            if (gameManager == null || gameManager.PlayerGPS == null || gameManager.PlayerEnterExit == null)
                return Fail("D-R3C requires the normal GameManager player services.", out error);
            if (!gameManager.PlayerGPS.HasCurrentLocation || !gameManager.PlayerGPS.CurrentLocation.Loaded)
                return Fail("D-R3C requires a loaded current exterior location.", out error);
            DFLocation current = gameManager.PlayerGPS.CurrentLocation;
            int month = dfUnity.WorldTime.Now.Month;
            PortableRuntimeV2ExteriorSeason season;
            try
            {
                season = PortableRuntimeV2ExteriorSeasonRules.FromMonth(month);
            }
            catch (Exception exception)
            {
                return Fail("D-R3C could not map the actual WorldTime month: " + exception.Message, out error);
            }
            if (currentContentToken.EffectiveSeason != season)
                return Fail("D-R3C shared exterior content season changed during target capture.", out error);
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
            if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(season, out manifest, out error))
                return false;

            DaggerfallLocation location = null;
            DaggerfallLocation[] locations = UnityEngine.Object.FindObjectsOfType<DaggerfallLocation>(true);
            for (int i = 0; i < locations.Length; i++)
            {
                DaggerfallLocation candidate = locations[i];
                if (candidate != null && candidate.Summary.MapID == PortableRuntimeV2StageDR3CLiveMapping.CanonicalMapId)
                {
                    if (location != null)
                        return Fail("D-R3C found more than one loaded Daggerfall location object.", out error);
                    location = candidate;
                }
            }
            if (location == null)
                return Fail("D-R3C could not find the naturally loaded Daggerfall location hierarchy.", out error);

            string[] canonicalNames = current.Exterior.ExteriorData.BlockNames;
            DaggerfallRMBBlock[] components = location.GetComponentsInChildren<DaggerfallRMBBlock>(true);
            List<PortableRuntimeV2StageDR3CLiveRmbRecord> blocks =
                new List<PortableRuntimeV2StageDR3CLiveRmbRecord>(components.Length);
            for (int i = 0; i < components.Length; i++)
            {
                DaggerfallRMBBlock block = components[i];
                Matrix4x4 actual = location.transform.worldToLocalMatrix * block.transform.localToWorldMatrix;
                Vector3 position = actual.GetColumn(3);
                int layoutX = Mathf.RoundToInt(position.x / RMBLayout.RMBSide);
                int layoutY = Mathf.RoundToInt(position.z / RMBLayout.RMBSide);
                blocks.Add(new PortableRuntimeV2StageDR3CLiveRmbRecord
                {
                    BlockName = ParseBlockName(block.gameObject.name),
                    LayoutX = layoutX,
                    LayoutY = layoutY,
                    LocalToLocation = actual,
                    UnityInstanceId = block.gameObject.GetInstanceID(),
                    RendererCount = block.GetComponentsInChildren<Renderer>(true).Length,
                });
            }

            List<string> fullIdentities = new List<string>();
            for (int i = 0; i < manifest.FullRmbs.Count; i++)
                fullIdentities.Add(PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    manifest.FullRmbs[i].LayoutX,
                    manifest.FullRmbs[i].LayoutY,
                    manifest.FullRmbs[i].BlockName));
            PortableRuntimeV2StageDR3CLiveTargetValidation validation;
            if (!PortableRuntimeV2StageDR3CLiveMapping.TryValidateCanonicalTarget(
                current.MapTableData.MapId,
                current.RegionName,
                current.Name,
                !gameManager.PlayerEnterExit.IsPlayerInside,
                DaggerfallUnity.Settings.AssetInjection,
                canonicalNames,
                blocks,
                fullIdentities,
                out validation,
                out error))
                return false;

            validation.SceneName = SceneManager.GetActiveScene().name;
            validation.EffectiveSeason = currentContentToken.EffectiveSeason;
            validation.WorldGenerationId = currentContentToken.GenerationToken.WorldGenerationId.Value;
            validation.VisibilityRevision = currentContentToken.GenerationToken.VisibilityRevision.Value;
            validation.ExteriorVisualContentRevision = currentContentToken.ContentRevision.Value;
            validation.Manifest = manifest;

            Dictionary<string, PortableRuntimeV2StageDR3CLiveRmbRecord> byIdentity =
                new Dictionary<string, PortableRuntimeV2StageDR3CLiveRmbRecord>(StringComparer.Ordinal);
            for (int i = 0; i < blocks.Count; i++)
                byIdentity.Add(blocks[i].RmbIdentity, blocks[i]);
            List<PortableRuntimeV2StageDR3CPlacementObservation> placements =
                new List<PortableRuntimeV2StageDR3CPlacementObservation>(fullIdentities.Count);
            var tilePosition = TerrainHelper.GetLocationTerrainTileOrigin(current);
            for (int i = 0; i < manifest.FullRmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan plan = manifest.FullRmbs[i];
                string identity = PortableRuntimeV2StageDR3CLiveMapping.BuildRmbIdentity(
                    plan.LayoutX,
                    plan.LayoutY,
                    plan.BlockName);
                placements.Add(new PortableRuntimeV2StageDR3CPlacementObservation
                {
                    RmbIdentity = identity,
                    LayoutX = plan.LayoutX,
                    LayoutY = plan.LayoutY,
                    ExpectedLocalToLocation = PortableRuntimeV2StageDR3CLiveMapping.BuildExpectedStreamingLocalToLocation(
                        tilePosition.X,
                        tilePosition.Y,
                        plan.LayoutX,
                        plan.LayoutY),
                    ActualLocalToLocation = byIdentity[identity].LocalToLocation,
                });
            }
            PortableRuntimeV2StageDR3CPlacementValidation placementValidation;
            if (!PortableRuntimeV2StageDR3CLiveMapping.TryValidatePlacements(
                placements,
                PortableRuntimeV2StageDR3CLiveMapping.PlacementTolerance,
                out placementValidation,
                out error))
            {
                CopyPlacementDiagnostics(validation, placementValidation);
                result = validation;
                return false;
            }

            CopyPlacementDiagnostics(validation, placementValidation);
            validation.MirroredFullCount = placementValidation.MirroredCount;
            return SetResult(validation, out result, out error);
        }

        private static void CopyPlacementDiagnostics(
            PortableRuntimeV2StageDR3CLiveTargetValidation targetValidation,
            PortableRuntimeV2StageDR3CPlacementValidation placementValidation)
        {
            if (targetValidation == null || placementValidation == null)
                return;
            targetValidation.FullMappedCount = placementValidation.MappedCount;
            targetValidation.AmbiguousFullCount = placementValidation.AmbiguousCount;
            targetValidation.MissingFullCount = placementValidation.MissingCount;
            targetValidation.MirroredFullCount = placementValidation.MirroredCount;
            targetValidation.MaximumPlacementDelta = placementValidation.MaximumComponentDelta;
            targetValidation.HasPlacementFailure = placementValidation.HasFailure;
            targetValidation.PlacementFailureRmbIdentity = placementValidation.FailedRmbIdentity;
            targetValidation.PlacementFailureLayoutX = placementValidation.FailedLayoutX;
            targetValidation.PlacementFailureLayoutY = placementValidation.FailedLayoutY;
            targetValidation.PlacementFailureComponent = placementValidation.FailedComponent;
            targetValidation.PlacementFailureDelta = placementValidation.FailedDelta;
            targetValidation.PlacementFailureDeterminant = placementValidation.FailedDeterminant;
            targetValidation.PlacementFailureExpectedPosition = placementValidation.FailedExpectedPosition;
            targetValidation.PlacementFailureObservedPosition = placementValidation.FailedActualPosition;
            targetValidation.PlacementFailureExpectedMatrix = placementValidation.FailedExpectedMatrix;
            targetValidation.PlacementFailureObservedMatrix = placementValidation.FailedActualMatrix;
        }

        private static bool SetResult(
            PortableRuntimeV2StageDR3CLiveTargetValidation value,
            out PortableRuntimeV2StageDR3CLiveTargetValidation result,
            out string error)
        {
            result = value;
            error = null;
            return true;
        }

        private static string ParseBlockName(string gameObjectName)
        {
            const string prefix = "DaggerfallBlock [";
            if (!string.IsNullOrEmpty(gameObjectName) && gameObjectName.StartsWith(prefix, StringComparison.Ordinal) &&
                gameObjectName.EndsWith("]", StringComparison.Ordinal))
                return gameObjectName.Substring(prefix.Length, gameObjectName.Length - prefix.Length - 1);
            return gameObjectName ?? string.Empty;
        }

        private static PortableRuntimeV2StageDR3CLiveShadowSnapshot CaptureSnapshot()
        {
            long processWorkingSetBytes = -1;
            long processPrivateBytes = -1;
            try
            {
                using (DiagnosticsProcess process = DiagnosticsProcess.GetCurrentProcess())
                {
                    processWorkingSetBytes = process.WorkingSet64;
                    processPrivateBytes = process.PrivateMemorySize64;
                }
            }
            catch (Exception)
            {
                // Process counters are optional observations; leave them unavailable.
            }
            PortableRuntimeV2StageDR3CLiveShadowSnapshot snapshot = new PortableRuntimeV2StageDR3CLiveShadowSnapshot
            {
                HasTarget = target != null,
                ManagerState = manager == null
                    ? PortableRuntimeV2ExteriorShadowReadiness.Unloaded
                    : manager.Readiness,
                QueuedDemandCount = manager == null ? 0 : manager.QueuedDemandCount,
                ActiveLeaseCount = manager == null ? 0 : manager.ActiveDemandCount,
                FailedCount = failureCount,
                StaleCount = manager == null ? (lastOwnership == null ? 0 : lastOwnership.StaleResourceCount) :
                    manager.CaptureOwnershipSnapshot().StaleResourceCount,
                VisualAuthority = manager == null
                    ? PortableRuntimeV2ExteriorVisualAuthority.Legacy
                    : manager.VisualAuthority,
                CreatedCount = createdCount,
                AcquiredCount = acquiredCount,
                RetiredCount = retiredCount,
                Disposed = disposed,
                PumpCalls = pumpCalls,
                LastPumpBound = lastPumpBound,
                LastPumpProcessed = lastPumpProcessed,
                GcBytes = GC.GetTotalMemory(false),
                UnityTotalAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong(),
                UnityTotalReservedBytes = Profiler.GetTotalReservedMemoryLong(),
                UnityMonoUsedBytes = Profiler.GetMonoUsedSizeLong(),
                UnityMonoHeapBytes = Profiler.GetMonoHeapSizeLong(),
                ProcessWorkingSetBytes = processWorkingSetBytes,
                ProcessPrivateBytes = processPrivateBytes,
                LastBuildMilliseconds = lastBuildMilliseconds,
                LastClearMilliseconds = lastClearMilliseconds,
                LastError = lastSnapshot == null ? null : lastSnapshot.LastError,
            };
            PortableRuntimeV2StageDR3CLiveTargetValidation diagnosticTarget = target ?? lastFailedTarget;
            if (diagnosticTarget != null)
            {
                snapshot.SceneName = diagnosticTarget.SceneName;
                snapshot.MapId = diagnosticTarget.MapId;
                snapshot.RegionName = diagnosticTarget.RegionName;
                snapshot.LocationName = diagnosticTarget.LocationName;
                snapshot.Outside = diagnosticTarget.Outside;
                snapshot.AssetInjection = diagnosticTarget.AssetInjection;
                snapshot.EffectiveSeason = diagnosticTarget.EffectiveSeason;
                snapshot.WorldGenerationId = diagnosticTarget.WorldGenerationId;
                snapshot.VisibilityRevision = diagnosticTarget.VisibilityRevision;
                snapshot.ExteriorVisualContentRevision = diagnosticTarget.ExteriorVisualContentRevision;
                snapshot.CanonicalRmbCount = diagnosticTarget.CanonicalRmbCount;
                snapshot.FullMappedCount = diagnosticTarget.FullMappedCount;
                snapshot.AmbiguousFullCount = diagnosticTarget.AmbiguousFullCount;
                snapshot.MissingFullCount = diagnosticTarget.MissingFullCount;
                snapshot.MirroredFullCount = diagnosticTarget.MirroredFullCount;
                snapshot.MaximumPlacementDelta = diagnosticTarget.MaximumPlacementDelta;
                snapshot.HasPlacementFailure = diagnosticTarget.HasPlacementFailure;
                snapshot.PlacementFailureRmbIdentity = diagnosticTarget.PlacementFailureRmbIdentity;
                snapshot.PlacementFailureLayoutX = diagnosticTarget.PlacementFailureLayoutX;
                snapshot.PlacementFailureLayoutY = diagnosticTarget.PlacementFailureLayoutY;
                snapshot.PlacementFailureComponent = diagnosticTarget.PlacementFailureComponent;
                snapshot.PlacementFailureDelta = diagnosticTarget.PlacementFailureDelta;
                snapshot.PlacementFailureDeterminant = diagnosticTarget.PlacementFailureDeterminant;
                snapshot.PlacementFailureExpectedPosition = diagnosticTarget.PlacementFailureExpectedPosition;
                snapshot.PlacementFailureObservedPosition = diagnosticTarget.PlacementFailureObservedPosition;
                snapshot.PlacementFailureExpectedMatrix = diagnosticTarget.PlacementFailureExpectedMatrix;
                snapshot.PlacementFailureObservedMatrix = diagnosticTarget.PlacementFailureObservedMatrix;
                if (diagnosticTarget.Manifest != null)
                {
                    snapshot.FullRmbCount = diagnosticTarget.Manifest.FullRmbCount;
                    snapshot.PartialRmbCount = diagnosticTarget.Manifest.PartialRmbCount;
                    snapshot.FullStockCandidateBuckets = diagnosticTarget.Manifest.FullStockCandidateBuckets;
                    snapshot.FullCandidateUnits = diagnosticTarget.Manifest.FullCandidateUnits;
                    snapshot.FullCandidateTriangles = diagnosticTarget.Manifest.FullCandidateTriangles;
                    snapshot.FullBindingCount = diagnosticTarget.Manifest.FullBindingCount;
                    snapshot.AtlasBindingCount = diagnosticTarget.Manifest.FullAtlasBindingCount;
                    snapshot.NativeBindingCount = diagnosticTarget.Manifest.FullNativeBindingCount;
                }
            }
            PortableRuntimeV2ExteriorShadowMemorySnapshot memory = manager == null ? lastMemory : manager.CaptureMemorySnapshot();
            PortableRuntimeV2OwnershipSnapshot ownership = manager == null ? lastOwnership : manager.CaptureOwnershipSnapshot();
            snapshot.AtlasLogicalBytes = memory.AtlasBytes;
            snapshot.NativeLogicalBytes = memory.NativeBytes;
            snapshot.TextureLogicalBytes = memory.TextureBytes;
            snapshot.MeshVertexBytes = memory.MeshVertexBytes;
            snapshot.MeshIndexBytes = memory.MeshIndexBytes;
            snapshot.MetadataBytes = memory.MetadataBytes;
            snapshot.StagingBytes = memory.StagingPeakBytes;
            snapshot.TotalV2AccountedBytes = memory.TotalAccountedBytes;
            snapshot.AtlasTextureCount = memory.UniqueAtlasPageCount;
            snapshot.NativeTextureCount = memory.UniqueNativeTextureCount;
            snapshot.MeshCount = manager == null ? 0 : manager.ActiveDemandCount;
            snapshot.SharedResourceCount = ownership == null ? 0 : ownership.ResourceCount;
            snapshot.SharedLeaseCount = ownership == null ? 0 : ownership.LeaseCount;
            snapshot.ZeroReferenceResidentCount = 0;
            snapshot.CleanupComplete = manager == null && provider == null &&
                (ownership == null || ownership.ToSummary().IsZero) && memory.IsZero;

            if (provider != null)
            {
                HashSet<string> textureIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (PortableRuntimeV2H1PreparedTexture texture in provider.PreparedTextures)
                {
                    if (texture == null || !textureIds.Add(texture.Identity.StableIdentity))
                        continue;
                    if (texture.Identity.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                        snapshot.UnityTextureObservedBytes += SafeRuntimeBytes(texture.Texture);
                    else
                        snapshot.UnityTextureObservedBytes += SafeRuntimeBytes(texture.Texture);
                }
                HashSet<int> meshIds = new HashSet<int>();
                foreach (Mesh mesh in manager == null ? new List<Mesh>() : manager.CaptureActiveShadowMeshes())
                    if (mesh != null && meshIds.Add(mesh.GetInstanceID()))
                        snapshot.UnityMeshObservedBytes += SafeRuntimeBytes(mesh);
                HashSet<string> bindings = new HashSet<string>(StringComparer.Ordinal);
                foreach (PortableRuntimeV2ExteriorH1PreparedPayload payload in provider.PreparedPayloads)
                    if (payload != null)
                        for (int i = 0; i < payload.Bindings.Count; i++)
                            if (bindings.Add(payload.Bindings[i].StableIdentity))
                                snapshot.H1BindingCount++;
            }
            snapshot.ValidateAllocatedV2Resources = false;
            return snapshot;
        }

        private static long SafeRuntimeBytes(UnityEngine.Object value)
        {
            if (value == null)
                return 0;
            try
            {
                return Math.Max(0L, Profiler.GetRuntimeMemorySizeLong(value));
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode && state != PlayModeStateChange.EnteredEditMode)
                return;
            string ignored;
            TryClearCurrent(out ignored);
        }

        private static bool Fail(string message, out string error)
        {
            error = message;
            lastSnapshot = CaptureSnapshot();
            lastSnapshot.LastError = message;
            return false;
        }
    }
}
#endif
