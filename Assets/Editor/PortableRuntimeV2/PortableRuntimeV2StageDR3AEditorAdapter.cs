#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    [Serializable]
    public sealed class PortableRuntimeV2StageDR3AFullRmbMetric
    {
        public string BlockName;
        public int LayoutX;
        public int LayoutY;
        public int CandidateUnitCount;
        public long CandidateTriangleCount;
        public int StockCandidateBucketCount;
        public int AtlasBindingCount;
        public int NativeBindingCount;
        public int TotalBindingCount;
        public int VertexCount;
        public int IndexCount;
        public bool UInt16Valid;
        public PortableRuntimeV2Bounds LocalBounds;
        public long MeshBytes;
        public long BindingMetadataBytes;
        public string TextureBindings;

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "({0},{1}) {2}: units={3} triangles={4} stockBuckets={5} bindings={6} (atlas={7},native={8}) vertices={9} indices={10} uint16={11} meshBytes={12} metadata={13} bounds={14}",
                LayoutX,
                LayoutY,
                BlockName,
                CandidateUnitCount,
                CandidateTriangleCount,
                StockCandidateBucketCount,
                TotalBindingCount,
                AtlasBindingCount,
                NativeBindingCount,
                VertexCount,
                IndexCount,
                UInt16Valid,
                MeshBytes,
                BindingMetadataBytes,
                LocalBounds.ToUnityBounds());
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3AEditorResult
    {
        public bool Executed;
        public bool Passed;
        public string Failure;
        public string Season;
        public int PageCap;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int FullStockCandidateBuckets;
        public int FullH1Bindings;
        public long FullCandidateTriangles;
        public long FullCandidateUnits;
        public int FullOnlyAtlasPageCount;
        public int FullOnlyNativeResourceCount;
        public long FullOnlyAtlasBytes;
        public long FullOnlyNativeBytes;
        public long FullOnlyTextureBytes;
        public long FullOnlyMeshVertexBytes;
        public long FullOnlyMeshIndexBytes;
        public long FullOnlyMeshBytes;
        public long FullOnlyMetadataBytes;
        public long FullOnlyStagingPeakBytes;
        public long FullOnlyTotalBytes;
        public bool NoGlobalPoolCounted;
        public List<PortableRuntimeV2StageDR3AFullRmbMetric> FullRmbs =
            new List<PortableRuntimeV2StageDR3AFullRmbMetric>();

        public string FormatSummary()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "D-R3A Full shadow: executed={0} passed={1} season={2} cap={3} Full={4} Partial={5} stockBuckets={6} H1Bindings={7} fullTriangles={8} atlas={9}/{10:N0} native={11}/{12:N0} mesh={13:N0} metadata={14:N0} staging={15:N0} total={16:N0} noGlobalPool={17} failure={18}",
                Executed,
                Passed,
                Season,
                PageCap,
                FullRmbCount,
                PartialRmbCount,
                FullStockCandidateBuckets,
                FullH1Bindings,
                FullCandidateTriangles,
                FullOnlyAtlasPageCount,
                FullOnlyAtlasBytes,
                FullOnlyNativeResourceCount,
                FullOnlyNativeBytes,
                FullOnlyMeshBytes,
                FullOnlyMetadataBytes,
                FullOnlyStagingPeakBytes,
                FullOnlyTotalBytes,
                NoGlobalPoolCounted,
                Failure ?? string.Empty);
        }
    }

    /// <summary>
    /// Ephemeral Editor-session handoff produced by the authoritative D-R3A
    /// source path. This is deliberately a qualification manifest, not a
    /// cooked runtime pack: it contains only the selected-season Full-RMB
    /// plans, the exact identity rows they reference, and the already-proven
    /// physical pages needed by those rows. It also carries the minimum
    /// deterministic Partial34 identity/page closure required by the live
    /// provider; the Full-only fields retain their original meaning. The live
    /// bridge uses it to avoid enumerating the global location population or
    /// running a second planner while Play Mode is active.
    /// </summary>
    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest
    {
        public const int CurrentSchema = 2;

        public int Schema = CurrentSchema;
        public PortableRuntimeV2ExteriorSeason Season;
        public string Climate;
        public int PageCap;
        public int FullRmbCount;
        public int PartialRmbCount;
        public int FullStockCandidateBuckets;
        public int FullCandidateUnits;
        public long FullCandidateTriangles;
        public int FullBindingCount;
        public int FullAtlasBindingCount;
        public int FullNativeBindingCount;
        public int T2GlobalPageCount;
        public int ReferencedPageCount;
        public string T2TopologyHash;
        public bool GlobalMisc3dBoundary;
        public bool GlobalDoorBoundary;
        public long FullOnlyTotalBytes;
        public List<PortableRuntimeV2StageDR2CH1RmbPlan> FullRmbs =
            new List<PortableRuntimeV2StageDR2CH1RmbPlan>();
        public List<PortableRuntimeV2StageDR2CIdentity> Identities =
            new List<PortableRuntimeV2StageDR2CIdentity>();
        public List<PortableRuntimeV2StageDR2DPhysicalPage> PhysicalPages =
            new List<PortableRuntimeV2StageDR2DPhysicalPage>();
        public int PartialIdentityCount;
        public int PartialReferencedPageCount;
        public List<string> PartialIdentityKeys = new List<string>();
        public List<PortableRuntimeV2StageDR2CIdentity> PartialIdentities =
            new List<PortableRuntimeV2StageDR2CIdentity>();
        public List<PortableRuntimeV2StageDR2DPhysicalPage> PartialPhysicalPages =
            new List<PortableRuntimeV2StageDR2DPhysicalPage>();

        public bool IsValid
        {
            get
            {
                return Schema == CurrentSchema &&
                    (Season == PortableRuntimeV2ExteriorSeason.SummerEffective ||
                     Season == PortableRuntimeV2ExteriorSeason.Winter) &&
                    PageCap == PortableRuntimeV2ExteriorH1Contract.PageCap &&
                    FullRmbCount == PortableRuntimeV2ExteriorH1Contract.FullRmbCount &&
                    PartialRmbCount == PortableRuntimeV2ExteriorH1Contract.PartialRmbCount &&
                    FullStockCandidateBuckets == PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount &&
                    FullBindingCount == PortableRuntimeV2ExteriorH1Contract.FullBindingCount &&
                    FullRmbs != null && FullRmbs.Count == FullRmbCount &&
                    Identities != null && Identities.Count > 0 &&
                    PhysicalPages != null && PhysicalPages.Count > 0 &&
                    T2GlobalPageCount > 0 &&
                    ReferencedPageCount == PhysicalPages.Count &&
                    PartialIdentityKeys != null &&
                    PartialIdentityKeys.Count == PartialIdentityCount &&
                    PartialIdentityCount > 0 &&
                    HasUniqueNonEmptyKeys(PartialIdentityKeys) &&
                    HasMatchingIdentityRows(PartialIdentityKeys, PartialIdentities) &&
                    PartialPhysicalPages != null &&
                    PartialPhysicalPages.Count == PartialReferencedPageCount &&
                    PartialReferencedPageCount > 0 &&
                    PartialReferencedPageCount <= T2GlobalPageCount &&
                    HasUsablePhysicalPages(PartialPhysicalPages) &&
                    !string.IsNullOrEmpty(T2TopologyHash);
            }
        }

        private static bool HasUniqueNonEmptyKeys(List<string> keys)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
                if (string.IsNullOrEmpty(keys[i]) || !seen.Add(keys[i]))
                    return false;
            return true;
        }

        private static bool HasMatchingIdentityRows(
            List<string> keys,
            List<PortableRuntimeV2StageDR2CIdentity> rows)
        {
            if (keys == null || rows == null || keys.Count != rows.Count)
                return false;
            HashSet<string> expected = new HashSet<string>(keys, StringComparer.Ordinal);
            if (expected.Count != keys.Count)
                return false;
            for (int i = 0; i < rows.Count; i++)
                if (rows[i] == null || string.IsNullOrEmpty(rows[i].Key) || !expected.Remove(rows[i].Key))
                    return false;
            return expected.Count == 0;
        }

        private static bool HasUsablePhysicalPages(
            List<PortableRuntimeV2StageDR2DPhysicalPage> pages)
        {
            for (int i = 0; i < pages.Count; i++)
                if (pages[i] == null || pages[i].Impossible || pages[i].Entries == null)
                    return false;
            return true;
        }
    }

    [Serializable]
    public sealed class PortableRuntimeV2StageDR3CSeasonPreparationResult
    {
        public bool Executed;
        public bool Passed;
        public string Failure;
        public PortableRuntimeV2StageDR3AEditorResult Summer;
        public PortableRuntimeV2StageDR3AEditorResult Winter;
    }

    /// <summary>
    /// Editor-only in-memory adapter. It consumes the already-authoritative
    /// D-R2G T2 contract and the D-R2D topology helper as a deterministic
    /// projection check; it does not run in the production assembly and does
    /// not serialize a cooked pack.
    /// </summary>
    public sealed class PortableRuntimeV2StageDR3AEditorAdapter :
        IPortableRuntimeV2ExteriorH1PreparedPayloadProvider
    {
        private sealed class BindingBuild
        {
            public PortableRuntimeV2H1BindingDescriptor Descriptor;
            public List<int> Indices = new List<int>();
            public int TriangleCount;
        }

        private sealed class CanonicalT2ResourcePlan
        {
            public PortableRuntimeV2StageDR2DAtlasProofResult Topology;
            public Dictionary<string, PortableRuntimeV2StageDR2DPhysicalPage> PageByKey =
                new Dictionary<string, PortableRuntimeV2StageDR2DPhysicalPage>(StringComparer.Ordinal);
            public Dictionary<string, PortableRuntimeV2StageDSourcePixels> SourceByKey =
                new Dictionary<string, PortableRuntimeV2StageDSourcePixels>(StringComparer.Ordinal);
        }

        private struct VertexKey : IEquatable<VertexKey>
        {
            public string VisualUnitId;
            public int SourceVertexIndex;
            public string BindingIdentity;

            public bool Equals(VertexKey other)
            {
                return string.Equals(VisualUnitId, other.VisualUnitId, StringComparison.Ordinal) &&
                    SourceVertexIndex == other.SourceVertexIndex &&
                    string.Equals(BindingIdentity, other.BindingIdentity, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is VertexKey && Equals((VertexKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = VisualUnitId == null ? 0 : VisualUnitId.GetHashCode();
                    hash = (hash * 397) ^ SourceVertexIndex;
                    return (hash * 397) ^ (BindingIdentity == null ? 0 : BindingIdentity.GetHashCode());
                }
            }
        }

        private readonly Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> payloads =
            new Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload>(StringComparer.Ordinal);
        private readonly Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> partialPayloads =
            new Dictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload>(StringComparer.Ordinal);
        private readonly Dictionary<string, PortableRuntimeV2H1PreparedTexture> textureCache =
            new Dictionary<string, PortableRuntimeV2H1PreparedTexture>(StringComparer.Ordinal);
        private readonly HashSet<string> candidateEffectiveIdentityKeys =
            new HashSet<string>(StringComparer.Ordinal);
        private PortableRuntimeV2StageDR3AEditorResult lastResult;

        public PortableRuntimeV2StageDR3AEditorResult LastResult
        {
            get { return lastResult; }
        }

        public IReadOnlyList<PortableRuntimeV2StageDR3AFullRmbMetric> FullRmbMetrics
        {
            get { return lastResult == null ? null : lastResult.FullRmbs; }
        }

        /// <summary>
        /// Read-only copies of the prepared provider surface used by the
        /// Editor qualification harness for on-demand inspection. Returning
        /// new lists keeps the adapter dictionaries private and bounded.
        /// </summary>
        public IReadOnlyList<string> PreparedPayloadIdentities
        {
            get { return new List<string>(payloads.Keys); }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> PreparedPayloads
        {
            get { return new List<PortableRuntimeV2ExteriorH1PreparedPayload>(payloads.Values); }
        }

        public IReadOnlyList<PortableRuntimeV2ExteriorH1PreparedPayload> PreparedPartialPayloads
        {
            get { return new List<PortableRuntimeV2ExteriorH1PreparedPayload>(partialPayloads.Values); }
        }

        public IReadOnlyList<PortableRuntimeV2H1PreparedTexture> PreparedTextures
        {
            get { return new List<PortableRuntimeV2H1PreparedTexture>(textureCache.Values); }
        }

        /// <summary>
        /// Releases temporary editor-created textures held by this provider.
        /// A caller must invoke this only after any shadow manager using the
        /// provider has retired its leases, because the manager owns textures
        /// after successful preparation.
        /// </summary>
        public void Dispose()
        {
            HashSet<int> destroyed = new HashSet<int>();
            foreach (KeyValuePair<string, PortableRuntimeV2H1PreparedTexture> pair in textureCache)
            {
                Texture2D texture = pair.Value == null ? null : pair.Value.Texture;
                if (texture == null || !destroyed.Add(texture.GetInstanceID()))
                    continue;
                if (EditorApplication.isPlaying)
                    UnityEngine.Object.Destroy(texture);
                else
                    UnityEngine.Object.DestroyImmediate(texture);
            }
            textureCache.Clear();
            candidateEffectiveIdentityKeys.Clear();
            payloads.Clear();
            partialPayloads.Clear();
            lastResult = null;
        }

        public bool TryGetPreparedPayload(
            PortableRuntimeV2ExteriorH1PreparedPayloadRequest request,
            out PortableRuntimeV2ExteriorH1PreparedPayload payload,
            out string error)
        {
            payload = null;
            error = null;
            PortableRuntimeV2ExteriorH1PreparedPayload candidate;
            if (!payloads.TryGetValue(request.RmbIdentity, out candidate))
            {
                error = "Editor D-R3A adapter has no prepared Full-RMB payload for " + request.RmbIdentity;
                return false;
            }
            if (!candidate.Token.HasSameWorldAndContentEpoch(request.Token) ||
                (request.RequireExactVisibilityRevision && candidate.Token != request.Token))
            {
                error = "Editor D-R3A adapter payload token is stale.";
                return false;
            }
            payload = candidate;
            return true;
        }

        [MenuItem("Portable Runtime V2/Stage D-R3A/Build Canonical Full-RMB Shadow Payloads")]
        public static void BuildCanonicalMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("D-R3A adapter requires Play Mode to remain stopped.");
                return;
            }
            PortableRuntimeV2GenerationToken generationToken = new PortableRuntimeV2GenerationToken(
                new WorldGenerationId(1),
                new VisibilityRevision(1));
            PortableRuntimeV2ExteriorVisualContentTracker tracker =
                new PortableRuntimeV2ExteriorVisualContentTracker();
            tracker.ObserveEffectiveSeason(PortableRuntimeV2ExteriorSeason.SummerEffective);
            PortableRuntimeV2ExteriorVisualContentToken token = tracker.Capture(generationToken);
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                BuildCanonicalFullShadow(token);
            Debug.Log(adapter.LastResult.FormatSummary());
        }

        public static PortableRuntimeV2StageDR3AEditorAdapter BuildCanonicalFullShadow(
            PortableRuntimeV2ExteriorVisualContentToken token)
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                new PortableRuntimeV2StageDR3AEditorAdapter();
            adapter.BuildCanonical(token);
            return adapter;
        }

        public static PortableRuntimeV2StageDR3AEditorAdapter BuildCanonicalPartialShadow(
            PortableRuntimeV2ExteriorVisualContentToken token)
        {
            return BuildCanonicalPartialShadow(token, null);
        }

        public static PortableRuntimeV2StageDR3AEditorAdapter BuildCanonicalPartialShadow(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2GResult demandResidentResult)
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                new PortableRuntimeV2StageDR3AEditorAdapter();
            adapter.BuildCanonicalPartial(token, demandResidentResult);
            return adapter;
        }

        /// <summary>
        /// Builds the current-season Full payloads from the compact
        /// authoritative manifest created by the stopped-Play-Mode D-R3A
        /// path. No global location enumeration or atlas planning occurs in
        /// this path.
        /// </summary>
        public static PortableRuntimeV2StageDR3AEditorAdapter BuildLiveFullShadow(
            PortableRuntimeV2ExteriorVisualContentToken token)
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                new PortableRuntimeV2StageDR3AEditorAdapter();
            adapter.BuildLive(token);
            return adapter;
        }

        /// <summary>
        /// Builds the current-season Partial34 payloads from the already
        /// accepted D-R2C/D-R2G canonical plans while Play Mode is running.
        /// This is the live counterpart of BuildCanonicalPartial; it does
        /// not rebuild or broaden the Full30 packet/provider surface.
        /// </summary>
        public static PortableRuntimeV2StageDR3AEditorAdapter BuildLivePartialShadow(
            PortableRuntimeV2ExteriorVisualContentToken token)
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                new PortableRuntimeV2StageDR3AEditorAdapter();
            adapter.BuildLivePartial(token, null);
            return adapter;
        }

        /// <summary>
        /// Builds the current-season Partial34 payloads from the authoritative
        /// D-R3C manifest already captured by the live bridge. The manifest
        /// carries the stopped D-R2G/T2 topology; it must be supplied rather
        /// than recomputed while Play Mode is running.
        /// </summary>
        public static PortableRuntimeV2StageDR3AEditorAdapter BuildLivePartialShadow(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest)
        {
            PortableRuntimeV2StageDR3AEditorAdapter adapter =
                new PortableRuntimeV2StageDR3AEditorAdapter();
            adapter.BuildLivePartial(token, manifest);
            return adapter;
        }

        /// <summary>
        /// Prepares both effective-season qualification manifests while Play
        /// Mode is stopped. The next live session can then select the actual
        /// current season without changing WorldTime or rebuilding a global
        /// plan in Play Mode.
        /// </summary>
        public static PortableRuntimeV2StageDR3CSeasonPreparationResult
            PrepareLiveAuthoritativeSeasonManifests()
        {
            PortableRuntimeV2StageDR3CSeasonPreparationResult result =
                new PortableRuntimeV2StageDR3CSeasonPreparationResult();
            try
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException(
                        "D-R3C authoritative season preparation requires Play Mode to remain stopped.");

                PortableRuntimeV2GenerationToken generationToken = new PortableRuntimeV2GenerationToken(
                    new WorldGenerationId(1),
                    new VisibilityRevision(1));
                PortableRuntimeV2ExteriorSeason[] seasons =
                {
                    PortableRuntimeV2ExteriorSeason.SummerEffective,
                    PortableRuntimeV2ExteriorSeason.Winter,
                };
                for (int i = 0; i < seasons.Length; i++)
                {
                    PortableRuntimeV2ExteriorVisualContentTracker tracker =
                        new PortableRuntimeV2ExteriorVisualContentTracker();
                    tracker.ObserveEffectiveSeason(seasons[i]);
                    PortableRuntimeV2StageDR3AEditorAdapter adapter =
                        BuildCanonicalFullShadow(tracker.Capture(generationToken));
                    try
                    {
                        if (seasons[i] == PortableRuntimeV2ExteriorSeason.SummerEffective)
                            result.Summer = adapter.LastResult;
                        else
                            result.Winter = adapter.LastResult;
                        if (adapter.LastResult == null || !adapter.LastResult.Passed)
                            throw new InvalidOperationException(
                                "D-R3A authoritative " + seasons[i] + " preparation failed: " +
                                (adapter.LastResult == null ? "no result" : adapter.LastResult.Failure));
                    }
                    finally
                    {
                        adapter.Dispose();
                    }
                }
                result.Executed = true;
                result.Passed = result.Summer != null && result.Summer.Passed &&
                    result.Winter != null && result.Winter.Passed;
            }
            catch (Exception exception)
            {
                result.Executed = true;
                result.Passed = false;
                result.Failure = exception.ToString();
            }
            return result;
        }

        [MenuItem("Portable Runtime V2/Stage D-R3C/Prepare Summer and Winter Live Manifests")]
        public static void PrepareLiveAuthoritativeSeasonManifestsMenu()
        {
            PortableRuntimeV2StageDR3CSeasonPreparationResult result =
                PrepareLiveAuthoritativeSeasonManifests();
            if (result.Passed)
                Debug.Log("D-R3C authoritative Summer/Winter live manifests prepared.");
            else
                Debug.LogError("D-R3C authoritative live-manifest preparation failed: " + result.Failure);
        }

        private void BuildCanonical(PortableRuntimeV2ExteriorVisualContentToken token)
        {
            lastResult = new PortableRuntimeV2StageDR3AEditorResult
            {
                PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                Season = token.EffectiveSeason.ToString(),
                NoGlobalPoolCounted = true,
            };
            try
            {
                if (!token.IsValid)
                    throw new InvalidOperationException("D-R3A adapter requires a valid shadow token.");
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("D-R3A adapter requires Play Mode to remain stopped.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("D-R3A adapter requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                    !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                    throw new InvalidOperationException("D-R3A adapter requires ready Daggerfall readers.");

                PortableRuntimeV2StageDR1CensusResult census =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
                censusForBoundary = new PortableRuntimeV2StageDR1RmbAnalysis[census.Rmbs.Count];
                censusForBoundaryDoor = false;
                for (int r = 0; r < census.Rmbs.Count; r++)
                {
                    censusForBoundary[r] = census.Rmbs[r];
                    for (int u = 0; u < census.Rmbs[r].AllVisualUnits.Length; u++)
                        censusForBoundaryDoor |= census.Rmbs[r].AllVisualUnits[u].ParentRecordHasDoorSemantics;
                }
                PortableRuntimeV2StageDR2CResult d2c =
                    PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                PortableRuntimeV2StageDR2GResult d2g =
                    PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
                if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                    throw new InvalidOperationException(
                        "D-R2G authoritative T2 result is not available; D-R3A refuses to invent a second planner.");
                PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(d2c, token.EffectiveSeason);
                if (seasonPlan == null)
                    throw new InvalidOperationException("D-R2C did not produce the selected canonical T2 season plan.");

                lastResult.FullRmbCount = seasonPlan.FullRmbCount;
                lastResult.FullStockCandidateBuckets = seasonPlan.OriginalStockCandidateBuckets;
                lastResult.FullH1Bindings = d2g.T2FullH1Submissions;
                if (lastResult.FullRmbCount != PortableRuntimeV2ExteriorH1Contract.FullRmbCount ||
                    lastResult.FullStockCandidateBuckets != PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount ||
                    lastResult.FullH1Bindings != PortableRuntimeV2ExteriorH1Contract.FullBindingCount ||
                    d2g.T2PartialH1Submissions != 597 ||
                    d2g.T2WholeCityProjectedSubmissions != 1146)
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "D-R3A authoritative reconciliation failed: Full={0}, buckets={1}, bindings={2}, partialH1={3}, wholeCity={4}.",
                        lastResult.FullRmbCount,
                        lastResult.FullStockCandidateBuckets,
                        lastResult.FullH1Bindings,
                        d2g.T2PartialH1Submissions,
                        d2g.T2WholeCityProjectedSubmissions));

                lastResult.PartialRmbCount = CountCoverage(
                    d2c.H1Seasons,
                    PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable);
                if (lastResult.PartialRmbCount != PortableRuntimeV2ExteriorH1Contract.PartialRmbCount)
                    throw new InvalidOperationException("D-R3A expected 34 Partial RMBs but measured " + lastResult.PartialRmbCount + ".");

                Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                    BuildIdentityIndex(d2c);
                CanonicalT2ResourcePlan t2ResourcePlan = BuildCanonicalT2ResourcePlan(
                    d2c,
                    d2g,
                    token,
                    identities,
                    dfUnity);
                for (int i = 0; i < seasonPlan.FullRmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.FullRmbs[i];
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = FindRmb(census, plan.BlockName, plan.LayoutX, plan.LayoutY);
                    if (rmb == null)
                        throw new InvalidOperationException("D-R1 census did not contain Full RMB " + plan.BlockName + ".");
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = BuildPayload(
                        token,
                        seasonPlan,
                        plan,
                        rmb,
                        identities,
                        dfUnity,
                        t2ResourcePlan);
                    payloads.Add(payload.RmbIdentity, payload);
                    PortableRuntimeV2StageDR3AFullRmbMetric metric = BuildMetric(payload);
                    lastResult.FullRmbs.Add(metric);
                    lastResult.FullCandidateUnits += metric.CandidateUnitCount;
                    lastResult.FullCandidateTriangles += metric.CandidateTriangleCount;
                    lastResult.FullOnlyMeshVertexBytes += metric.MeshBytes - (long)metric.IndexCount * 2L;
                    lastResult.FullOnlyMeshIndexBytes += (long)metric.IndexCount * 2L;
                    lastResult.FullOnlyMeshBytes += metric.MeshBytes;
                    lastResult.FullOnlyMetadataBytes += metric.BindingMetadataBytes;
                }

                ReconcileMemory(lastResult);
                int measuredBindings = 0;
                for (int i = 0; i < lastResult.FullRmbs.Count; i++)
                    measuredBindings += lastResult.FullRmbs[i].TotalBindingCount;
                if (measuredBindings != lastResult.FullH1Bindings)
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "D-R3A Full-RMB submission reconciliation failed after geometry preparation: measured={0}, authoritative={1}.",
                        measuredBindings,
                        lastResult.FullH1Bindings));
                lastResult.Executed = true;
                lastResult.Passed = payloads.Count == PortableRuntimeV2ExteriorH1Contract.FullRmbCount &&
                    lastResult.FullRmbs.Count == PortableRuntimeV2ExteriorH1Contract.FullRmbCount &&
                    lastResult.FullStockCandidateBuckets == PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount &&
                    lastResult.FullH1Bindings == PortableRuntimeV2ExteriorH1Contract.FullBindingCount &&
                    lastResult.PartialRmbCount == PortableRuntimeV2ExteriorH1Contract.PartialRmbCount &&
                    lastResult.NoGlobalPoolCounted;
                if (lastResult.Passed)
                    StoreLiveManifest(
                        token,
                        d2g,
                        seasonPlan,
                        identities,
                        t2ResourcePlan);
            }
            catch (Exception exception)
            {
                lastResult.Failure = exception.GetType().Name + ": " + exception.Message;
                lastResult.Executed = true;
                lastResult.Passed = false;
            }
        }

        private void BuildCanonicalPartial(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2GResult suppliedDemandResidentResult)
        {
            lastResult = new PortableRuntimeV2StageDR3AEditorResult
            {
                PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                Season = token.EffectiveSeason.ToString(),
                NoGlobalPoolCounted = true,
            };
            try
            {
                if (!token.IsValid)
                    throw new InvalidOperationException("D-R6B adapter requires a valid shadow token.");
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("D-R6B adapter requires Play Mode to remain stopped.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("D-R6B adapter requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                    !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                    throw new InvalidOperationException("D-R6B adapter requires ready Daggerfall readers.");

                PortableRuntimeV2StageDR1CensusResult census =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensus();
                censusForBoundary = new PortableRuntimeV2StageDR1RmbAnalysis[census.Rmbs.Count];
                censusForBoundaryDoor = false;
                for (int r = 0; r < census.Rmbs.Count; r++)
                {
                    censusForBoundary[r] = census.Rmbs[r];
                    for (int u = 0; u < census.Rmbs[r].AllVisualUnits.Length; u++)
                        censusForBoundaryDoor |= census.Rmbs[r].AllVisualUnits[u].ParentRecordHasDoorSemantics;
                }

                PortableRuntimeV2StageDR2CResult d2c =
                    PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
                if (d2c == null || !d2c.EnumerationComplete || !d2c.EffectiveIdentityClosureComplete)
                    d2c = PortableRuntimeV2StageDR2CGlobalCensus.RunCanonicalAudit();
                PortableRuntimeV2StageDR2GResult d2g = suppliedDemandResidentResult ??
                    PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
                if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                    throw new InvalidOperationException(
                        "D-R6B requires the established successful D-R2G result before Partial preparation.");
                PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(d2c, token.EffectiveSeason);
                if (seasonPlan == null)
                    throw new InvalidOperationException("D-R6B did not find the selected canonical T2 season plan.");

                lastResult.PartialRmbCount = CountCoverage(
                    d2c.H1Seasons,
                    PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable);
                if (lastResult.PartialRmbCount != PortableRuntimeV2ExteriorH1Contract.PartialRmbCount)
                    throw new InvalidOperationException("D-R6B expected 34 Partial RMBs but measured " + lastResult.PartialRmbCount + ".");

                Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(d2c);
                CanonicalT2ResourcePlan t2ResourcePlan = BuildCanonicalT2ResourcePlan(
                    d2c,
                    d2g,
                    token,
                    identities,
                    dfUnity);
                for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.Rmbs[i];
                    if (plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                        continue;
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = FindRmb(
                        census,
                        plan.BlockName,
                        plan.LayoutX,
                        plan.LayoutY);
                    if (rmb == null)
                        throw new InvalidOperationException("D-R1 census did not contain Partial RMB " + plan.BlockName + ".");
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = BuildPayload(
                        token,
                        seasonPlan,
                        plan,
                        rmb,
                        identities,
                        dfUnity,
                        t2ResourcePlan);
                    partialPayloads.Add(payload.RmbIdentity, payload);
                }

                int candidateBuckets = 0;
                int candidateUnits = 0;
                long candidateTriangles = 0L;
                foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in partialPayloads)
                {
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = pair.Value;
                    candidateBuckets += payload.Coverage.StockCandidateBucketCount;
                    candidateUnits += payload.Coverage.CandidateUnitCount;
                    candidateTriangles += payload.Coverage.CandidateTriangleCount;
                }
                if (partialPayloads.Count != PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount ||
                    candidateBuckets != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount ||
                    candidateUnits != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount ||
                    candidateTriangles != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount)
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "D-R6B Partial payload census did not reconcile: RMBs={0}, buckets={1}, units={2}, triangles={3}.",
                        partialPayloads.Count,
                        candidateBuckets,
                        candidateUnits,
                        candidateTriangles));

                lastResult.Executed = true;
                lastResult.Passed = true;
            }
            catch (Exception exception)
            {
                lastResult.Failure = exception.GetType().Name + ": " + exception.Message;
                lastResult.Executed = true;
                lastResult.Passed = false;
            }
        }

        private void BuildLive(PortableRuntimeV2ExteriorVisualContentToken token)
        {
            lastResult = new PortableRuntimeV2StageDR3AEditorResult
            {
                PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                Season = token.EffectiveSeason.ToString(),
                NoGlobalPoolCounted = true,
            };
            try
            {
                if (!token.IsValid)
                    throw new InvalidOperationException("D-R3C live adapter requires a valid shadow token.");
                if (!EditorApplication.isPlaying)
                    throw new InvalidOperationException("D-R3C live adapter requires Play Mode.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("D-R3C live adapter requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                    !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                    throw new InvalidOperationException("D-R3C live adapter requires ready Daggerfall readers.");

                PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest;
                string manifestError;
                if (!PortableRuntimeV2StageDR3CLiveManifestStore.TryLoad(
                    token.EffectiveSeason,
                    out manifest,
                    out manifestError))
                    throw new InvalidOperationException(manifestError);
                if (!manifest.IsValid)
                    throw new InvalidOperationException("D-R3C live manifest failed its structural contract.");

                // This is the same source-record analyzer as D-R3A, narrowed
                // to the canonical Daggerfall source location. It does not
                // enumerate world locations or construct scene objects.
                PortableRuntimeV2StageDR1CensusResult census =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensusForLive();
                if (census.MapId != 1291010263 || census.Rmbs.Count != 64)
                    throw new InvalidOperationException(
                        "D-R3C live source census did not reconcile to canonical Daggerfall/64 RMBs.");
                censusForBoundary = new PortableRuntimeV2StageDR1RmbAnalysis[census.Rmbs.Count];
                for (int r = 0; r < census.Rmbs.Count; r++)
                    censusForBoundary[r] = census.Rmbs[r];
                censusForBoundaryDoor = manifest.GlobalDoorBoundary;

                Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                    BuildIdentityIndex(manifest.Identities);
                CanonicalT2ResourcePlan t2ResourcePlan = BuildLiveT2ResourcePlan(
                    manifest,
                    token,
                    dfUnity,
                    identities,
                    false);
                PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan =
                    BuildSeasonPlanFromManifest(manifest);

                lastResult.FullRmbCount = manifest.FullRmbCount;
                lastResult.PartialRmbCount = manifest.PartialRmbCount;
                lastResult.FullStockCandidateBuckets = manifest.FullStockCandidateBuckets;
                lastResult.FullH1Bindings = manifest.FullBindingCount;
                if (lastResult.FullRmbCount != PortableRuntimeV2ExteriorH1Contract.FullRmbCount ||
                    lastResult.PartialRmbCount != PortableRuntimeV2ExteriorH1Contract.PartialRmbCount ||
                    lastResult.FullStockCandidateBuckets != PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount ||
                    lastResult.FullH1Bindings != PortableRuntimeV2ExteriorH1Contract.FullBindingCount)
                    throw new InvalidOperationException("D-R3C live manifest does not carry the D-R3A Full contract.");

                for (int i = 0; i < seasonPlan.FullRmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.FullRmbs[i];
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = FindRmb(census, plan.BlockName, plan.LayoutX, plan.LayoutY);
                    if (rmb == null)
                        throw new InvalidOperationException("D-R3C live source census omitted Full RMB " + plan.BlockName + ".");
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = BuildPayload(
                        token,
                        seasonPlan,
                        plan,
                        rmb,
                        identities,
                        dfUnity,
                        t2ResourcePlan);
                    payloads.Add(payload.RmbIdentity, payload);
                    PortableRuntimeV2StageDR3AFullRmbMetric metric = BuildMetric(payload);
                    lastResult.FullRmbs.Add(metric);
                    lastResult.FullCandidateUnits += metric.CandidateUnitCount;
                    lastResult.FullCandidateTriangles += metric.CandidateTriangleCount;
                    lastResult.FullOnlyMeshVertexBytes += metric.MeshBytes - (long)metric.IndexCount * 2L;
                    lastResult.FullOnlyMeshIndexBytes += (long)metric.IndexCount * 2L;
                    lastResult.FullOnlyMeshBytes += metric.MeshBytes;
                    lastResult.FullOnlyMetadataBytes += metric.BindingMetadataBytes;
                }

                ReconcileMemory(lastResult);
                int measuredBindings = 0;
                for (int i = 0; i < lastResult.FullRmbs.Count; i++)
                    measuredBindings += lastResult.FullRmbs[i].TotalBindingCount;
                if (measuredBindings != lastResult.FullH1Bindings ||
                    lastResult.FullCandidateUnits != manifest.FullCandidateUnits ||
                    lastResult.FullCandidateTriangles != manifest.FullCandidateTriangles ||
                    lastResult.FullOnlyTotalBytes != manifest.FullOnlyTotalBytes)
                    throw new InvalidOperationException(
                        "D-R3C live payload preparation did not reconcile to the cached D-R3A source contract.");
                lastResult.Executed = true;
                lastResult.Passed = payloads.Count == manifest.FullRmbCount &&
                    lastResult.FullRmbs.Count == manifest.FullRmbCount &&
                    lastResult.NoGlobalPoolCounted;
            }
            catch (Exception exception)
            {
                lastResult.Failure = exception.GetType().Name + ": " + exception.Message;
                lastResult.Executed = true;
                lastResult.Passed = false;
            }
        }

        private void BuildLivePartial(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest)
        {
            lastResult = new PortableRuntimeV2StageDR3AEditorResult
            {
                PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                Season = token.EffectiveSeason.ToString(),
                NoGlobalPoolCounted = true,
            };
            try
            {
                if (!token.IsValid)
                    throw new InvalidOperationException("D-R6D adapter requires a valid content token.");
                if (!EditorApplication.isPlaying)
                    throw new InvalidOperationException("D-R6D adapter requires Play Mode.");
                if (DaggerfallUnity.Settings.AssetInjection)
                    throw new InvalidOperationException("D-R6D adapter requires AssetInjection=false.");
                DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
                if (dfUnity == null || !dfUnity.IsReady || dfUnity.ContentReader == null ||
                    !dfUnity.ContentReader.IsReady || dfUnity.MeshReader == null || !dfUnity.MeshReader.IsReady)
                    throw new InvalidOperationException("D-R6D adapter requires ready Daggerfall readers.");

                PortableRuntimeV2StageDR2CResult d2c =
                    PortableRuntimeV2StageDR2CGlobalCensus.LastResult;
                if (d2c == null || !d2c.EnumerationComplete ||
                    !d2c.EffectiveIdentityClosureComplete || d2c.H1Seasons == null)
                    throw new InvalidOperationException(
                        "D-R6D requires the established successful D-R2C result; it will not run a second census in Play Mode.");
                PortableRuntimeV2StageDR2GResult d2g =
                    PortableRuntimeV2StageDR2GDemandResidentArchitecture.LastResult;
                if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
                    throw new InvalidOperationException(
                        "D-R6D requires the established successful D-R2G result before Partial preparation.");
                string handoffError;
                if (!TryValidateLivePartialHandoff(token, manifest, d2g, out handoffError))
                    throw new InvalidOperationException(handoffError);

                PortableRuntimeV2StageDR1CensusResult census =
                    PortableRuntimeV2StageDR1Census.RunCanonicalDaggerfallCensusForLive();
                if (census.MapId != 1291010263 || census.Rmbs == null || census.Rmbs.Count != 64)
                    throw new InvalidOperationException(
                        "D-R6D live source census did not reconcile to canonical Daggerfall/64 RMBs.");
                censusForBoundary = new PortableRuntimeV2StageDR1RmbAnalysis[census.Rmbs.Count];
                censusForBoundaryDoor = false;
                for (int r = 0; r < census.Rmbs.Count; r++)
                {
                    censusForBoundary[r] = census.Rmbs[r];
                    for (int u = 0; u < census.Rmbs[r].AllVisualUnits.Length; u++)
                        censusForBoundaryDoor |= census.Rmbs[r].AllVisualUnits[u].ParentRecordHasDoorSemantics;
                }

                PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan = FindSeasonPlan(d2c, token.EffectiveSeason);
                if (seasonPlan == null || seasonPlan.Rmbs == null)
                    throw new InvalidOperationException("D-R6D did not find the selected canonical T2 season plan.");

                lastResult.FullRmbCount = seasonPlan.FullRmbCount;
                lastResult.PartialRmbCount = 0;
                lastResult.FullStockCandidateBuckets = seasonPlan.OriginalStockCandidateBuckets;
                lastResult.FullH1Bindings = d2g.T2FullH1Submissions;
                if (lastResult.FullRmbCount != PortableRuntimeV2ExteriorH1Contract.FullRmbCount ||
                    lastResult.FullStockCandidateBuckets != PortableRuntimeV2ExteriorH1Contract.FullStockCandidateBucketCount ||
                    lastResult.FullH1Bindings != PortableRuntimeV2ExteriorH1Contract.FullBindingCount ||
                    d2g.T2PartialH1Submissions != 597 ||
                    d2g.T2WholeCityProjectedSubmissions != 1146)
                    throw new InvalidOperationException(
                        "D-R6D live preparation did not reconcile to the accepted D-R2G Full/Partial submission contract.");

                Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities = BuildIdentityIndex(d2c);
                CanonicalT2ResourcePlan t2ResourcePlan = BuildLiveT2ResourcePlan(
                    manifest,
                    token,
                    dfUnity,
                    identities,
                    true);
                for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
                {
                    PortableRuntimeV2StageDR2CH1RmbPlan plan = seasonPlan.Rmbs[i];
                    if (plan == null || plan.Coverage != PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                        continue;
                    PortableRuntimeV2StageDR1RmbAnalysis rmb = FindRmb(
                        census,
                        plan.BlockName,
                        plan.LayoutX,
                        plan.LayoutY);
                    if (rmb == null)
                        throw new InvalidOperationException("D-R1 live census did not contain Partial RMB " + plan.BlockName + ".");
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = BuildPayload(
                        token,
                        seasonPlan,
                        plan,
                        rmb,
                        identities,
                        dfUnity,
                        t2ResourcePlan);
                    partialPayloads.Add(payload.RmbIdentity, payload);
                    lastResult.PartialRmbCount++;
                }

                int candidateBuckets = 0;
                int candidateUnits = 0;
                long candidateTriangles = 0L;
                foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in partialPayloads)
                {
                    PortableRuntimeV2ExteriorH1PreparedPayload payload = pair.Value;
                    candidateBuckets += payload.Coverage.StockCandidateBucketCount;
                    candidateUnits += payload.Coverage.CandidateUnitCount;
                    candidateTriangles += payload.Coverage.CandidateTriangleCount;
                }
                if (lastResult.PartialRmbCount != PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount ||
                    candidateBuckets != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateBucketCount ||
                    candidateUnits != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateUnitCount ||
                    candidateTriangles != PortableRuntimeV2ExteriorPartialContract.ExpectedCandidateTriangleCount)
                    throw new InvalidOperationException(string.Format(
                        CultureInfo.InvariantCulture,
                        "D-R6D live Partial payload census did not reconcile: RMBs={0}, buckets={1}, units={2}, triangles={3}.",
                        lastResult.PartialRmbCount,
                        candidateBuckets,
                        candidateUnits,
                        candidateTriangles));

                lastResult.Executed = true;
                lastResult.Passed = partialPayloads.Count == PortableRuntimeV2ExteriorPartialContract.ExpectedRmbCount &&
                    lastResult.NoGlobalPoolCounted;
            }
            catch (Exception exception)
            {
                lastResult.Failure = exception.GetType().Name + ": " + exception.Message;
                lastResult.Executed = true;
                lastResult.Passed = false;
            }
        }

        internal static bool TryValidateLivePartialHandoff(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            PortableRuntimeV2StageDR2GResult d2g,
            out string error)
        {
            error = null;
            if (!token.IsValid)
            {
                error = "D-R6D adapter requires a valid content token.";
                return false;
            }
            if (manifest == null || !manifest.IsValid)
            {
                error = "D-R6D requires a valid captured D-R3C authoritative season manifest.";
                return false;
            }
            if (manifest.Season != token.EffectiveSeason)
            {
                error = "D-R6D captured D-R3C manifest season does not match the live content token.";
                return false;
            }
            if (d2g == null || !d2g.Executed || !d2g.Passed || d2g.Cap512 == null)
            {
                error = "D-R6D requires the established successful D-R2G result before Partial preparation.";
                return false;
            }
            if (!d2g.Cap512.Executed || !d2g.Cap512.Passed ||
                d2g.Cap512.PageCap != PortableRuntimeV2ExteriorH1Contract.PageCap ||
                !d2g.Cap512.UsesDemandResidentAccounting ||
                !d2g.Cap512.NoGlobalPoolBytesCounted)
            {
                error = "D-R6D D-R2G cap512 topology result is not a valid demand-resident handoff.";
                return false;
            }

            bool winter = token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Winter;
            int expectedPageCount = winter
                ? d2g.Cap512.WinterGlobalPageCount
                : d2g.Cap512.SummerGlobalPageCount;
            string expectedTopologyHash = winter
                ? d2g.Cap512.WinterTopologyHash
                : d2g.Cap512.SummerTopologyHash;
            if (manifest.PageCap != d2g.Cap512.PageCap ||
                manifest.T2GlobalPageCount != expectedPageCount ||
                !string.Equals(manifest.T2TopologyHash, expectedTopologyHash, StringComparison.Ordinal))
            {
                error = string.Format(
                    CultureInfo.InvariantCulture,
                    "D-R6D captured D-R3C manifest does not reconcile to the D-R2G cap512 {0} topology.",
                    winter ? "Winter" : "Summer");
                return false;
            }
            return true;
        }

        internal static bool TryBuildLivePartialHandoffForTests(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            PortableRuntimeV2StageDR2GResult d2g,
            out int pageCount,
            out string topologyHash,
            out string error)
        {
            pageCount = 0;
            topologyHash = null;
            error = null;
            if (!TryValidateLivePartialHandoff(token, manifest, d2g, out error))
                return false;
            try
            {
                CanonicalT2ResourcePlan plan = BuildLiveT2ResourcePlan(
                    manifest,
                    token,
                    null,
                    new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal),
                    true);
                if (plan == null || plan.Topology == null || !plan.Topology.Passed)
                {
                    error = "D-R6D live manifest topology handoff did not produce a passed plan.";
                    return false;
                }
                pageCount = plan.Topology.PageCount;
                topologyHash = plan.Topology.PageTopologyHash;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        internal static bool TryResolveLivePartialAtlasIdentityForTests(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            PortableRuntimeV2StageDR2GResult d2g,
            string identityKey,
            out int pageId,
            out string error)
        {
            pageId = -1;
            error = null;
            if (!TryValidateLivePartialHandoff(token, manifest, d2g, out error))
                return false;
            if (manifest.PartialIdentityKeys == null ||
                !manifest.PartialIdentityKeys.Contains(identityKey))
            {
                error = "D-R3C Partial identity closure does not declare " + identityKey + ".";
                return false;
            }
            try
            {
                Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities =
                    BuildIdentityIndex(manifest.PartialIdentities);
                PortableRuntimeV2StageDR2CIdentity row;
                if (!identities.TryGetValue(identityKey, out row) || row == null || !row.FixedRectExact)
                {
                    error = "D-R3C Partial identity " + identityKey + " is not a valid atlas identity row.";
                    return false;
                }
                CanonicalT2ResourcePlan plan = BuildLiveT2ResourcePlan(
                    manifest,
                    token,
                    null,
                    identities,
                    true);
                PortableRuntimeV2StageDR2DPhysicalPage page;
                if (!plan.PageByKey.TryGetValue(identityKey, out page))
                {
                    error = "D-R2G global T2 topology omitted Partial identity " + identityKey + ".";
                    return false;
                }
                pageId = page.PageId;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static PortableRuntimeV2StageDR2CH1SeasonPlan BuildSeasonPlanFromManifest(
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest)
        {
            PortableRuntimeV2StageDR2CH1SeasonPlan plan = new PortableRuntimeV2StageDR2CH1SeasonPlan
            {
                Season = manifest.Season == PortableRuntimeV2ExteriorSeason.Winter ? "Winter" : "Summer",
                Climate = manifest.Climate,
                FullRmbCount = manifest.FullRmbCount,
                OriginalStockCandidateBuckets = manifest.FullStockCandidateBuckets,
                OwnershipExact = true,
                FullRmbs = manifest.FullRmbs,
            };
            return plan;
        }

        private static CanonicalT2ResourcePlan BuildLiveT2ResourcePlan(
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest,
            PortableRuntimeV2ExteriorVisualContentToken token,
            DaggerfallUnity dfUnity,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            bool includePartialClosure)
        {
            CanonicalT2ResourcePlan plan = new CanonicalT2ResourcePlan
            {
                Topology = new PortableRuntimeV2StageDR2DAtlasProofResult
                {
                    Executed = true,
                    Passed = true,
                    PageCap = manifest.PageCap,
                    PageCount = manifest.T2GlobalPageCount,
                    PageTopologyHash = manifest.T2TopologyHash,
                    PhysicalPages = manifest.PhysicalPages,
                },
            };
            HashSet<string> pageKeys = new HashSet<string>(StringComparer.Ordinal);
            AddLivePhysicalPages(
                plan,
                manifest.PhysicalPages,
                dfUnity,
                pageKeys,
                "D-R3C live manifest contains an invalid Full physical page.");
            if (includePartialClosure)
            {
                if (manifest.PartialIdentityKeys == null ||
                    manifest.PartialPhysicalPages == null ||
                    manifest.PartialIdentityCount != manifest.PartialIdentityKeys.Count ||
                    manifest.PartialReferencedPageCount != manifest.PartialPhysicalPages.Count)
                    throw new InvalidOperationException(
                        "D-R3C live manifest does not carry the established Partial identity/page closure.");
                AddLivePhysicalPages(
                    plan,
                    manifest.PartialPhysicalPages,
                    dfUnity,
                    pageKeys,
                    "D-R3C live manifest contains an invalid Partial physical page.");
            }
            for (int i = 0; i < manifest.Identities.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = manifest.Identities[i];
                if (row == null || string.IsNullOrEmpty(row.Key))
                    throw new InvalidOperationException("D-R3C live manifest contains an invalid identity row.");
                if (!identities.ContainsKey(row.Key))
                    identities.Add(row.Key, row);
            }
            return plan;
        }

        private static void AddLivePhysicalPages(
            CanonicalT2ResourcePlan plan,
            IList<PortableRuntimeV2StageDR2DPhysicalPage> pages,
            DaggerfallUnity dfUnity,
            HashSet<string> pageKeys,
            string invalidPageMessage)
        {
            if (pages == null)
                throw new InvalidOperationException(invalidPageMessage);
            for (int p = 0; p < pages.Count; p++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = pages[p];
                if (page == null || page.Impossible || page.Entries == null)
                    throw new InvalidOperationException(invalidPageMessage);
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[e];
                    if (entry == null || string.IsNullOrEmpty(entry.IdentityKey))
                        throw new InvalidOperationException(invalidPageMessage);
                    PortableRuntimeV2StageDR2DPhysicalPage existing;
                    if (plan.PageByKey.TryGetValue(entry.IdentityKey, out existing) &&
                        existing.PageId != page.PageId)
                        throw new InvalidOperationException(
                            "D-R3C live manifest maps one identity to multiple physical pages.");
                    plan.PageByKey[entry.IdentityKey] = page;
                    if (dfUnity != null && pageKeys.Add(entry.IdentityKey))
                        plan.SourceByKey.Add(entry.IdentityKey, LoadSource(dfUnity, entry.IdentityKey));
                }
            }
        }

        private void StoreLiveManifest(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2GResult d2g,
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            CanonicalT2ResourcePlan t2ResourcePlan)
        {
            PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest manifest =
                new PortableRuntimeV2StageDR3CAuthoritativeSeasonManifest
                {
                    Season = token.EffectiveSeason,
                    PageCap = PortableRuntimeV2ExteriorH1Contract.PageCap,
                    FullRmbCount = seasonPlan.FullRmbCount,
                    PartialRmbCount = PortableRuntimeV2ExteriorH1Contract.PartialRmbCount,
                    FullStockCandidateBuckets = seasonPlan.OriginalStockCandidateBuckets,
                    FullCandidateUnits = 0,
                    FullCandidateTriangles = 0,
                    FullBindingCount = 0,
                    FullAtlasBindingCount = 0,
                    FullNativeBindingCount = 0,
                    T2GlobalPageCount = t2ResourcePlan.Topology.PageCount,
                    ReferencedPageCount = 0,
                    Climate = seasonPlan.Climate,
                    T2TopologyHash = t2ResourcePlan.Topology.PageTopologyHash,
                    GlobalMisc3dBoundary = HasAnyClass(censusForBoundary, "RmbMisc3dProp"),
                    GlobalDoorBoundary = censusForBoundaryDoor,
                    FullRmbs = new List<PortableRuntimeV2StageDR2CH1RmbPlan>(seasonPlan.FullRmbs),
                };
            HashSet<string> referencedKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> pageIds = new HashSet<int>();
            for (int i = 0; i < payloads.Count; i++)
            {
                // The dictionary is intentionally enumerated below instead of
                // relying on Unity object order; identity is the contract.
            }
            foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in payloads)
            {
                PortableRuntimeV2ExteriorH1PreparedPayload payload = pair.Value;
                manifest.FullCandidateUnits += payload.Coverage.CandidateUnitCount;
                manifest.FullCandidateTriangles += payload.Coverage.CandidateTriangleCount;
                for (int b = 0; b < payload.Bindings.Count; b++)
                {
                    PortableRuntimeV2H1BindingDescriptor binding = payload.Bindings[b];
                    manifest.FullBindingCount++;
                    if (binding.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                    {
                        manifest.FullAtlasBindingCount++;
                        referencedKeys.Add(binding.SourceMaterialIdentity);
                        PortableRuntimeV2StageDR2DPhysicalPage page =
                            t2ResourcePlan.PageByKey[binding.SourceMaterialIdentity];
                        pageIds.Add(page.PageId);
                    }
                    else
                    {
                        manifest.FullNativeBindingCount++;
                        referencedKeys.Add(binding.SourceMaterialIdentity);
                    }
                }
            }
            // A binding descriptor identifies the page/native submission that
            // owns a visual unit. It is not the complete set of effective
            // identity rows required to resolve every candidate unit inside
            // a shared atlas page. Serialize the candidate-effective contract
            // captured by BuildPayload as well.
            foreach (string key in candidateEffectiveIdentityKeys)
                referencedKeys.Add(key);
            for (int i = 0; i < identities.Count; i++)
            {
                // Dictionary enumeration order is not used for identity
                // matching, but a stable sorted list is useful for SessionState
                // diffs and deterministic test output.
            }
            List<string> orderedKeys = new List<string>(referencedKeys);
            orderedKeys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < orderedKeys.Count; i++)
                manifest.Identities.Add(identities[orderedKeys[i]]);
            for (int i = 0; i < t2ResourcePlan.Topology.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = t2ResourcePlan.Topology.PhysicalPages[i];
                if (pageIds.Contains(page.PageId))
                    manifest.PhysicalPages.Add(page);
            }
            manifest.ReferencedPageCount = manifest.PhysicalPages.Count;

            HashSet<string> partialIdentityKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> partialAtlasIdentityKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < seasonPlan.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR2CH1RmbPlan partial = seasonPlan.Rmbs[i];
                if (partial == null ||
                    partial.Coverage != PortableRuntimeV2StageDR1RendererCoverage.PartiallyCoverable)
                    continue;
                for (int p = 0; p < partial.AtlasPages.Count; p++)
                {
                    PortableRuntimeV2StageDR2CAtlasPagePlan atlasPage = partial.AtlasPages[p];
                    if (atlasPage == null || atlasPage.IdentityKeys == null)
                        throw new InvalidOperationException(
                            "D-R3C could not build the Partial identity closure from an invalid atlas page plan.");
                    for (int k = 0; k < atlasPage.IdentityKeys.Count; k++)
                    {
                        string key = atlasPage.IdentityKeys[k];
                        partialIdentityKeys.Add(key);
                        partialAtlasIdentityKeys.Add(key);
                    }
                }
                for (int n = 0; n < partial.NativeIdentityKeys.Count; n++)
                    partialIdentityKeys.Add(partial.NativeIdentityKeys[n]);
            }
            List<string> orderedPartialIdentityKeys = new List<string>(partialIdentityKeys);
            orderedPartialIdentityKeys.Sort(StringComparer.Ordinal);
            HashSet<int> partialPageIds = new HashSet<int>();
            for (int i = 0; i < orderedPartialIdentityKeys.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row;
                if (!identities.TryGetValue(orderedPartialIdentityKeys[i], out row) || row == null)
                    throw new InvalidOperationException(
                        "D-R3C could not resolve Partial identity " + orderedPartialIdentityKeys[i] + ".");
                manifest.PartialIdentityKeys.Add(orderedPartialIdentityKeys[i]);
                manifest.PartialIdentities.Add(row);
                if (!row.FixedRectExact)
                    continue;
                PortableRuntimeV2StageDR2DPhysicalPage page;
                if (!partialAtlasIdentityKeys.Contains(orderedPartialIdentityKeys[i]) ||
                    !t2ResourcePlan.PageByKey.TryGetValue(orderedPartialIdentityKeys[i], out page))
                    throw new InvalidOperationException(
                        "D-R2G global T2 topology omitted Partial identity " + orderedPartialIdentityKeys[i] + ".");
                partialPageIds.Add(page.PageId);
            }
            for (int i = 0; i < t2ResourcePlan.Topology.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = t2ResourcePlan.Topology.PhysicalPages[i];
                if (partialPageIds.Contains(page.PageId))
                    manifest.PartialPhysicalPages.Add(page);
            }
            manifest.PartialIdentityCount = manifest.PartialIdentityKeys.Count;
            manifest.PartialReferencedPageCount = manifest.PartialPhysicalPages.Count;
            if (manifest.PartialIdentityCount == 0 || manifest.PartialReferencedPageCount == 0 ||
                manifest.PartialReferencedPageCount > manifest.T2GlobalPageCount)
                throw new InvalidOperationException(
                    "D-R3C could not produce the established Partial identity/page closure.");
            manifest.FullOnlyTotalBytes = 0;
            manifest.FullOnlyTotalBytes = checked(
                payloads.Count == 0 ? 0 :
                manifest.FullCandidateTriangles * 0L +
                ComputeManifestMeshBytes(payloads) +
                ComputeManifestTextureBytes(payloads) +
                ComputeManifestMetadataBytes(payloads));
            PortableRuntimeV2StageDR3CLiveManifestStore.Store(manifest);
        }

        private static long ComputeManifestMeshBytes(
            IDictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> values)
        {
            long bytes = 0;
            foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in values)
                bytes = checked(bytes + pair.Value.Geometry.GeometryBytes);
            return bytes;
        }

        private static long ComputeManifestTextureBytes(
            IDictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> values)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            long bytes = 0;
            foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in values)
                for (int i = 0; i < pair.Value.Textures.Count; i++)
                    if (seen.Add(pair.Value.Textures[i].Identity.StableIdentity))
                        bytes = checked(bytes + pair.Value.Textures[i].AccountedBytes);
            return bytes;
        }

        private static long ComputeManifestMetadataBytes(
            IDictionary<string, PortableRuntimeV2ExteriorH1PreparedPayload> values)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            long bytes = 0;
            foreach (KeyValuePair<string, PortableRuntimeV2ExteriorH1PreparedPayload> pair in values)
            {
                bytes = checked(bytes + pair.Value.BindingMetadataBytes);
                for (int i = 0; i < pair.Value.Textures.Count; i++)
                {
                    PortableRuntimeV2H1PreparedTexture texture = pair.Value.Textures[i];
                    if (seen.Add(texture.Identity.StableIdentity))
                        bytes = checked(bytes + texture.MetadataBytes);
                }
            }
            return bytes;
        }

        private static CanonicalT2ResourcePlan BuildCanonicalT2ResourcePlan(
            PortableRuntimeV2StageDR2CResult census,
            PortableRuntimeV2StageDR2GResult d2g,
            PortableRuntimeV2ExteriorVisualContentToken token,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            DaggerfallUnity dfUnity)
        {
            bool summer = token.EffectiveSeason != PortableRuntimeV2ExteriorSeason.Winter;
            HashSet<string> selectedKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < census.SeasonalPairs.Count; i++)
            {
                PortableRuntimeV2StageDR2CSeasonalPair pair = census.SeasonalPairs[i];
                selectedKeys.Add(summer ? pair.SummerKey : pair.WinterKey);
            }

            List<string> orderedKeys = new List<string>(selectedKeys);
            orderedKeys.Sort(StringComparer.Ordinal);
            List<PortableRuntimeV2StageDR2DProofIdentityInput> inputs =
                new List<PortableRuntimeV2StageDR2DProofIdentityInput>();
            CanonicalT2ResourcePlan plan = new CanonicalT2ResourcePlan();
            for (int i = 0; i < orderedKeys.Count; i++)
            {
                PortableRuntimeV2StageDR2CIdentity row = identities[orderedKeys[i]];
                if (!row.FixedRectExact)
                    continue;
                PortableRuntimeV2StageDSourcePixels source = LoadSource(dfUnity, orderedKeys[i]);
                plan.SourceByKey.Add(orderedKeys[i], source);
                inputs.Add(new PortableRuntimeV2StageDR2DProofIdentityInput
                {
                    Key = orderedKeys[i],
                    Row = row,
                    Source = source,
                });
            }
            plan.Topology = PortableRuntimeV2StageDR2DGlobalClosure.RunSyntheticCompatibleAtlasTopologyOnly(
                inputs,
                PortableRuntimeV2ExteriorH1Contract.PageCap);
            if (!plan.Topology.Passed)
                throw new InvalidOperationException("D-R2G-compatible T2 topology failed closed for the selected season.");

            string expectedHash = summer
                ? d2g.Cap512.SummerTopologyHash
                : d2g.Cap512.WinterTopologyHash;
            int expectedPageCount = summer
                ? d2g.Cap512.SummerGlobalPageCount
                : d2g.Cap512.WinterGlobalPageCount;
            if (plan.Topology.PageCount != expectedPageCount ||
                !string.Equals(plan.Topology.PageTopologyHash, expectedHash, StringComparison.Ordinal))
                throw new InvalidOperationException(string.Format(
                    CultureInfo.InvariantCulture,
                    "D-R3A T2 topology did not reconcile to D-R2G: pages={0}/{1}, hash={2}/{3}.",
                    plan.Topology.PageCount,
                    expectedPageCount,
                    plan.Topology.PageTopologyHash,
                    expectedHash));

            for (int i = 0; i < plan.Topology.PhysicalPages.Count; i++)
            {
                PortableRuntimeV2StageDR2DPhysicalPage page = plan.Topology.PhysicalPages[i];
                if (page.Impossible)
                    throw new InvalidOperationException("D-R2G-compatible T2 topology contains an impossible page.");
                for (int e = 0; e < page.Entries.Count; e++)
                    plan.PageByKey[page.Entries[e].IdentityKey] = page;
            }
            return plan;
        }

        private PortableRuntimeV2ExteriorH1PreparedPayload BuildPayload(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2CH1SeasonPlan seasonPlan,
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            PortableRuntimeV2StageDR1RmbAnalysis rmb,
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> identities,
            DaggerfallUnity dfUnity,
            CanonicalT2ResourcePlan t2ResourcePlan)
        {
            ClimateBases climate;
            if (!Enum.TryParse<ClimateBases>(seasonPlan.Climate, out climate))
                throw new InvalidOperationException("D-R2C climate is not a known ClimateBases value.");
            ClimateSeason season = token.EffectiveSeason == PortableRuntimeV2ExteriorSeason.Winter
                ? ClimateSeason.Winter
                : ClimateSeason.Summer;

            HashSet<string> referencedKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                    continue;
                string effectiveKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame,
                    climate,
                    season);
                if (!identities.ContainsKey(effectiveKey))
                    throw new InvalidOperationException(
                        PortableRuntimeV2StageDR3GIdentityClosure.BuildMissingIdentityMessage(
                            effectiveKey,
                            plan,
                            unit,
                            climate,
                            season));
                referencedKeys.Add(effectiveKey);
            }
            foreach (string key in referencedKeys)
                candidateEffectiveIdentityKeys.Add(key);

            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sourceByKey =
                t2ResourcePlan.SourceByKey;
            Dictionary<string, PortableRuntimeV2StageDR2DPhysicalPage> pageByKey =
                t2ResourcePlan.PageByKey;
            Dictionary<string, PortableRuntimeV2H1PreparedTexture> texturesByIdentity =
                new Dictionary<string, PortableRuntimeV2H1PreparedTexture>(StringComparer.Ordinal);
            List<PortableRuntimeV2H1PreparedTexture> preparedTextures =
                new List<PortableRuntimeV2H1PreparedTexture>();
            HashSet<string> referencedPageIdentities = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> referencedNativeIdentities = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in referencedKeys)
            {
                PortableRuntimeV2StageDR2CIdentity row = identities[key];
                if (row.FixedRectExact)
                {
                    PortableRuntimeV2StageDR2DPhysicalPage page;
                    if (!pageByKey.TryGetValue(key, out page))
                        throw new InvalidOperationException("D-R2G global T2 topology omitted Full-RMB identity " + key + ".");
                    string pageIdentity = BuildAtlasIdentity(token, page);
                    if (!referencedPageIdentities.Add(pageIdentity))
                        continue;
                    PortableRuntimeV2H1PreparedTexture preparedTexture;
                    if (!textureCache.TryGetValue(pageIdentity, out preparedTexture))
                    {
                        Texture2D texture = BuildAtlasTexture(page, sourceByKey);
                        preparedTexture = new PortableRuntimeV2H1PreparedTexture
                        {
                            Identity = new PortableRuntimeV2H1TextureIdentity
                            {
                                StableIdentity = pageIdentity,
                                Representation = PortableRuntimeV2H1BindingRepresentation.AtlasPage,
                                Width = page.Dimension,
                                Height = page.Dimension,
                                MipmapCount = page.PhysicalMipmapCount,
                                WrapMode = TextureWrapMode.Clamp,
                                FilterMode = texture.filterMode,
                                IsSrgb = sourceByKey[page.Entries[0].IdentityKey].IsSrgb,
                                ContentHash = PortableRuntimeV2StageDHash.HashPixels(
                                    page.Dimension,
                                    page.Dimension,
                                    texture.GetPixels32(0)),
                            },
                            Texture = texture,
                            AccountedBytes = page.Rgba32Bytes,
                            MetadataBytes = checked(
                                (long)page.Entries.Count * PortableRuntimeV2ExteriorH1Contract.AtlasEntryMetadataBytes +
                                PortableRuntimeV2ExteriorH1Contract.PageMetadataBytes),
                            StagingBytes = 0,
                        };
                        textureCache.Add(pageIdentity, preparedTexture);
                    }
                    texturesByIdentity[pageIdentity] = preparedTexture;
                    if (!preparedTextures.Contains(preparedTexture))
                        preparedTextures.Add(preparedTexture);
                }
                else
                {
                    PortableRuntimeV2StageDSourcePixels source = LoadSource(dfUnity, key);
                    string nativeIdentity = BuildNativeIdentity(token, row);
                    if (!referencedNativeIdentities.Add(nativeIdentity))
                        continue;
                    PortableRuntimeV2H1PreparedTexture preparedTexture;
                    if (!textureCache.TryGetValue(nativeIdentity, out preparedTexture))
                    {
                        Texture2D texture = BuildNativeTexture(source, key);
                        preparedTexture = new PortableRuntimeV2H1PreparedTexture
                        {
                            Identity = new PortableRuntimeV2H1TextureIdentity
                            {
                                StableIdentity = nativeIdentity,
                                Representation = PortableRuntimeV2H1BindingRepresentation.NativeNpot,
                                Width = source.Width,
                                Height = source.Height,
                                MipmapCount = source.SourceMipCount,
                                WrapMode = source.SourceWrapMode,
                                FilterMode = source.SourceFilterMode,
                                IsSrgb = source.IsSrgb,
                                ContentHash = source.ContentHash,
                            },
                            Texture = texture,
                            AccountedBytes = ComputeMipBytes(source.Width, source.Height, source.SourceMipCount),
                            MetadataBytes = PortableRuntimeV2ExteriorH1Contract.PageMetadataBytes,
                            StagingBytes = 0,
                        };
                        textureCache.Add(nativeIdentity, preparedTexture);
                    }
                    texturesByIdentity[nativeIdentity] = preparedTexture;
                    if (!preparedTextures.Contains(preparedTexture))
                        preparedTextures.Add(preparedTexture);
                }
            }

            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Vector4> atlasRects = new List<Vector4>();
            List<Vector4> wrapModes = new List<Vector4>();
            List<PortableRuntimeV2H1TriangleCoverage> coverage =
                new List<PortableRuntimeV2H1TriangleCoverage>();
            Dictionary<VertexKey, int> vertexLookup = new Dictionary<VertexKey, int>();
            Dictionary<string, BindingBuild> bindings = new Dictionary<string, BindingBuild>(StringComparer.Ordinal);
            HashSet<string> candidateSourceClasses = new HashSet<string>(StringComparer.Ordinal);
            bool sawPropCandidate = false;
            bool sawDoorOrdinaryCandidate = false;

            for (int u = 0; u < rmb.CombinerVisualUnits.Length; u++)
            {
                PortableRuntimeV2StageDR1SourceVisualUnit unit = rmb.CombinerVisualUnits[u];
                if (!PortableRuntimeV2StageDR2CRules.IsPolicyCandidate(unit))
                    continue;
                candidateSourceClasses.Add(unit.SourceClass.ToString());
                if (unit.SourceClass == PortableRuntimeV2StageDR1SourceClass.RmbMisc3dProp)
                    sawPropCandidate = true;
                if (unit.ParentRecordHasDoorSemantics)
                    sawDoorOrdinaryCandidate = true;

                string effectiveKey = PortableRuntimeV2StageDR2ACorrectiveClimateRules.BuildEffectiveMaterialKey(
                    unit.TextureArchive,
                    unit.TextureRecord,
                    unit.Frame,
                    climate,
                    season);
                PortableRuntimeV2StageDR2CIdentity row = identities[effectiveKey];
                bool atlas = row.FixedRectExact;
                string textureIdentity;
                Rect atlasRect = new Rect(0f, 0f, 1f, 1f);
                if (atlas)
                {
                    PortableRuntimeV2StageDR2DPhysicalPage page = pageByKey[effectiveKey];
                    textureIdentity = BuildAtlasIdentity(token, page);
                    PortableRuntimeV2StageDR2DPhysicalEntry entry = FindEntry(page, effectiveKey);
                    atlasRect = new Rect(
                        entry.ContentX / (float)page.Dimension,
                        entry.ContentY / (float)page.Dimension,
                        row.Width / (float)page.Dimension,
                        row.Height / (float)page.Dimension);
                }
                else
                {
                    textureIdentity = BuildNativeIdentity(token, row);
                }
                string bindingIdentity = (atlas ? "atlas:" : "native:") + textureIdentity;
                PortableRuntimeV2StageDSourcePixels sourcePixels;
                if (atlas)
                    sourcePixels = sourceByKey[effectiveKey];
                else
                    sourcePixels = LoadSource(dfUnity, effectiveKey);
                Vector4 atlasRectData = new Vector4(
                    atlasRect.x,
                    atlasRect.y,
                    atlasRect.width,
                    atlasRect.height);
                Vector4 wrapModeData = new Vector4(
                    sourcePixels.SourceWrapMode == TextureWrapMode.Repeat ? 1f : 0f,
                    0f,
                    0f,
                    0f);
                BindingBuild binding;
                if (!bindings.TryGetValue(bindingIdentity, out binding))
                {
                    binding = new BindingBuild
                    {
                        Descriptor = new PortableRuntimeV2H1BindingDescriptor
                        {
                            StableIdentity = bindingIdentity,
                            Representation = atlas
                                ? PortableRuntimeV2H1BindingRepresentation.AtlasPage
                                : PortableRuntimeV2H1BindingRepresentation.NativeNpot,
                            TextureStableIdentity = textureIdentity,
                            SourceMaterialIdentity = effectiveKey,
                            AtlasRects = atlas ? new[] { atlasRect } : new Rect[0],
                        },
                    };
                    bindings.Add(bindingIdentity, binding);
                }
                else if (atlas)
                {
                    List<Rect> rects = new List<Rect>(binding.Descriptor.AtlasRects);
                    if (!rects.Contains(atlasRect))
                        rects.Add(atlasRect);
                    binding.Descriptor.AtlasRects = rects.ToArray();
                }

                ModelData modelData;
                if (!dfUnity.MeshReader.GetModelData(unit.ModelId, out modelData) ||
                    unit.SourceSubmeshIndex < 0 || unit.SourceSubmeshIndex >= modelData.SubMeshes.Length)
                    throw new InvalidOperationException("Candidate source ModelData could not be reloaded for " + unit.VisualUnitId + ".");
                ModelData.SubMeshData submesh = modelData.SubMeshes[unit.SourceSubmeshIndex];
                int sourceTriangleCount = submesh.PrimitiveCount;
                if (sourceTriangleCount != unit.SourceTriangleCount)
                    throw new InvalidOperationException("D-R1 candidate triangle count changed for " + unit.VisualUnitId + ".");
                for (int triangle = 0; triangle < sourceTriangleCount; triangle++)
                {
                    int outputIndexStart = binding.Indices.Count;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        int sourceIndex = modelData.Indices[submesh.StartIndex + triangle * 3 + corner];
                        VertexKey vertexKey = new VertexKey
                        {
                            VisualUnitId = unit.VisualUnitId,
                            SourceVertexIndex = sourceIndex,
                            BindingIdentity = bindingIdentity,
                        };
                        int outputVertex;
                        if (!vertexLookup.TryGetValue(vertexKey, out outputVertex))
                        {
                            Vector3 position = unit.AuthoritativeTransform.MultiplyPoint3x4(modelData.Vertices[sourceIndex]);
                            Vector3 normal = unit.AuthoritativeTransform.MultiplyVector(modelData.Normals[sourceIndex]);
                            Vector2 uv = modelData.UVs[sourceIndex];
                            outputVertex = vertices.Count;
                            vertexLookup.Add(vertexKey, outputVertex);
                            vertices.Add(position);
                            normals.Add(normal);
                            uvs.Add(uv);
                            atlasRects.Add(atlasRectData);
                            wrapModes.Add(wrapModeData);
                        }
                        binding.Indices.Add(outputVertex);
                    }
                    binding.TriangleCount++;
                    coverage.Add(new PortableRuntimeV2H1TriangleCoverage
                    {
                        SourceTriangleIdentity = unit.VisualUnitId + "/triangle=" + triangle.ToString(CultureInfo.InvariantCulture),
                        SourceVisualUnitId = unit.VisualUnitId,
                        SourceSubmeshIndex = unit.SourceSubmeshIndex,
                        SourceTriangleOrdinal = triangle,
                        BindingStableIdentity = bindingIdentity,
                        ParentRecordHasDoorSemantics = unit.ParentRecordHasDoorSemantics,
                    });
                }
            }

            List<BindingBuild> orderedBindings = new List<BindingBuild>(bindings.Values);
            orderedBindings.Sort(delegate (BindingBuild left, BindingBuild right)
            {
                return string.CompareOrdinal(left.Descriptor.StableIdentity, right.Descriptor.StableIdentity);
            });
            List<int> indices = new List<int>();
            List<PortableRuntimeV2H1BindingDescriptor> descriptors =
                new List<PortableRuntimeV2H1BindingDescriptor>();
            for (int i = 0; i < orderedBindings.Count; i++)
            {
                BindingBuild binding = orderedBindings[i];
                binding.Descriptor.IndexStart = indices.Count;
                binding.Descriptor.IndexCount = binding.Indices.Count;
                binding.Descriptor.SourceTriangleCount = binding.TriangleCount;
                descriptors.Add(binding.Descriptor);
                indices.AddRange(binding.Indices);
            }

            if (coverage.Count != plan.CandidateTriangleCount)
                throw new InvalidOperationException(string.Format(
                    CultureInfo.InvariantCulture,
                    "Full-RMB T2 geometry/coverage reconciliation failed for {0}: bindings={1}, triangles={2}/{3}.",
                    plan.BlockName,
                    descriptors.Count,
                    coverage.Count,
                    plan.CandidateTriangleCount));

            PortableRuntimeV2H1PreparedGeometry geometry = new PortableRuntimeV2H1PreparedGeometry
            {
                Vertices = vertices.ToArray(),
                Normals = normals.ToArray(),
                UVs = uvs.ToArray(),
                AtlasRects = atlasRects.ToArray(),
                WrapModes = wrapModes.ToArray(),
                Indices = indices.ToArray(),
                TriangleCoverage = coverage.ToArray(),
                LocalBounds = PortableRuntimeV2Bounds.FromPoints(vertices),
                GeometryIdentity = BuildGeometryIdentity(
                    plan,
                    vertices,
                    indices,
                    descriptors,
                    atlasRects,
                    wrapModes),
            };
            if (geometry.VertexCount > PortableRuntimeV2StageBLimits.HardVertexCeiling ||
                geometry.IndexCount > PortableRuntimeV2StageBLimits.HardIndexCeiling ||
                geometry.VertexCount > ushort.MaxValue)
                throw new InvalidOperationException("Full-RMB geometry exceeded the existing safe mesh contract: " + plan.BlockName);

            bool globalMiscBoundary = sawPropCandidate || HasAnyClass(censusForBoundary, "RmbMisc3dProp");
            bool globalDoorBoundary = sawDoorOrdinaryCandidate || censusForBoundaryDoor;
            PortableRuntimeV2H1CoverageManifest manifest = new PortableRuntimeV2H1CoverageManifest
            {
                OwnershipExact = plan.OwnershipExact,
                StockCandidateBucketCount = plan.OriginalStockCandidateBucketCount,
                CandidateUnitCount = plan.CandidateUnitCount,
                CandidateTriangleCount = plan.CandidateTriangleCount,
                IncludesMisc3dObjectRecords = globalMiscBoundary,
                IncludesDoorParentOrdinaryUnits = globalDoorBoundary,
                ExcludesStandaloneCityGates = true,
                ExcludesStandaloneBulletinBoards = true,
                ExcludesCustomReplacementSpecials = true,
                PartialSuppressionCredit = 0,
            };

            return new PortableRuntimeV2ExteriorH1PreparedPayload
            {
                RmbIdentity = BuildRmbIdentity(plan),
                BlockName = plan.BlockName,
                LayoutX = plan.LayoutX,
                LayoutY = plan.LayoutY,
                RmbLocalToLocationMatrix = PortableRuntimeV2StageDR3CLiveMapping.BuildCanonicalRmbLocalToLocation(
                    plan.LayoutX,
                    plan.LayoutY),
                Token = token,
                Geometry = geometry,
                Bindings = descriptors,
                Textures = preparedTextures,
                Coverage = manifest,
                BindingMetadataBytes = checked(
                    (long)descriptors.Count * PortableRuntimeV2ExteriorH1Contract.BindingMetadataBytes),
                StagingPeakBytes = 0,
                ActiveDemandOnly = true,
                IsCompleteGlobalPool = false,
            };
        }

        // These two fields are filled once per canonical build so each Full
        // payload carries the same audited source-boundary contract.
        private PortableRuntimeV2StageDR1RmbAnalysis[] censusForBoundary = new PortableRuntimeV2StageDR1RmbAnalysis[0];
        private bool censusForBoundaryDoor;

        private PortableRuntimeV2StageDR3AFullRmbMetric BuildMetric(
            PortableRuntimeV2ExteriorH1PreparedPayload payload)
        {
            int atlas = 0;
            int native = 0;
            List<string> bindings = new List<string>();
            for (int i = 0; i < payload.Bindings.Count; i++)
            {
                if (payload.Bindings[i].Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                    atlas++;
                else
                    native++;
                bindings.Add(payload.Bindings[i].StableIdentity);
            }
            return new PortableRuntimeV2StageDR3AFullRmbMetric
            {
                BlockName = payload.BlockName,
                LayoutX = payload.LayoutX,
                LayoutY = payload.LayoutY,
                CandidateUnitCount = payload.Coverage.CandidateUnitCount,
                CandidateTriangleCount = payload.Coverage.CandidateTriangleCount,
                StockCandidateBucketCount = payload.Coverage.StockCandidateBucketCount,
                AtlasBindingCount = atlas,
                NativeBindingCount = native,
                TotalBindingCount = payload.Bindings.Count,
                VertexCount = payload.Geometry.VertexCount,
                IndexCount = payload.Geometry.IndexCount,
                UInt16Valid = payload.Geometry.VertexCount <= ushort.MaxValue &&
                    payload.Geometry.VertexCount <= PortableRuntimeV2StageBLimits.HardVertexCeiling &&
                    payload.Geometry.IndexCount <= PortableRuntimeV2StageBLimits.HardIndexCeiling,
                LocalBounds = payload.Geometry.LocalBounds,
                MeshBytes = payload.Geometry.GeometryBytes,
                BindingMetadataBytes = payload.BindingMetadataBytes,
                TextureBindings = string.Join(";", bindings.ToArray()),
            };
        }

        private void ReconcileMemory(PortableRuntimeV2StageDR3AEditorResult result)
        {
            HashSet<string> pages = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> natives = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, PortableRuntimeV2H1PreparedTexture> pair in textureCache)
            {
                PortableRuntimeV2H1PreparedTexture texture = pair.Value;
                if (texture.Identity.Representation == PortableRuntimeV2H1BindingRepresentation.AtlasPage)
                {
                    if (pages.Add(pair.Key))
                    {
                        result.FullOnlyAtlasPageCount++;
                        result.FullOnlyAtlasBytes += texture.AccountedBytes;
                        result.FullOnlyMetadataBytes += texture.MetadataBytes;
                    }
                }
                else if (natives.Add(pair.Key))
                {
                    result.FullOnlyNativeResourceCount++;
                    result.FullOnlyNativeBytes += texture.AccountedBytes;
                    result.FullOnlyMetadataBytes += texture.MetadataBytes;
                }
            }
            result.FullOnlyTextureBytes = result.FullOnlyAtlasBytes + result.FullOnlyNativeBytes;
            result.FullOnlyStagingPeakBytes = 0;
            result.FullOnlyTotalBytes = checked(
                result.FullOnlyTextureBytes + result.FullOnlyMeshBytes +
                result.FullOnlyMetadataBytes + result.FullOnlyStagingPeakBytes);
        }

        private static PortableRuntimeV2StageDR2CH1SeasonPlan FindSeasonPlan(
            PortableRuntimeV2StageDR2CResult result,
            PortableRuntimeV2ExteriorSeason season)
        {
            string name = season == PortableRuntimeV2ExteriorSeason.Winter ? "Winter" : "Summer";
            for (int i = 0; i < result.H1Seasons.Count; i++)
                if (string.Equals(result.H1Seasons[i].Season, name, StringComparison.Ordinal))
                    return result.H1Seasons[i];
            return null;
        }

        private static int CountCoverage(
            List<PortableRuntimeV2StageDR2CH1SeasonPlan> seasons,
            PortableRuntimeV2StageDR1RendererCoverage coverage)
        {
            if (seasons == null)
                return 0;
            for (int i = 0; i < seasons.Count; i++)
            {
                if (seasons[i].Season == "Summer")
                {
                    int count = 0;
                    for (int r = 0; r < seasons[i].Rmbs.Count; r++)
                        if (seasons[i].Rmbs[r].Coverage == coverage)
                            count++;
                    return count;
                }
            }
            return 0;
        }

        private static Dictionary<string, PortableRuntimeV2StageDR2CIdentity> BuildIdentityIndex(
            PortableRuntimeV2StageDR2CResult result)
        {
            return BuildIdentityIndex(result == null ? null : result.Identities);
        }

        private static Dictionary<string, PortableRuntimeV2StageDR2CIdentity> BuildIdentityIndex(
            IList<PortableRuntimeV2StageDR2CIdentity> identityRows)
        {
            Dictionary<string, PortableRuntimeV2StageDR2CIdentity> values =
                new Dictionary<string, PortableRuntimeV2StageDR2CIdentity>(StringComparer.Ordinal);
            if (identityRows == null)
                return values;
            for (int i = 0; i < identityRows.Count; i++)
                values.Add(identityRows[i].Key, identityRows[i]);
            return values;
        }

        private static PortableRuntimeV2StageDR1RmbAnalysis FindRmb(
            PortableRuntimeV2StageDR1CensusResult census,
            string blockName,
            int layoutX,
            int layoutY)
        {
            for (int i = 0; i < census.Rmbs.Count; i++)
            {
                PortableRuntimeV2StageDR1RmbAnalysis rmb = census.Rmbs[i];
                if (rmb.LayoutX == layoutX && rmb.LayoutY == layoutY &&
                    string.Equals(rmb.BlockName, blockName, StringComparison.OrdinalIgnoreCase))
                    return rmb;
            }
            return null;
        }

        public static string BuildRmbIdentity(PortableRuntimeV2StageDR2CH1RmbPlan plan)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "Daggerfall/Daggerfall/block({0},{1})/{2}",
                plan.LayoutX,
                plan.LayoutY,
                plan.BlockName);
        }

        private static string BuildAtlasIdentity(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2DPhysicalPage page)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "T2/Atlas/{0}/class={1}/dim={2}/mip={3}/topology={4}/content={5}",
                token.EffectiveSeason,
                page.ClassKey,
                page.Dimension,
                page.PhysicalMipmapCount,
                page.TopologyHash,
                page.ContentHash);
        }

        private static string BuildNativeIdentity(
            PortableRuntimeV2ExteriorVisualContentToken token,
            PortableRuntimeV2StageDR2CIdentity row)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "T2/Native/{0}/{1}/content=0x{2:X16}",
                token.EffectiveSeason,
                row.ResourceKey,
                row.ContentHash);
        }

        private static PortableRuntimeV2StageDR2DPhysicalEntry FindEntry(
            PortableRuntimeV2StageDR2DPhysicalPage page,
            string identityKey)
        {
            for (int i = 0; i < page.Entries.Count; i++)
                if (string.Equals(page.Entries[i].IdentityKey, identityKey, StringComparison.Ordinal))
                    return page.Entries[i];
            throw new InvalidOperationException("D-R2D page omitted identity " + identityKey + ".");
        }

        private static PortableRuntimeV2StageDSourcePixels LoadSource(
            DaggerfallUnity dfUnity,
            string key)
        {
            string[] parts = key.Split(':');
            if (parts.Length != 3)
                throw new InvalidOperationException("Invalid D-R2C effective source key: " + key);
            int archive;
            int record;
            int frame;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out archive) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out record) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame))
                throw new InvalidOperationException("Invalid D-R2C effective source key: " + key);
            PortableRuntimeV2StageDSourcePixels source;
            string reason;
            if (!PortableRuntimeV2StageDSourceAudit.TryLoadOpaqueSource(
                dfUnity,
                archive,
                record,
                frame,
                out source,
                out reason))
                throw new InvalidOperationException("D-R2C source failed closure: " + key + " " + reason);
            return source;
        }

        private static Texture2D BuildAtlasTexture(
            PortableRuntimeV2StageDR2DPhysicalPage page,
            Dictionary<string, PortableRuntimeV2StageDSourcePixels> sources)
        {
            Dictionary<string, Texture2D> sourceTextures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            try
            {
                for (int e = 0; e < page.Entries.Count; e++)
                {
                    string key = page.Entries[e].IdentityKey;
                    PortableRuntimeV2StageDSourcePixels source = sources[key];
                    Texture2D texture = new Texture2D(
                        source.Width,
                        source.Height,
                        TextureFormat.ARGB32,
                        true,
                        !source.IsSrgb);
                    texture.SetPixels32(source.Pixels);
                    texture.Apply(true, false);
                    texture.filterMode = source.SourceFilterMode;
                    texture.wrapMode = source.SourceWrapMode;
                    texture.anisoLevel = 0;
                    sourceTextures.Add(key, texture);
                }

                PortableRuntimeV2StageDSourcePixels firstSource = sources[page.Entries[0].IdentityKey];
                Texture2D pageTexture = new Texture2D(
                    page.Dimension,
                    page.Dimension,
                    TextureFormat.ARGB32,
                    page.PhysicalMipmapCount,
                    !firstSource.IsSrgb)
                {
                    name = "PortableRuntimeV2.R3A.Atlas." + page.ContentHash,
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = firstSource.SourceFilterMode,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 0,
                };
                for (int mip = 0; mip < page.PhysicalMipmapCount; mip++)
                {
                    int pageWidth = Mathf.Max(1, page.Dimension >> mip);
                    int pageHeight = Mathf.Max(1, page.Dimension >> mip);
                    Color32[] pixels = new Color32[pageWidth * pageHeight];
                    for (int p = 0; p < pixels.Length; p++)
                        pixels[p] = new Color32(0, 0, 0, 255);
                    for (int e = 0; e < page.Entries.Count; e++)
                    {
                        PortableRuntimeV2StageDR2DPhysicalEntry entry = page.Entries[e];
                        PortableRuntimeV2StageDSourcePixels source = sources[entry.IdentityKey];
                        Texture2D sourceTexture = sourceTextures[entry.IdentityKey];
                        int sourceMip = Mathf.Min(mip, sourceTexture.mipmapCount - 1);
                        int sourceWidth = Mathf.Max(1, source.Width >> sourceMip);
                        int sourceHeight = Mathf.Max(1, source.Height >> sourceMip);
                        Color32[] sourcePixels = sourceTexture.GetPixels32(sourceMip);
                        int contentX = entry.ContentX >> mip;
                        int contentY = entry.ContentY >> mip;
                        int paddedX = entry.PaddedX >> mip;
                        int paddedY = entry.PaddedY >> mip;
                        int paddedEndX = (entry.PaddedX + entry.PaddedWidth + (1 << mip) - 1) >> mip;
                        int paddedEndY = (entry.PaddedY + entry.PaddedHeight + (1 << mip) - 1) >> mip;
                        for (int y = paddedY; y < paddedEndY && y < pageHeight; y++)
                        {
                            if (y < 0) continue;
                            int sourceY = Mathf.Clamp(y - contentY, 0, sourceHeight - 1);
                            for (int x = paddedX; x < paddedEndX && x < pageWidth; x++)
                            {
                                if (x < 0) continue;
                                int sourceX = Mathf.Clamp(x - contentX, 0, sourceWidth - 1);
                                pixels[y * pageWidth + x] = sourcePixels[sourceY * sourceWidth + sourceX];
                            }
                        }
                    }
                    pageTexture.SetPixels32(pixels, mip);
                }
                pageTexture.Apply(false, false);
                return pageTexture;
            }
            finally
            {
                foreach (KeyValuePair<string, Texture2D> pair in sourceTextures)
                    UnityEngine.Object.DestroyImmediate(pair.Value);
            }
        }

        private static Texture2D BuildNativeTexture(
            PortableRuntimeV2StageDSourcePixels source,
            string key)
        {
            Texture2D authoritative = new Texture2D(
                source.Width,
                source.Height,
                TextureFormat.ARGB32,
                true,
                !source.IsSrgb);
            try
            {
                authoritative.SetPixels32(source.Pixels);
                authoritative.Apply(true, false);
                Texture2D texture = new Texture2D(
                    source.Width,
                    source.Height,
                    TextureFormat.ARGB32,
                    source.SourceMipCount,
                    !source.IsSrgb)
                {
                    name = "PortableRuntimeV2.R3A.Native." + key.Replace(':', '_'),
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = source.SourceFilterMode,
                    wrapMode = source.SourceWrapMode,
                    anisoLevel = 0,
                };
                for (int mip = 0; mip < source.SourceMipCount; mip++)
                    texture.SetPixels32(authoritative.GetPixels32(mip), mip);
                texture.Apply(false, false);
                return texture;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(authoritative);
            }
        }

        private static long ComputeMipBytes(int width, int height, int mipCount)
        {
            long texels = 0;
            for (int mip = 0; mip < mipCount; mip++)
                texels += (long)Mathf.Max(1, width >> mip) * Mathf.Max(1, height >> mip);
            return texels * 4L;
        }

        private static string BuildGeometryIdentity(
            PortableRuntimeV2StageDR2CH1RmbPlan plan,
            IList<Vector3> vertices,
            IList<int> indices,
            IList<PortableRuntimeV2H1BindingDescriptor> bindings,
            IList<Vector4> atlasRects,
            IList<Vector4> wrapModes)
        {
            List<string> values = new List<string>
            {
                plan.BlockName,
                plan.LayoutX.ToString(CultureInfo.InvariantCulture),
                plan.LayoutY.ToString(CultureInfo.InvariantCulture),
                vertices.Count.ToString(CultureInfo.InvariantCulture),
                indices.Count.ToString(CultureInfo.InvariantCulture),
            };
            for (int i = 0; i < bindings.Count; i++)
                values.Add(bindings[i].StableIdentity + ":" + bindings[i].IndexCount.ToString(CultureInfo.InvariantCulture));
            values.Add("atlas-rect-count=" + atlasRects.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < atlasRects.Count; i++)
            {
                Vector4 rect = atlasRects[i];
                Vector4 wrap = wrapModes[i];
                values.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:R},{1:R},{2:R},{3:R}|{4:R},{5:R},{6:R},{7:R}",
                    rect.x,
                    rect.y,
                    rect.z,
                    rect.w,
                    wrap.x,
                    wrap.y,
                    wrap.z,
                    wrap.w));
            }
            return string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X16}",
                PortableRuntimeV2StageDR2CRules.HashStrings(values));
        }

        private static bool HasAnyClass(
            IList<PortableRuntimeV2StageDR1RmbAnalysis> rmbs,
            string className)
        {
            for (int r = 0; r < rmbs.Count; r++)
                for (int u = 0; u < rmbs[r].AllVisualUnits.Length; u++)
                    if (rmbs[r].AllVisualUnits[u].SourceClass.ToString() == className)
                        return true;
            return false;
        }

        [MenuItem("Portable Runtime V2/Stage D-R3A/Clear In-Memory Full-RMB Shadow Payloads")]
        public static void ClearMenu()
        {
            Debug.Log("D-R3A in-memory adapter payloads are owned by the calling shadow manager; no global runtime pool was created.");
        }
    }
}
#endif
