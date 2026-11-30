#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    internal enum PortableRuntimeV2SteadyStateIsolationKind
    {
        CurrentView,
        TerrainVisualOff,
        TerrainNatureOff,
        CombinedModelsVisualOff,
        TerrainSolidAlbedo,
        V2VisualOff,
        WaterVisualOff,
    }

    internal enum PortableRuntimeV2SteadyStateMetricAvailability
    {
        Valid,
        Unavailable,
        Unsupported,
        Invalid,
    }

    internal enum PortableRuntimeV2SteadyStateMetricUnit
    {
        Milliseconds,
        Count,
        Bytes,
    }

    /// <summary>
    /// Stores and restores the only Terrain property changed by the Terrain
    /// visual isolation sample. TerrainData and TerrainCollider are not
    /// touched by this state object.
    /// </summary>
    internal sealed class TerrainDrawHeightmapState
    {
        internal readonly Terrain Target;
        internal readonly bool OriginalValue;

        internal TerrainDrawHeightmapState(Terrain target)
        {
            Target = target;
            OriginalValue = target != null && target.drawHeightmap;
        }

        internal void ApplyOff()
        {
            if (Target != null)
                Target.drawHeightmap = false;
        }

        internal bool Restore()
        {
            if (Target == null)
                return false;

            Target.drawHeightmap = OriginalValue;
            return Target.drawHeightmap == OriginalValue;
        }
    }

    /// <summary>
    /// Stores and restores one renderer enabled flag. No GameObject, Mesh,
    /// MeshCollider, material, or gameplay component is changed.
    /// </summary>
    internal sealed class RendererEnabledState
    {
        internal readonly Renderer Target;
        internal readonly bool OriginalValue;

        internal RendererEnabledState(Renderer target)
        {
            Target = target;
            OriginalValue = target != null && target.enabled;
        }

        internal void ApplyOff()
        {
            if (Target != null)
                Target.enabled = false;
        }

        internal bool Restore()
        {
            if (Target == null)
                return false;

            Target.enabled = OriginalValue;
            return Target.enabled == OriginalValue;
        }
    }

    internal sealed class TerrainAuthorityState
    {
        internal readonly Terrain Target;
        internal readonly TerrainData TerrainData;
        internal readonly Vector3 Position;
        internal readonly Quaternion Rotation;
        internal readonly Vector3 LocalScale;
        internal readonly Material MaterialTemplate;
        internal readonly Terrain LeftNeighbour;
        internal readonly Terrain TopNeighbour;
        internal readonly Terrain RightNeighbour;
        internal readonly Terrain BottomNeighbour;
        internal readonly bool Enabled;
        internal readonly bool DrawHeightmap;

        internal TerrainAuthorityState(Terrain target)
        {
            Target = target;
            TerrainData = target == null ? null : target.terrainData;
            Position = target == null ? Vector3.zero : target.transform.position;
            Rotation = target == null ? Quaternion.identity : target.transform.rotation;
            LocalScale = target == null ? Vector3.zero : target.transform.localScale;
            MaterialTemplate = target == null ? null : target.materialTemplate;
            LeftNeighbour = target == null ? null : target.leftNeighbor;
            TopNeighbour = target == null ? null : target.topNeighbor;
            RightNeighbour = target == null ? null : target.rightNeighbor;
            BottomNeighbour = target == null ? null : target.bottomNeighbor;
            Enabled = target != null && target.enabled;
            DrawHeightmap = target != null && target.drawHeightmap;
        }

        internal bool IsUnchanged()
        {
            return Target != null &&
                Target.terrainData == TerrainData &&
                Target.transform.position == Position &&
                Target.transform.rotation == Rotation &&
                Target.transform.localScale == LocalScale &&
                Target.materialTemplate == MaterialTemplate &&
                Target.leftNeighbor == LeftNeighbour &&
                Target.topNeighbor == TopNeighbour &&
                Target.rightNeighbor == RightNeighbour &&
                Target.bottomNeighbor == BottomNeighbour &&
                Target.enabled == Enabled &&
                Target.drawHeightmap == DrawHeightmap;
        }
    }

    internal sealed class TerrainColliderAuthorityState
    {
        internal readonly TerrainCollider Target;
        internal readonly TerrainData TerrainData;
        internal readonly bool Enabled;

        internal TerrainColliderAuthorityState(TerrainCollider target)
        {
            Target = target;
            TerrainData = target == null ? null : target.terrainData;
            Enabled = target != null && target.enabled;
        }

        internal bool IsUnchanged()
        {
            return Target != null &&
                Target.terrainData == TerrainData &&
                Target.enabled == Enabled;
        }
    }

    internal sealed class MeshColliderAuthorityState
    {
        internal readonly MeshCollider Target;
        internal readonly Mesh SharedMesh;
        internal readonly bool Enabled;

        internal MeshColliderAuthorityState(MeshCollider target)
        {
            Target = target;
            SharedMesh = target == null ? null : target.sharedMesh;
            Enabled = target != null && target.enabled;
        }

        internal bool IsUnchanged()
        {
            return Target != null &&
                Target.sharedMesh == SharedMesh &&
                Target.enabled == Enabled;
        }
    }

    /// <summary>
    /// A read-only snapshot of the settled exterior scene. The snapshot
    /// retains identities and authority references so a sample can abort
    /// without using a repeated whole-scene scan on every frame.
    /// </summary>
    internal sealed class PortableRuntimeV2SteadyStateSceneSnapshot
    {
        private static readonly FieldInfo TerrainUpdateRunningField =
            typeof(StreamingWorld).GetField(
                "terrainUpdateRunning",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo TerrainUpdatePendingField =
            typeof(StreamingWorld).GetField(
                "terrainUpdatePending",
                BindingFlags.Instance | BindingFlags.NonPublic);

        internal StreamingWorld World;
        internal int CurrentMapPixelX;
        internal int CurrentMapPixelY;
        internal int StreamingMapPixelX;
        internal int StreamingMapPixelY;
        internal Vector3 PlayerPosition;
        internal bool StreamingStateKnown;
        internal bool StreamingSettled;
        internal string StreamingStateDescription;

        internal readonly List<Terrain> ActiveTerrains = new List<Terrain>();
        internal readonly List<Terrain> ActiveExteriorTerrains =
            new List<Terrain>();
        internal readonly List<TerrainCollider> ActiveTerrainColliders =
            new List<TerrainCollider>();
        internal readonly List<TerrainData> UniqueTerrainData =
            new List<TerrainData>();
        internal readonly List<MeshRenderer> NatureRenderers =
            new List<MeshRenderer>();
        internal readonly List<MeshRenderer> CombinedModelsRenderers =
            new List<MeshRenderer>();
        internal readonly List<MeshRenderer> StandaloneStockRenderers =
            new List<MeshRenderer>();
        internal readonly List<MeshRenderer> V2Renderers =
            new List<MeshRenderer>();
        internal readonly List<MeshRenderer> WaterRenderers =
            new List<MeshRenderer>();
        internal readonly List<TerrainAuthorityState> TerrainAuthorityStates =
            new List<TerrainAuthorityState>();
        internal readonly List<TerrainColliderAuthorityState>
            TerrainColliderAuthorityStates =
            new List<TerrainColliderAuthorityState>();
        internal readonly List<MeshColliderAuthorityState>
            CombinedModelsMeshColliderStates =
            new List<MeshColliderAuthorityState>();

        internal int ActiveTerrainCount
        {
            get { return ActiveTerrains.Count; }
        }

        internal int ActiveTerrainColliderCount
        {
            get { return ActiveTerrainColliders.Count; }
        }

        internal int UniqueTerrainDataCount
        {
            get { return UniqueTerrainData.Count; }
        }

        internal int EnabledNatureRendererCount
        {
            get { return CountEnabled(NatureRenderers); }
        }

        internal int EnabledCombinedModelsRendererCount
        {
            get { return CountEnabled(CombinedModelsRenderers); }
        }

        internal int EnabledStandaloneStockRendererCount
        {
            get { return CountEnabled(StandaloneStockRenderers); }
        }

        internal int EnabledV2RendererCount
        {
            get { return CountEnabled(V2Renderers); }
        }

        internal int EnabledWaterRendererCount
        {
            get { return CountEnabled(WaterRenderers); }
        }

        internal static bool TryCapture(
            out PortableRuntimeV2SteadyStateSceneSnapshot snapshot,
            out string error)
        {
            snapshot = null;
            error = null;

            try
            {
                StreamingWorld world = null;
                StreamingWorld[] worlds = UnityEngine.Object.FindObjectsOfType<StreamingWorld>();
                for (int i = 0; i < worlds.Length; i++)
                {
                    if (worlds[i] != null && worlds[i].isActiveAndEnabled)
                    {
                        world = worlds[i];
                        break;
                    }
                }

                if (world == null)
                {
                    error = "No active StreamingWorld was found.";
                    return false;
                }

                if (world.LocalPlayerGPS == null)
                {
                    error = "StreamingWorld.LocalPlayerGPS is unavailable.";
                    return false;
                }

                snapshot = new PortableRuntimeV2SteadyStateSceneSnapshot();
                snapshot.World = world;
                DFPosition mapPixel = world.LocalPlayerGPS.CurrentMapPixel;
                snapshot.CurrentMapPixelX = mapPixel.X;
                snapshot.CurrentMapPixelY = mapPixel.Y;
                snapshot.StreamingMapPixelX = world.MapPixelX;
                snapshot.StreamingMapPixelY = world.MapPixelY;
                snapshot.PlayerPosition = world.LocalPlayerGPS.transform.position;

                bool running;
                bool pending;
                snapshot.StreamingStateKnown = TryReadStreamingState(
                    world,
                    out snapshot.StreamingSettled,
                    out snapshot.StreamingStateDescription,
                    out running,
                    out pending);

                Terrain[] terrains = UnityEngine.Object.FindObjectsOfType<Terrain>();
                HashSet<int> terrainIds = new HashSet<int>();
                HashSet<int> dataIds = new HashSet<int>();
                for (int i = 0; i < terrains.Length; i++)
                {
                    Terrain terrain = terrains[i];
                    if (terrain == null || !terrain.isActiveAndEnabled)
                        continue;

                    if (terrainIds.Add(terrain.GetInstanceID()))
                    {
                        snapshot.ActiveTerrains.Add(terrain);
                        snapshot.TerrainAuthorityStates.Add(
                            new TerrainAuthorityState(terrain));
                    }

                    if (terrain.terrainData != null &&
                        dataIds.Add(terrain.terrainData.GetInstanceID()))
                    {
                        snapshot.UniqueTerrainData.Add(terrain.terrainData);
                }

                PortableRuntimeV2SteadyStateTerrainTargetDiscovery
                    .CollectActiveExteriorTerrains(
                        world,
                        snapshot.ActiveExteriorTerrains);
                }

                TerrainCollider[] colliders =
                    UnityEngine.Object.FindObjectsOfType<TerrainCollider>();
                HashSet<int> colliderIds = new HashSet<int>();
                for (int i = 0; i < colliders.Length; i++)
                {
                    TerrainCollider collider = colliders[i];
                    if (collider == null ||
                        !collider.enabled ||
                        !collider.gameObject.activeInHierarchy)
                        continue;

                    if (colliderIds.Add(collider.GetInstanceID()))
                    {
                        snapshot.ActiveTerrainColliders.Add(collider);
                        snapshot.TerrainColliderAuthorityStates.Add(
                            new TerrainColliderAuthorityState(collider));
                    }
                }

                HashSet<int> natureIds = new HashSet<int>();
                DaggerfallTerrain[] dfTerrains =
                    UnityEngine.Object.FindObjectsOfType<DaggerfallTerrain>();
                for (int i = 0; i < dfTerrains.Length; i++)
                {
                    DaggerfallTerrain dfTerrain = dfTerrains[i];
                    if (dfTerrain == null || !dfTerrain.gameObject.activeInHierarchy)
                        continue;

                    DaggerfallBillboardBatch[] batches =
                        dfTerrain.GetComponentsInChildren<DaggerfallBillboardBatch>(true);
                    for (int j = 0; j < batches.Length; j++)
                    {
                        DaggerfallBillboardBatch batch = batches[j];
                        if (batch == null || !batch.gameObject.activeInHierarchy)
                            continue;

                        MeshRenderer renderer = batch.GetComponent<MeshRenderer>();
                        if (renderer != null &&
                            natureIds.Add(renderer.GetInstanceID()))
                        {
                            snapshot.NatureRenderers.Add(renderer);
                        }
                    }
                }

                HashSet<int> combinedIds = new HashSet<int>();
                HashSet<int> standaloneIds = new HashSet<int>();
                DaggerfallMesh[] dfMeshes =
                    UnityEngine.Object.FindObjectsOfType<DaggerfallMesh>();
                for (int i = 0; i < dfMeshes.Length; i++)
                {
                    DaggerfallMesh dfMesh = dfMeshes[i];
                    if (dfMesh == null || !dfMesh.gameObject.activeInHierarchy)
                        continue;

                    MeshRenderer renderer = dfMesh.GetComponent<MeshRenderer>();
                    if (renderer == null)
                        continue;

                    if (string.Equals(
                        dfMesh.gameObject.name,
                        "CombinedModels",
                        StringComparison.Ordinal))
                    {
                        if (combinedIds.Add(renderer.GetInstanceID()))
                        {
                            snapshot.CombinedModelsRenderers.Add(renderer);
                            MeshCollider meshCollider =
                                dfMesh.GetComponent<MeshCollider>();
                            if (meshCollider != null)
                            {
                                snapshot.CombinedModelsMeshColliderStates.Add(
                                    new MeshColliderAuthorityState(meshCollider));
                            }
                        }
                    }
                    else if (standaloneIds.Add(renderer.GetInstanceID()))
                    {
                        snapshot.StandaloneStockRenderers.Add(renderer);
                    }
                }

                HashSet<int> v2Ids = new HashSet<int>();
                HashSet<int> waterIds = new HashSet<int>();
                MeshRenderer[] meshRenderers =
                    UnityEngine.Object.FindObjectsOfType<MeshRenderer>();
                for (int i = 0; i < meshRenderers.Length; i++)
                {
                    MeshRenderer renderer = meshRenderers[i];
                    if (renderer == null || !renderer.gameObject.activeInHierarchy)
                        continue;

                    if (IsV2RendererName(renderer.gameObject.name) &&
                        v2Ids.Add(renderer.GetInstanceID()))
                    {
                        snapshot.V2Renderers.Add(renderer);
                    }

                    if (IsSeparateWaterRendererCandidate(renderer) &&
                        waterIds.Add(renderer.GetInstanceID()))
                    {
                        snapshot.WaterRenderers.Add(renderer);
                    }
                }

                SortByInstanceId(snapshot.ActiveTerrains);
                SortByInstanceId(snapshot.ActiveTerrainColliders);
                SortByInstanceId(snapshot.UniqueTerrainData);
                SortByInstanceId(snapshot.NatureRenderers);
                SortByInstanceId(snapshot.CombinedModelsRenderers);
                SortByInstanceId(snapshot.StandaloneStockRenderers);
                SortByInstanceId(snapshot.V2Renderers);
                SortByInstanceId(snapshot.WaterRenderers);
                return true;
            }
            catch (Exception exception)
            {
                snapshot = null;
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        internal bool IsSameIdentity(
            PortableRuntimeV2SteadyStateSceneSnapshot other)
        {
            return other != null &&
                World == other.World &&
                CurrentMapPixelX == other.CurrentMapPixelX &&
                CurrentMapPixelY == other.CurrentMapPixelY &&
                StreamingMapPixelX == other.StreamingMapPixelX &&
                StreamingMapPixelY == other.StreamingMapPixelY &&
                SameObjectList(ActiveTerrains, other.ActiveTerrains) &&
                SameObjectList(
                    ActiveExteriorTerrains,
                    other.ActiveExteriorTerrains) &&
                SameObjectList(
                    ActiveTerrainColliders,
                    other.ActiveTerrainColliders) &&
                SameObjectList(UniqueTerrainData, other.UniqueTerrainData) &&
                SameObjectList(NatureRenderers, other.NatureRenderers) &&
                SameObjectList(
                    CombinedModelsRenderers,
                    other.CombinedModelsRenderers) &&
                SameObjectList(
                    StandaloneStockRenderers,
                    other.StandaloneStockRenderers) &&
                SameObjectList(V2Renderers, other.V2Renderers) &&
                SameObjectList(WaterRenderers, other.WaterRenderers);
        }

        internal bool IsStableNow(out string reason)
        {
            reason = null;
            if (World == null || World.LocalPlayerGPS == null)
            {
                reason = "StreamingWorld or LocalPlayerGPS became unavailable.";
                return false;
            }

            DFPosition mapPixel = World.LocalPlayerGPS.CurrentMapPixel;
            if (mapPixel.X != CurrentMapPixelX ||
                mapPixel.Y != CurrentMapPixelY)
            {
                reason = "CurrentMapPixel changed.";
                return false;
            }

            if (World.MapPixelX != StreamingMapPixelX ||
                World.MapPixelY != StreamingMapPixelY)
            {
                reason = "StreamingWorld map pixel changed.";
                return false;
            }

            if (Vector3.SqrMagnitude(
                World.LocalPlayerGPS.transform.position - PlayerPosition) > 0.0001f)
            {
                reason = "Player position changed.";
                return false;
            }

            bool running;
            bool pending;
            bool settled;
            string streamingDescription;
            if (!TryReadStreamingState(
                World,
                out settled,
                out streamingDescription,
                out running,
                out pending))
            {
                reason = "Streaming state fields are unavailable.";
                return false;
            }

            if (!settled)
            {
                reason = "Terrain streaming is not settled: " +
                    streamingDescription;
                return false;
            }

            for (int i = 0; i < ActiveTerrains.Count; i++)
            {
                Terrain terrain = ActiveTerrains[i];
                if (terrain == null || !terrain.isActiveAndEnabled)
                {
                    reason = "An active Terrain identity became invalid.";
                    return false;
                }
            }

            for (int i = 0; i < ActiveTerrainColliders.Count; i++)
            {
                TerrainCollider collider = ActiveTerrainColliders[i];
                if (collider == null ||
                    !collider.enabled ||
                    !collider.gameObject.activeInHierarchy)
                {
                    reason = "An active TerrainCollider identity became invalid.";
                    return false;
                }
            }

            if (!AllRenderersResident(NatureRenderers) ||
                !AllRenderersResident(CombinedModelsRenderers) ||
                !AllRenderersResident(StandaloneStockRenderers) ||
                !AllRenderersResident(V2Renderers) ||
                !AllRenderersResident(WaterRenderers))
            {
                reason = "A captured renderer identity became invalid.";
                return false;
            }

            return true;
        }

        internal bool VerifyAuthorityUnchanged(
            PortableRuntimeV2SteadyStateSceneSnapshot restored)
        {
            if (restored == null || !IsSameIdentity(restored))
                return false;

            for (int i = 0; i < TerrainAuthorityStates.Count; i++)
            {
                if (!TerrainAuthorityStates[i].IsUnchanged())
                    return false;
            }

            for (int i = 0; i < TerrainColliderAuthorityStates.Count; i++)
            {
                if (!TerrainColliderAuthorityStates[i].IsUnchanged())
                    return false;
            }

            for (int i = 0; i < CombinedModelsMeshColliderStates.Count; i++)
            {
                if (!CombinedModelsMeshColliderStates[i].IsUnchanged())
                    return false;
            }

            return true;
        }

        internal static bool IsV2RendererName(string name)
        {
            return !string.IsNullOrEmpty(name) &&
                (name.StartsWith(
                    "PortableRuntimeV2.",
                    StringComparison.Ordinal) ||
                 name.IndexOf(
                    "LegacyFallback",
                    StringComparison.Ordinal) >= 0);
        }

        internal static bool IsWaterNameCandidate(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            return name.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("ocean", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsSeparateWaterRendererCandidate(
            MeshRenderer renderer)
        {
            if (renderer == null || !renderer.gameObject.activeInHierarchy)
                return false;

            Transform cursor = renderer.transform;
            while (cursor != null)
            {
                if (cursor.GetComponent<DaggerfallTerrain>() != null ||
                    cursor.name.IndexOf(
                        "dungeon",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }

                cursor = cursor.parent;
            }

            if (IsWaterNameCandidate(renderer.gameObject.name))
                return true;

            Component[] components = renderer.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component != null &&
                    IsWaterNameCandidate(component.GetType().Name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryReadStreamingState(
            StreamingWorld world,
            out bool settled,
            out string description,
            out bool running,
            out bool pending)
        {
            settled = false;
            description = "unknown";
            running = false;
            pending = false;

            if (world == null ||
                TerrainUpdateRunningField == null ||
                TerrainUpdatePendingField == null)
            {
                return false;
            }

            try
            {
                running = (bool)TerrainUpdateRunningField.GetValue(world);
                pending = (bool)TerrainUpdatePendingField.GetValue(world);
                settled = !world.IsInit &&
                    !world.IsRepositioningPlayer &&
                    !running &&
                    !pending;
                description = string.Format(
                    CultureInfo.InvariantCulture,
                    "init={0}, repositioning={1}, running={2}, pending={3}",
                    world.IsInit,
                    world.IsRepositioningPlayer,
                    running,
                    pending);
                return true;
            }
            catch (Exception exception)
            {
                description = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool AllRenderersResident(List<MeshRenderer> renderers)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null ||
                    !renderers[i].gameObject.activeInHierarchy)
                {
                    return false;
                }
            }

            return true;
        }

        private static int CountEnabled(List<MeshRenderer> renderers)
        {
            int count = 0;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null && renderers[i].enabled)
                    count++;
            }

            return count;
        }

        private static void SortByInstanceId<T>(List<T> objects)
            where T : UnityEngine.Object
        {
            objects.Sort(delegate(T left, T right)
            {
                return left.GetInstanceID().CompareTo(right.GetInstanceID());
            });
        }

        private static bool SameObjectList<T>(
            List<T> left,
            List<T> right)
            where T : UnityEngine.Object
        {
            if (left == null || right == null || left.Count != right.Count)
                return false;

            for (int i = 0; i < left.Count; i++)
            {
                if (left[i] != right[i])
                    return false;
            }

            return true;
        }
    }

    internal sealed class PortableRuntimeV2SteadyStateMetricSeries
    {
        private readonly int capacity;
        private readonly List<double> values;
        private double sum;
        private double maximum;

        internal PortableRuntimeV2SteadyStateMetricSeries(int capacity)
        {
            this.capacity = capacity;
            values = new List<double>(capacity);
            maximum = double.MinValue;
        }

        internal int Count
        {
            get { return values.Count; }
        }

        internal double Mean
        {
            get { return values.Count == 0 ? 0.0 : sum / values.Count; }
        }

        internal double Maximum
        {
            get { return values.Count == 0 ? 0.0 : maximum; }
        }

        internal void Add(double value)
        {
            if (values.Count >= capacity ||
                double.IsNaN(value) ||
                double.IsInfinity(value) ||
                value < 0.0)
            {
                return;
            }

            values.Add(value);
            sum += value;
            if (value > maximum)
                maximum = value;
        }

        internal double Median()
        {
            return Percentile(0.50);
        }

        internal double P95()
        {
            return Percentile(0.95);
        }

        internal string Summary(string unavailableText)
        {
            if (values.Count == 0)
                return unavailableText;

            return string.Format(
                CultureInfo.InvariantCulture,
                "mean={0:0.###} ms max={1:0.###} ms samples={2}",
                Mean,
                Maximum,
                Count);
        }

        private double Percentile(double percentile)
        {
            if (values.Count == 0)
                return 0.0;

            double[] ordered = values.ToArray();
            Array.Sort(ordered);
            int index = (int)Math.Ceiling(
                percentile * ordered.Length) - 1;
            index = Math.Max(0, Math.Min(index, ordered.Length - 1));
            return ordered[index];
        }
    }

    internal sealed class PortableRuntimeV2SteadyStateFrameTimingSeries
    {
        internal readonly PortableRuntimeV2SteadyStateMetricSeries Values;
        internal PortableRuntimeV2SteadyStateMetricAvailability Availability =
            PortableRuntimeV2SteadyStateMetricAvailability.Unavailable;
        internal string Failure;

        internal PortableRuntimeV2SteadyStateFrameTimingSeries(int capacity)
        {
            Values = new PortableRuntimeV2SteadyStateMetricSeries(capacity);
        }

        internal void Add(double value)
        {
            if (value <= 0.0)
                return;

            Values.Add(value);
            Availability = PortableRuntimeV2SteadyStateMetricAvailability.Valid;
        }

        internal void MarkInvalid(string failure)
        {
            Availability = PortableRuntimeV2SteadyStateMetricAvailability.Invalid;
            Failure = failure;
        }

        internal string Summary()
        {
            if (Availability !=
                PortableRuntimeV2SteadyStateMetricAvailability.Valid)
            {
                return Availability.ToString().ToUpperInvariant();
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "mean={0:0.###} ms max={1:0.###} ms samples={2}",
                Values.Mean,
                Values.Maximum,
                Values.Count);
        }
    }

    internal sealed class PortableRuntimeV2SteadyStateProfilerMetric
    {
        private readonly string label;
        private readonly PortableRuntimeV2SteadyStateMetricUnit unit;
        private readonly ProfilerCategory[] categories;
        private readonly string[] names;
        private ProfilerRecorder recorder;
        private bool hasRecorder;
        private int sampleCount;
        private double sum;
        private double maximum;

        internal string SelectedName { get; private set; }
        internal PortableRuntimeV2SteadyStateMetricAvailability CurrentAvailability
        {
            get { return availability; }
        }

        private PortableRuntimeV2SteadyStateMetricAvailability availability =
            PortableRuntimeV2SteadyStateMetricAvailability.Unsupported;

        internal PortableRuntimeV2SteadyStateProfilerMetric(
            string label,
            PortableRuntimeV2SteadyStateMetricUnit unit,
            ProfilerCategory[] categories,
            string[] names)
        {
            this.label = label;
            this.unit = unit;
            this.categories = categories;
            this.names = names;
        }

        internal void Start()
        {
            Stop();
            for (int categoryIndex = 0;
                categoryIndex < categories.Length;
                categoryIndex++)
            {
                for (int nameIndex = 0;
                    nameIndex < names.Length;
                    nameIndex++)
                {
                    try
                    {
                        ProfilerRecorder candidate = ProfilerRecorder.StartNew(
                            categories[categoryIndex],
                            names[nameIndex],
                            1,
                            ProfilerRecorderOptions.Default);
                        if (candidate.Valid)
                        {
                            recorder = candidate;
                            hasRecorder = true;
                            SelectedName = names[nameIndex];
                            availability =
                                PortableRuntimeV2SteadyStateMetricAvailability.Valid;
                            return;
                        }

                        candidate.Dispose();
                    }
                    catch
                    {
                        // An absent counter is expected across Unity versions.
                    }
                }
            }

            availability =
                PortableRuntimeV2SteadyStateMetricAvailability.Unsupported;
        }

        internal void Sample()
        {
            if (!hasRecorder)
                return;

            try
            {
                if (recorder.Count <= 0)
                    return;

                double value = recorder.LastValue;
                if (unit == PortableRuntimeV2SteadyStateMetricUnit.Milliseconds)
                    value /= 1000000.0;

                if (double.IsNaN(value) ||
                    double.IsInfinity(value) ||
                    value < 0.0)
                {
                    availability =
                        PortableRuntimeV2SteadyStateMetricAvailability.Invalid;
                    return;
                }

                sampleCount++;
                sum += value;
                if (value > maximum)
                    maximum = value;
            }
            catch (Exception exception)
            {
                availability =
                    PortableRuntimeV2SteadyStateMetricAvailability.Invalid;
                SelectedName = exception.GetType().Name;
            }
        }

        internal void Stop()
        {
            if (hasRecorder)
            {
                try
                {
                    recorder.Dispose();
                }
                catch
                {
                    availability =
                        PortableRuntimeV2SteadyStateMetricAvailability.Invalid;
                }
            }

            hasRecorder = false;
            if (availability ==
                    PortableRuntimeV2SteadyStateMetricAvailability.Valid &&
                sampleCount == 0)
            {
                availability =
                    PortableRuntimeV2SteadyStateMetricAvailability.Unavailable;
            }
        }

        internal string Summary()
        {
            string status = availability.ToString().ToUpperInvariant();
            if (sampleCount == 0)
                return label + ": " + status;

            string unitText = unit == PortableRuntimeV2SteadyStateMetricUnit.Bytes
                ? "bytes"
                : unit == PortableRuntimeV2SteadyStateMetricUnit.Count
                    ? "count"
                    : "ms";
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}: {1} mean={2:0.###} {3} max={4:0.###} {3} samples={5} source={6}",
                label,
                status,
                sum / sampleCount,
                unitText,
                maximum,
                sampleCount,
                SelectedName ?? "UNAVAILABLE");
        }
    }

    [Serializable]
    internal sealed class PortableRuntimeV2SteadyStateSampleResult
    {
        internal string Label;
        internal PortableRuntimeV2SteadyStateIsolationKind Isolation;
        internal int WarmupFrames;
        internal int MeasuredFrames;
        internal double ElapsedWallMilliseconds;
        internal PortableRuntimeV2SteadyStateMetricSeries FrameDeltas;
        internal PortableRuntimeV2SteadyStateFrameTimingSeries CpuTiming;
        internal PortableRuntimeV2SteadyStateFrameTimingSeries MainTiming;
        internal PortableRuntimeV2SteadyStateFrameTimingSeries RenderTiming;
        internal PortableRuntimeV2SteadyStateFrameTimingSeries GpuTiming;
        internal List<string> CounterLines = new List<string>();
        internal PortableRuntimeV2SteadyStateSceneSnapshot Baseline;
        internal bool StreamingSettled;
        internal bool SceneStable;
        internal bool RestoreVerified;
        internal bool SampleValid;
        internal bool Aborted;
        internal string Failure;

        internal string FormatSummary()
        {
            StringBuilder summary = new StringBuilder();
            summary.AppendLine("STEADY-STATE SAMPLE");
            summary.AppendLine("label: " + (Label ?? "UNAVAILABLE"));
            summary.AppendLine("isolation: " + Isolation);
            summary.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "frames: warmup={0} measured={1}",
                WarmupFrames,
                MeasuredFrames));
            summary.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "elapsed wall: {0:0.###} ms",
                ElapsedWallMilliseconds));

            if (FrameDeltas == null || FrameDeltas.Count == 0)
            {
                summary.AppendLine("frame delta: UNAVAILABLE");
                summary.AppendLine("derived FPS: UNAVAILABLE");
            }
            else
            {
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "mean frame: {0:0.###} ms",
                    FrameDeltas.Mean));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "median frame: {0:0.###} ms",
                    FrameDeltas.Median()));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "p95 frame: {0:0.###} ms",
                    FrameDeltas.P95()));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "max frame: {0:0.###} ms",
                    FrameDeltas.Maximum));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "derived FPS: {0:0.###}",
                    FrameDeltas.Mean > 0.0
                        ? 1000.0 / FrameDeltas.Mean
                        : 0.0));
            }

            summary.AppendLine("FrameTimingManager CPU: " +
                (CpuTiming == null ? "UNAVAILABLE" : CpuTiming.Summary()));
            summary.AppendLine("FrameTimingManager main: " +
                (MainTiming == null ? "UNAVAILABLE" : MainTiming.Summary()));
            summary.AppendLine("FrameTimingManager render: " +
                (RenderTiming == null ? "UNAVAILABLE" : RenderTiming.Summary()));
            summary.AppendLine("FrameTimingManager GPU: " +
                (GpuTiming == null ? "UNAVAILABLE" : GpuTiming.Summary()));

            for (int i = 0; i < CounterLines.Count; i++)
                summary.AppendLine(CounterLines[i]);

            if (Baseline == null)
            {
                summary.AppendLine("scene counts: UNAVAILABLE");
            }
            else
            {
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "active Terrain: {0}",
                    Baseline.ActiveTerrainCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "active exterior StreamingWorld Terrain: {0}",
                    Baseline.ActiveExteriorTerrains.Count));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "active TerrainCollider: {0}",
                    Baseline.ActiveTerrainColliderCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "unique TerrainData: {0}",
                    Baseline.UniqueTerrainDataCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "terrain nature renderers resident/enabled: {0}/{1}",
                    Baseline.NatureRenderers.Count,
                    Baseline.EnabledNatureRendererCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "stock CombinedModels renderers resident/enabled: {0}/{1}",
                    Baseline.CombinedModelsRenderers.Count,
                    Baseline.EnabledCombinedModelsRendererCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "standalone stock renderers resident/enabled: {0}/{1}",
                    Baseline.StandaloneStockRenderers.Count,
                    Baseline.EnabledStandaloneStockRendererCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "V2 candidate/fallback renderers resident/enabled: {0}/{1}",
                    Baseline.V2Renderers.Count,
                    Baseline.EnabledV2RendererCount));
                summary.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "separate water renderers resident/enabled: {0}/{1}",
                    Baseline.WaterRenderers.Count,
                    Baseline.EnabledWaterRendererCount));
            }

            summary.AppendLine("streaming settled: " + StreamingSettled);
            summary.AppendLine("scene stable: " + SceneStable);
            summary.AppendLine("restore verified: " + RestoreVerified);
            summary.AppendLine("sample valid: " + SampleValid);
            summary.AppendLine("aborted: " + Aborted);
            if (!string.IsNullOrEmpty(Failure))
                summary.AppendLine("failure: " + Failure);
            return summary.ToString().TrimEnd();
        }
    }

    /// <summary>
    /// Bounded Editor-only steady-state view/isolation capture. It has no
    /// runtime component and never changes the camera, player, terrain data,
    /// terrain colliders, streaming identity, or project settings.
    /// </summary>
    [InitializeOnLoad]
    internal static class PortableRuntimeV2SteadyStateABHarness
    {
        private const int WarmupFrameCount = 30;
        private const int MeasuredFrameCount = 180;
        private const string ResultSessionStateKey =
            "PortableRuntimeV2.SteadyStateAB.LastResult";

        private const string CurrentViewMenu =
            "Portable Runtime V2/Steady State/Capture Current View";
        private const string TerrainVisualOffMenu =
            "Portable Runtime V2/Steady State/Capture Terrain Visual Off";
        private const string TerrainNatureOffMenu =
            "Portable Runtime V2/Steady State/Capture Terrain Nature Off";
        private const string CombinedModelsOffMenu =
            "Portable Runtime V2/Steady State/Capture CombinedModels Visual Off";
        private const string TerrainSolidAlbedoMenu =
            "Portable Runtime V2/Steady State/Capture Terrain Solid Albedo";
        private const string V2VisualOffMenu =
            "Portable Runtime V2/Steady State/Capture V2 Visual Off";
        private const string WaterVisualOffMenu =
            "Portable Runtime V2/Steady State/Capture Water Visual Off";
        private const string StatusMenu =
            "Portable Runtime V2/Steady State/Status / Last Result";

        private static readonly FrameTiming[] FrameTimingBuffer =
            new FrameTiming[1];

        private static ActiveCapture activeCapture;
        private static PortableRuntimeV2SteadyStateSampleResult lastResult;
        private static string lastSummary;

        static PortableRuntimeV2SteadyStateABHarness()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeAssemblyReload;
            EditorApplication.quitting += OnQuitting;
            lastSummary = SessionState.GetString(ResultSessionStateKey, string.Empty);
        }

        internal static string GetIsolationName(
            PortableRuntimeV2SteadyStateIsolationKind kind)
        {
            switch (kind)
            {
                case PortableRuntimeV2SteadyStateIsolationKind.CurrentView:
                    return "Current View";
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff:
                    return "Terrain Visual Off";
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff:
                    return "Terrain Nature Off";
                case PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff:
                    return "CombinedModels Visual Off";
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo:
                    return "Terrain Solid Albedo";
                case PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff:
                    return "V2 Visual Off";
                case PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff:
                    return "Water Visual Off";
                default:
                    return "UNKNOWN";
            }
        }

        [MenuItem(CurrentViewMenu)]
        private static void CaptureCurrentView()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.CurrentView,
                "Capture Current View");
        }

        [MenuItem(CurrentViewMenu, true)]
        private static bool ValidateCaptureCurrentView()
        {
            return CanStartCapture();
        }

        [MenuItem(TerrainVisualOffMenu)]
        private static void CaptureTerrainVisualOff()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff,
                "Capture Terrain Visual Off");
        }

        [MenuItem(TerrainVisualOffMenu, true)]
        private static bool ValidateCaptureTerrainVisualOff()
        {
            return CanStartCapture();
        }

        [MenuItem(TerrainNatureOffMenu)]
        private static void CaptureTerrainNatureOff()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff,
                "Capture Terrain Nature Off");
        }

        [MenuItem(TerrainNatureOffMenu, true)]
        private static bool ValidateCaptureTerrainNatureOff()
        {
            return CanStartCapture();
        }

        [MenuItem(CombinedModelsOffMenu)]
        private static void CaptureCombinedModelsVisualOff()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff,
                "Capture CombinedModels Visual Off");
        }

        [MenuItem(CombinedModelsOffMenu, true)]
        private static bool ValidateCaptureCombinedModelsVisualOff()
        {
            return CanStartCapture();
        }

        [MenuItem(TerrainSolidAlbedoMenu)]
        private static void CaptureTerrainSolidAlbedo()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo,
                "Capture Terrain Solid Albedo");
        }

        [MenuItem(TerrainSolidAlbedoMenu, true)]
        private static bool ValidateCaptureTerrainSolidAlbedo()
        {
            return CanStartCapture();
        }

        [MenuItem(V2VisualOffMenu)]
        private static void CaptureV2VisualOff()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff,
                "Capture V2 Visual Off");
        }

        [MenuItem(V2VisualOffMenu, true)]
        private static bool ValidateCaptureV2VisualOff()
        {
            return CanStartCapture();
        }

        [MenuItem(WaterVisualOffMenu)]
        private static void CaptureWaterVisualOff()
        {
            Begin(
                PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff,
                "Capture Water Visual Off");
        }

        [MenuItem(WaterVisualOffMenu, true)]
        private static bool ValidateCaptureWaterVisualOff()
        {
            return CanStartCapture();
        }

        [MenuItem(StatusMenu)]
        private static void ShowStatus()
        {
            if (activeCapture != null)
            {
                UnityEngine.Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "STEADY-STATE CAPTURE ACTIVE: {0} warmup={1}/{2} measured={3}/{4}",
                    activeCapture.Label,
                    activeCapture.WarmupFrames,
                    WarmupFrameCount,
                    activeCapture.MeasuredFrames,
                    MeasuredFrameCount));
                return;
            }

            UnityEngine.Debug.Log(
                string.IsNullOrEmpty(lastSummary)
                    ? "STEADY-STATE CAPTURE: NO RESULT"
                    : lastSummary);
        }

        private static bool CanStartCapture()
        {
            return activeCapture == null &&
                EditorApplication.isPlaying &&
                !EditorApplication.isPaused &&
                !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating;
        }

        private static void Begin(
            PortableRuntimeV2SteadyStateIsolationKind kind,
            string label)
        {
            if (!CanStartCapture())
            {
                UnityEngine.Debug.LogWarning(
                    "STEADY-STATE CAPTURE NOT STARTED: Editor is not in a stable Play Mode state.");
                return;
            }

            PortableRuntimeV2SteadyStateSceneSnapshot baseline;
            string captureError;
            if (!PortableRuntimeV2SteadyStateSceneSnapshot.TryCapture(
                out baseline,
                out captureError))
            {
                UnityEngine.Debug.LogWarning(
                    "STEADY-STATE CAPTURE NOT STARTED: " + captureError);
                return;
            }

            if (!baseline.StreamingStateKnown || !baseline.StreamingSettled)
            {
                UnityEngine.Debug.LogWarning(
                    "STEADY-STATE CAPTURE NOT STARTED: terrain streaming is not settled: " +
                    baseline.StreamingStateDescription);
                return;
            }

            if (!HasRequiredTarget(kind, baseline))
                return;

            ActiveCapture capture = new ActiveCapture(kind, label, baseline);
            try
            {
                ApplySelectedIsolation(capture);
                capture.Metrics = CreateProfilerMetrics();
                for (int i = 0; i < capture.Metrics.Count; i++)
                    capture.Metrics[i].Start();

                capture.LastFrame = Time.frameCount;
                capture.WallClock.Start();
                activeCapture = capture;
                EditorApplication.update += Tick;
                UnityEngine.Debug.Log(
                    "STEADY-STATE BOUNDED CAPTURE ARMED: " + label +
                    " (30 warmup + 180 measured frames; state will restore automatically)");
            }
            catch (Exception exception)
            {
                RestoreVisualState(capture);
                StopMetrics(capture);
                UnityEngine.Debug.LogWarning(
                    "STEADY-STATE CAPTURE ABORTED BEFORE START: " +
                    exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static bool HasRequiredTarget(
            PortableRuntimeV2SteadyStateIsolationKind kind,
            PortableRuntimeV2SteadyStateSceneSnapshot snapshot)
        {
            if (IsTargetApplicable(kind, snapshot))
                return true;

            switch (kind)
            {
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff:
                    UnityEngine.Debug.Log(
                        "ACTIVE TERRAIN COMPONENTS: 0 \u2014 ISOLATION NOT APPLICABLE");
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff:
                    UnityEngine.Debug.Log(
                        "TERRAIN NATURE RENDERERS: 0 \u2014 ISOLATION NOT APPLICABLE");
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff:
                    UnityEngine.Debug.Log(
                        "STOCK COMBINEDMODELS RENDERERS: 0 \u2014 ISOLATION NOT APPLICABLE");
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo:
                    UnityEngine.Debug.Log(
                        "ACTIVE EXTERIOR STREAMINGWORLD TERRAIN: 0 \u2014 ISOLATION NOT APPLICABLE");
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff:
                    UnityEngine.Debug.Log(
                        "V2 RESIDENT RENDERERS: 0 \u2014 ISOLATION NOT APPLICABLE");
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff:
                    UnityEngine.Debug.Log(
                        "SEPARATE EXTERIOR WATER RENDERER: NOT IDENTIFIED \u2014 ISOLATION NOT APPLICABLE");
                    break;
            }

            return false;
        }

        internal static bool IsTargetApplicable(
            PortableRuntimeV2SteadyStateIsolationKind kind,
            PortableRuntimeV2SteadyStateSceneSnapshot snapshot)
        {
            if (snapshot == null)
                return false;

            switch (kind)
            {
                case PortableRuntimeV2SteadyStateIsolationKind.CurrentView:
                    return true;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff:
                    return snapshot.ActiveTerrains.Count > 0;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff:
                    return snapshot.NatureRenderers.Count > 0;
                case PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff:
                    return snapshot.CombinedModelsRenderers.Count > 0;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo:
                    return snapshot.ActiveExteriorTerrains.Count > 0;
                case PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff:
                    return snapshot.V2Renderers.Count > 0;
                case PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff:
                    return snapshot.WaterRenderers.Count > 0;
                default:
                    return false;
            }
        }

        private static void ApplySelectedIsolation(ActiveCapture capture)
        {
            switch (capture.Isolation)
            {
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainVisualOff:
                    for (int i = 0; i < capture.Baseline.ActiveTerrains.Count; i++)
                    {
                        TerrainDrawHeightmapState state =
                            new TerrainDrawHeightmapState(
                                capture.Baseline.ActiveTerrains[i]);
                        capture.TerrainStates.Add(state);
                        state.ApplyOff();
                    }
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainNatureOff:
                    AddRendererStates(
                        capture.Baseline.NatureRenderers,
                        capture.RendererStates);
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.CombinedModelsVisualOff:
                    AddRendererStates(
                        capture.Baseline.CombinedModelsRenderers,
                        capture.RendererStates);
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.TerrainSolidAlbedo:
                    string materialError;
                    capture.TerrainSolidAlbedoMaterial =
                        PortableRuntimeV2SteadyStateTerrainSolidAlbedo.CreateMaterial(
                            out materialError);
                    if (capture.TerrainSolidAlbedoMaterial == null)
                        throw new InvalidOperationException(materialError);

                    for (int i = 0; i < capture.Baseline.ActiveExteriorTerrains.Count; i++)
                    {
                        PortableRuntimeV2SteadyStateTerrainMaterialState state =
                            new PortableRuntimeV2SteadyStateTerrainMaterialState(
                                capture.Baseline.ActiveExteriorTerrains[i],
                                capture.TerrainSolidAlbedoMaterial);
                        capture.TerrainSolidAlbedoStates.Add(state);
                        if (!state.Apply())
                        {
                            throw new InvalidOperationException(
                                "Terrain solid-albedo materialTemplate assignment failed closed for " +
                                capture.Baseline.ActiveExteriorTerrains[i].name + ".");
                        }
                    }
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.V2VisualOff:
                    AddRendererStates(
                        capture.Baseline.V2Renderers,
                        capture.RendererStates);
                    break;
                case PortableRuntimeV2SteadyStateIsolationKind.WaterVisualOff:
                    AddRendererStates(
                        capture.Baseline.WaterRenderers,
                        capture.RendererStates);
                    break;
            }

            for (int i = 0; i < capture.RendererStates.Count; i++)
                capture.RendererStates[i].ApplyOff();
        }

        private static void AddRendererStates(
            List<MeshRenderer> renderers,
            List<RendererEnabledState> states)
        {
            for (int i = 0; i < renderers.Count; i++)
                states.Add(new RendererEnabledState(renderers[i]));
        }

        private static List<PortableRuntimeV2SteadyStateProfilerMetric>
            CreateProfilerMetrics()
        {
            ProfilerCategory[] timingCategories =
                new[] { ProfilerCategory.Internal };
            ProfilerCategory[] renderCategories =
                new[] { ProfilerCategory.Render, ProfilerCategory.Internal };
            ProfilerCategory[] memoryCategories =
                new[] { ProfilerCategory.Memory, ProfilerCategory.Internal };
            List<PortableRuntimeV2SteadyStateProfilerMetric> metrics =
                new List<PortableRuntimeV2SteadyStateProfilerMetric>();

            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "CPU frame marker",
                PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                timingCategories,
                new[] { "CPU Frame Time", "CPU Total Frame Time" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "main-thread marker",
                PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                timingCategories,
                new[] { "CPU Main Thread Frame Time", "Main Thread" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "render-thread marker",
                PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                timingCategories,
                new[] { "CPU Render Thread Frame Time", "Render Thread" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Camera.Render",
                PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                timingCategories,
                new[] { "Camera.Render" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Culling",
                PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                timingCategories,
                new[] { "Culling" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Batches Count",
                PortableRuntimeV2SteadyStateMetricUnit.Count,
                renderCategories,
                new[] { "Batches Count", "Batches" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "SetPass Calls",
                PortableRuntimeV2SteadyStateMetricUnit.Count,
                renderCategories,
                new[] { "SetPass Calls", "SetPass Calls Count" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Draw Calls",
                PortableRuntimeV2SteadyStateMetricUnit.Count,
                renderCategories,
                new[] { "Draw Calls", "Draw Calls Count" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Triangles",
                PortableRuntimeV2SteadyStateMetricUnit.Count,
                renderCategories,
                new[] { "Triangles", "Triangles Count" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "Vertices",
                PortableRuntimeV2SteadyStateMetricUnit.Count,
                renderCategories,
                new[] { "Vertices", "Vertices Count" }));
            metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                "GC Allocated In Frame",
                PortableRuntimeV2SteadyStateMetricUnit.Bytes,
                memoryCategories,
                new[] { "GC Allocated In Frame" }));

            string[] terrainMarkers = new[]
            {
                "TerrainManager.CullAllTerrains",
                "Terrain.Heightmap.RenderStep1",
                "Terrain.Heightmap.RenderStep2",
                "Terrain.Heightmap.RenderStep3",
                "Terrain.Details.Render",
                "Terrain.Trees.Render",
                "Terrain.UpdateSplatProperties",
                "Terrain.UpdateSplatMaterials",
                "Terrain.FlushDirty",
                "Terrain.Trees.OnWillRender",
            };
            for (int i = 0; i < terrainMarkers.Length; i++)
            {
                metrics.Add(new PortableRuntimeV2SteadyStateProfilerMetric(
                    terrainMarkers[i],
                    PortableRuntimeV2SteadyStateMetricUnit.Milliseconds,
                    renderCategories,
                    new[] { terrainMarkers[i] }));
            }

            return metrics;
        }

        private static void Tick()
        {
            ActiveCapture capture = activeCapture;
            if (capture == null)
                return;

            if (!EditorApplication.isPlaying)
            {
                Abort("Play Mode stopped.");
                return;
            }

            if (EditorApplication.isPaused)
            {
                Abort("Play Mode paused.");
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Abort("Compilation or asset update started.");
                return;
            }

            int currentFrame = Time.frameCount;
            if (currentFrame == capture.LastFrame)
                return;
            capture.LastFrame = currentFrame;

            string stabilityReason;
            if (!capture.Baseline.IsStableNow(out stabilityReason))
            {
                Abort(stabilityReason);
                return;
            }

            if (capture.WarmupFrames < WarmupFrameCount)
            {
                capture.WarmupFrames++;
                return;
            }

            capture.FrameDeltas.Add(Time.unscaledDeltaTime * 1000.0);
            RecordFrameTiming(capture);
            for (int i = 0; i < capture.Metrics.Count; i++)
                capture.Metrics[i].Sample();
            capture.MeasuredFrames++;

            if (capture.MeasuredFrames >= MeasuredFrameCount)
                Finish();
        }

        private static void RecordFrameTiming(ActiveCapture capture)
        {
            try
            {
                FrameTimingManager.CaptureFrameTimings();
                uint count = FrameTimingManager.GetLatestTimings(
                    1,
                    FrameTimingBuffer);
                if (count == 0)
                    return;

                FrameTiming timing = FrameTimingBuffer[0];
                capture.CpuTiming.Add(timing.cpuFrameTime);
                capture.MainTiming.Add(timing.cpuMainThreadFrameTime);
                capture.RenderTiming.Add(timing.cpuRenderThreadFrameTime);
                capture.GpuTiming.Add(timing.gpuFrameTime);
            }
            catch (Exception exception)
            {
                string failure =
                    exception.GetType().Name + ": " + exception.Message;
                capture.CpuTiming.MarkInvalid(failure);
                capture.MainTiming.MarkInvalid(failure);
                capture.RenderTiming.MarkInvalid(failure);
                capture.GpuTiming.MarkInvalid(failure);
            }
        }

        private static void Finish()
        {
            ActiveCapture capture = activeCapture;
            if (capture == null)
                return;

            activeCapture = null;
            EditorApplication.update -= Tick;
            capture.WallClock.Stop();

            PortableRuntimeV2SteadyStateSceneSnapshot endSnapshot;
            string endError;
            bool endStable =
                PortableRuntimeV2SteadyStateSceneSnapshot.TryCapture(
                    out endSnapshot,
                    out endError) &&
                capture.Baseline.IsSameIdentity(endSnapshot) &&
                endSnapshot.StreamingSettled &&
                Vector3.SqrMagnitude(
                    endSnapshot.PlayerPosition - capture.Baseline.PlayerPosition) <=
                    0.0001f;

            if (!endStable)
            {
                capture.Aborted = true;
                capture.Failure = string.IsNullOrEmpty(endError)
                    ? "End-of-sample scene identity or streaming stability failed."
                    : endError;
            }

            bool restoreVerified = RestoreAndVerify(capture);
            StopMetrics(capture);

            PortableRuntimeV2SteadyStateSampleResult result =
                BuildResult(
                    capture,
                    endSnapshot,
                    endStable,
                    restoreVerified);
            PublishResult(result);
        }

        private static void Abort(string reason)
        {
            ActiveCapture capture = activeCapture;
            if (capture == null)
                return;

            activeCapture = null;
            EditorApplication.update -= Tick;
            capture.WallClock.Stop();
            capture.Aborted = true;
            capture.Failure = reason;

            bool restoreVerified = RestoreAndVerify(capture);
            StopMetrics(capture);

            PortableRuntimeV2SteadyStateSampleResult result =
                BuildResult(
                    capture,
                    null,
                    false,
                    restoreVerified);
            PublishResult(result);
        }

        private static bool RestoreAndVerify(ActiveCapture capture)
        {
            bool restored = RestoreVisualState(capture);
            PortableRuntimeV2SteadyStateSceneSnapshot restoredSnapshot;
            string error;
            bool snapshotRestored =
                PortableRuntimeV2SteadyStateSceneSnapshot.TryCapture(
                    out restoredSnapshot,
                    out error);
            bool authorityRestored = snapshotRestored &&
                capture.Baseline.VerifyAuthorityUnchanged(restoredSnapshot);
            return restored && snapshotRestored && authorityRestored;
        }

        private static bool RestoreVisualState(ActiveCapture capture)
        {
            bool restored = true;
            for (int i = 0; i < capture.TerrainStates.Count; i++)
            {
                try
                {
                    restored &= capture.TerrainStates[i].Restore();
                }
                catch
                {
                    restored = false;
                }
            }

            for (int i = 0; i < capture.RendererStates.Count; i++)
            {
                try
                {
                    restored &= capture.RendererStates[i].Restore();
                }
                catch
                {
                    restored = false;
                }
            }

            for (int i = 0; i < capture.TerrainSolidAlbedoStates.Count; i++)
            {
                try
                {
                    restored &= capture.TerrainSolidAlbedoStates[i].Restore();
                }
                catch
                {
                    restored = false;
                }
            }

            Material diagnosticMaterial = capture.TerrainSolidAlbedoMaterial;
            capture.TerrainSolidAlbedoMaterial = null;
            DestroySolidAlbedoMaterialIfUnreferenced(diagnosticMaterial);

            return restored;
        }

        private static void DestroySolidAlbedoMaterialIfUnreferenced(Material material)
        {
            if (material == null)
                return;

            Terrain[] terrains = UnityEngine.Object.FindObjectsOfType<Terrain>(true);
            for (int i = 0; i < terrains.Length; i++)
            {
                if (terrains[i] != null && terrains[i].materialTemplate == material)
                    return;
            }

            UnityEngine.Object.DestroyImmediate(material);
        }

        private static void StopMetrics(ActiveCapture capture)
        {
            for (int i = 0; i < capture.Metrics.Count; i++)
                capture.Metrics[i].Stop();
        }

        private static PortableRuntimeV2SteadyStateSampleResult BuildResult(
            ActiveCapture capture,
            PortableRuntimeV2SteadyStateSceneSnapshot endSnapshot,
            bool endStable,
            bool restoreVerified)
        {
            PortableRuntimeV2SteadyStateSampleResult result =
                new PortableRuntimeV2SteadyStateSampleResult();
            result.Label = capture.Label;
            result.Isolation = capture.Isolation;
            result.WarmupFrames = capture.WarmupFrames;
            result.MeasuredFrames = capture.MeasuredFrames;
            result.ElapsedWallMilliseconds =
                capture.WallClock.Elapsed.TotalMilliseconds;
            result.FrameDeltas = capture.FrameDeltas;
            result.CpuTiming = capture.CpuTiming;
            result.MainTiming = capture.MainTiming;
            result.RenderTiming = capture.RenderTiming;
            result.GpuTiming = capture.GpuTiming;
            result.Baseline = capture.Baseline;
            result.StreamingSettled =
                capture.Baseline.StreamingSettled &&
                (endSnapshot == null || endSnapshot.StreamingSettled);
            result.SceneStable = endStable;
            result.RestoreVerified = restoreVerified;
            result.Aborted = capture.Aborted;
            result.Failure = capture.Failure;
            result.SampleValid = !capture.Aborted &&
                endStable &&
                restoreVerified &&
                capture.MeasuredFrames == MeasuredFrameCount;

            for (int i = 0; i < capture.Metrics.Count; i++)
                result.CounterLines.Add(capture.Metrics[i].Summary());
            return result;
        }

        private static void PublishResult(
            PortableRuntimeV2SteadyStateSampleResult result)
        {
            lastResult = result;
            lastSummary = result.FormatSummary();
            SessionState.SetString(ResultSessionStateKey, lastSummary);
            if (result.SampleValid)
                UnityEngine.Debug.Log(lastSummary);
            else
                UnityEngine.Debug.LogWarning(lastSummary);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange stateChange)
        {
            if (activeCapture == null)
                return;

            if (stateChange == PlayModeStateChange.ExitingPlayMode ||
                stateChange == PlayModeStateChange.EnteredEditMode)
            {
                Abort("Play Mode lifecycle changed.");
            }
        }

        private static void BeforeAssemblyReload()
        {
            RestoreWithoutResult();
        }

        private static void OnQuitting()
        {
            RestoreWithoutResult();
        }

        private static void RestoreWithoutResult()
        {
            ActiveCapture capture = activeCapture;
            if (capture == null)
                return;

            activeCapture = null;
            EditorApplication.update -= Tick;
            RestoreVisualState(capture);
            StopMetrics(capture);
        }

        private sealed class ActiveCapture
        {
            internal readonly PortableRuntimeV2SteadyStateIsolationKind Isolation;
            internal readonly string Label;
            internal readonly PortableRuntimeV2SteadyStateSceneSnapshot Baseline;
            internal readonly List<TerrainDrawHeightmapState> TerrainStates =
                new List<TerrainDrawHeightmapState>();
            internal readonly List<RendererEnabledState> RendererStates =
                new List<RendererEnabledState>();
            internal readonly List<PortableRuntimeV2SteadyStateTerrainMaterialState>
                TerrainSolidAlbedoStates =
                    new List<PortableRuntimeV2SteadyStateTerrainMaterialState>();
            internal Material TerrainSolidAlbedoMaterial;
            internal readonly PortableRuntimeV2SteadyStateMetricSeries FrameDeltas =
                new PortableRuntimeV2SteadyStateMetricSeries(MeasuredFrameCount);
            internal readonly PortableRuntimeV2SteadyStateFrameTimingSeries CpuTiming =
                new PortableRuntimeV2SteadyStateFrameTimingSeries(MeasuredFrameCount);
            internal readonly PortableRuntimeV2SteadyStateFrameTimingSeries MainTiming =
                new PortableRuntimeV2SteadyStateFrameTimingSeries(MeasuredFrameCount);
            internal readonly PortableRuntimeV2SteadyStateFrameTimingSeries RenderTiming =
                new PortableRuntimeV2SteadyStateFrameTimingSeries(MeasuredFrameCount);
            internal readonly PortableRuntimeV2SteadyStateFrameTimingSeries GpuTiming =
                new PortableRuntimeV2SteadyStateFrameTimingSeries(MeasuredFrameCount);
            internal readonly Stopwatch WallClock = new Stopwatch();
            internal List<PortableRuntimeV2SteadyStateProfilerMetric> Metrics =
                new List<PortableRuntimeV2SteadyStateProfilerMetric>();
            internal int WarmupFrames;
            internal int MeasuredFrames;
            internal int LastFrame = -1;
            internal bool Aborted;
            internal string Failure;

            internal ActiveCapture(
                PortableRuntimeV2SteadyStateIsolationKind isolation,
                string label,
                PortableRuntimeV2SteadyStateSceneSnapshot baseline)
            {
                Isolation = isolation;
                Label = label;
                Baseline = baseline;
            }
        }
    }
}
#endif
