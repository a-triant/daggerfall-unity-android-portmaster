#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.RmbLodExperiments
{
    /// <summary>
    /// Candidate-independent, Editor-only source screen for offline RMB hybrids.
    /// It discovers placements from the canonical map, groups by source identity,
    /// classifies static and stock-window submeshes from MaterialReader, and probes
    /// climate variants without changing production renderers or saving assets.
    /// </summary>
    internal static class PortableRuntimeV2UniversalRmbHybridScreen
    {
        private const string MenuPath =
            "Daggerfall Tools/Portable Runtime V2/Experiments/Screen Daggerfall City RMBs for Universal Hybrid";
        private const int DaggerfallCityMapId = 1291010263;
        private const int ExpectedCityWidth = 8;
        private const int ExpectedCityHeight = 8;
        private const int MaximumVariantTextureResolutions = 4096;
        private const string EvidenceFolderName = "UniversalRmbHybridCityScreen";

        private static readonly ClimateBases[] ClimateBasesToProbe =
        {
            ClimateBases.Desert,
            ClimateBases.Mountain,
            ClimateBases.Temperate,
            ClimateBases.Swamp
        };

        private static readonly ClimateSeason[] SeasonsToProbe =
        {
            ClimateSeason.Winter,
            ClimateSeason.Summer,
            ClimateSeason.Rain
        };

        private sealed class Placement
        {
            public int X;
            public int Y;
            public string BlockName;
        }

        private sealed class SourceCandidate
        {
            public string BlockName;
            public readonly List<Placement> Placements = new List<Placement>();
            public readonly List<SlotProbe> StaticSlots = new List<SlotProbe>();
            public readonly List<SlotProbe> WindowSlots = new List<SlotProbe>();
            public readonly List<string> Reasons = new List<string>();
            public int ArchiveRecord = -1;
            public long ArchivePosition;
            public int SourceSlots;
            public int SourceTriangles;
            public int SourceVertices;
            public int StaticTriangles;
            public int WindowTriangles;
            public bool HasUnknown;
            public bool HasIncompatibility;
            public string SourceMeshName;
            public string CanonicalTextureSignature;
            public ProbeDisposition TemperateWinterDisposition;
            public string TemperateWinterReason;
        }

        private sealed class SlotProbe
        {
            public int Slot;
            public int Archive;
            public int Record;
            public int Frame;
            public string Key;
            public int Triangles;
        }

        private sealed class VariantTextureProbe
        {
            public string Key;
            public int Archive;
            public int Record;
            public int Frame;
            public ProbeDisposition Disposition;
            public string Reason;
            public Material Material;
            public Texture2D Texture;
            public string FamilySignature;
        }

        private sealed class VariantResult
        {
            public string BlockName;
            public ClimateBases Climate;
            public ClimateSeason Season;
            public ProbeDisposition Disposition;
            public string Reason;
            public string TextureIdentitySignature;
            public bool SameAsTemperateWinter;
            public int UniqueTextureObjects;
            public int FamilyCount;
            public string SourceToEffectiveMap;
            public readonly List<VariantTextureProbe> Textures = new List<VariantTextureProbe>();
        }

        private sealed class TextureAlphaAudit
        {
            public ProbeDisposition Disposition;
            public string Reason;
        }

        private sealed class FamilyUsage
        {
            public string Signature;
            public int Width;
            public int Height;
            public int MipCount;
            public TextureFormat Format;
            public long BytesPerLayer;
            public readonly HashSet<int> TextureIds = new HashSet<int>();
            public readonly SortedSet<string> Variants = new SortedSet<string>(StringComparer.Ordinal);
        }

        private enum ProbeDisposition
        {
            Supported,
            Incompatible,
            Unknown
        }

        [MenuItem(MenuPath)]
        private static void RunFromMenu()
        {
            string result;
            try
            {
                result = RunCityScreen();
            }
            catch (Exception exception)
            {
                result = "UNIVERSAL_RMB_CITY_SCREEN_STOP; " + exception;
                Debug.LogWarning(result);
                return;
            }

            Debug.Log(result);
        }

        private static string RunCityScreen()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("The offline RMB screen requires idle, stopped Edit Mode.");

            DaggerfallUnity dfUnity = DaggerfallUnity.Instance;
            if (dfUnity == null)
                throw new InvalidOperationException("DaggerfallUnity is unavailable.");
            dfUnity.EditorUpdate();
            if (!dfUnity.IsReady || !dfUnity.IsPathValidated || dfUnity.ContentReader == null ||
                dfUnity.ContentReader.BlockFileReader == null || dfUnity.MaterialReader == null ||
                !dfUnity.Option_CombineRMB)
                throw new InvalidOperationException("Validated Arena2 readers and stock CombinedModels are required.");

            DFLocation location = dfUnity.ContentReader.MapFileReader.GetLocation("Daggerfall", "Daggerfall");
            if (!location.Loaded || location.MapTableData.MapId != DaggerfallCityMapId ||
                location.Exterior.ExteriorData.Width != ExpectedCityWidth ||
                location.Exterior.ExteriorData.Height != ExpectedCityHeight)
                throw new InvalidOperationException("Canonical Daggerfall City map identity or 8x8 layout changed.");

            List<string> placementErrors = new List<string>();
            SortedDictionary<string, SourceCandidate> candidates = ReadCityCandidates(dfUnity, location, placementErrors);
            if (candidates.Count == 0)
                throw new InvalidDataException("The canonical Daggerfall City map yielded no resolvable RMB identities.");

            Scene preview = EditorSceneManager.NewPreviewScene();
            if (!preview.IsValid() || !preview.isLoaded)
                throw new InvalidOperationException("Unity did not create a valid source PreviewScene.");

            List<GameObject> roots = new List<GameObject>();
            Dictionary<string, VariantTextureProbe> textureVariantCache =
                new Dictionary<string, VariantTextureProbe>(StringComparer.Ordinal);
            Dictionary<int, TextureAlphaAudit> alphaAuditCache = new Dictionary<int, TextureAlphaAudit>();
            SortedDictionary<string, FamilyUsage> sharedFamilies =
                new SortedDictionary<string, FamilyUsage>(StringComparer.Ordinal);
            List<VariantResult> allVariants = new List<VariantResult>();
            int variantTextureResolutions = 0;
            int totalPlacements = 0;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string evidenceFolder = Path.Combine(projectRoot, "RuntimeValidation_RmbHybrid",
                EvidenceFolderName + "_" + stamp);
            Directory.CreateDirectory(evidenceFolder);

            try
            {
                foreach (SourceCandidate candidate in candidates.Values)
                {
                    totalPlacements += candidate.Placements.Count;
                    try
                    {
                        ReadSourceCandidate(dfUnity, location, preview, candidate, roots);
                    }
                    catch (Exception exception)
                    {
                        AddIssue(candidate, ProbeDisposition.Unknown,
                            exception.GetType().Name + ":" + exception.Message);
                    }

                    VariantResult canonical = ScreenClimateVariant(dfUnity, candidate,
                        ClimateBases.Temperate, ClimateSeason.Winter, textureVariantCache,
                        alphaAuditCache, sharedFamilies, ref variantTextureResolutions);
                    candidate.CanonicalTextureSignature = canonical.TextureIdentitySignature;
                    candidate.TemperateWinterDisposition = canonical.Disposition;
                    candidate.TemperateWinterReason = canonical.Reason;
                    allVariants.Add(canonical);

                    for (int climateIndex = 0; climateIndex < ClimateBasesToProbe.Length; climateIndex++)
                    {
                        for (int seasonIndex = 0; seasonIndex < SeasonsToProbe.Length; seasonIndex++)
                        {
                            ClimateBases climate = ClimateBasesToProbe[climateIndex];
                            ClimateSeason season = SeasonsToProbe[seasonIndex];
                            if (climate == ClimateBases.Temperate && season == ClimateSeason.Winter)
                                continue;

                            VariantResult variant = ScreenClimateVariant(dfUnity, candidate, climate, season,
                                textureVariantCache, alphaAuditCache, sharedFamilies,
                                ref variantTextureResolutions);
                            variant.SameAsTemperateWinter =
                                variant.Disposition == ProbeDisposition.Supported &&
                                canonical.Disposition == ProbeDisposition.Supported &&
                                String.Equals(variant.TextureIdentitySignature,
                                    canonical.TextureIdentitySignature, StringComparison.Ordinal);
                            allVariants.Add(variant);
                        }
                    }

                    if (canonical.Disposition == ProbeDisposition.Supported)
                        canonical.SameAsTemperateWinter = true;
                }

                string candidatePath = Path.Combine(evidenceFolder, "city-candidate-screen.tsv");
                string variantPath = Path.Combine(evidenceFolder, "climate-variant-matrix.tsv");
                string familyPath = Path.Combine(evidenceFolder, "shared-texture-families.tsv");
                string summaryPath = Path.Combine(evidenceFolder, "screen-summary.log");
                WriteCandidateTable(candidatePath, candidates.Values);
                WriteVariantTable(variantPath, allVariants);
                WriteFamilyTable(familyPath, sharedFamilies);
                WriteSummary(summaryPath, location, totalPlacements, candidates.Values,
                    allVariants, sharedFamilies, placementErrors, variantTextureResolutions,
                    textureVariantCache.Count);

                return "UNIVERSAL_RMB_CITY_SCREEN_COMPLETE; placements=" + totalPlacements +
                    "; uniqueRmbIdentities=" + candidates.Count + "; climateCells=" + allVariants.Count +
                    "; candidateReport=" + candidatePath + "; climateMatrix=" + variantPath +
                    "; summary=" + summaryPath;
            }
            finally
            {
                for (int i = roots.Count - 1; i >= 0; i--)
                    if (roots[i] != null)
                        UnityEngine.Object.DestroyImmediate(roots[i]);
                if (preview.IsValid() && preview.isLoaded)
                    EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static SortedDictionary<string, SourceCandidate> ReadCityCandidates(
            DaggerfallUnity dfUnity, DFLocation location, List<string> placementErrors)
        {
            SortedDictionary<string, SourceCandidate> candidates =
                new SortedDictionary<string, SourceCandidate>(StringComparer.OrdinalIgnoreCase);

            for (int y = 0; y < location.Exterior.ExteriorData.Height; y++)
            {
                for (int x = 0; x < location.Exterior.ExteriorData.Width; x++)
                {
                    string raw = dfUnity.ContentReader.MapFileReader.GetRmbBlockName(location, x, y);
                    string name = dfUnity.ContentReader.BlockFileReader.CheckName(raw);
                    if (String.IsNullOrWhiteSpace(name) ||
                        !name.EndsWith(".RMB", StringComparison.OrdinalIgnoreCase))
                    {
                        placementErrors.Add("grid=(" + x + "," + y + "); raw=" + (raw ?? "<null>") +
                            "; reason=unresolved-RMB-name");
                        continue;
                    }

                    name = name.Trim().ToUpperInvariant();
                    if (!candidates.TryGetValue(name, out SourceCandidate candidate))
                    {
                        candidate = new SourceCandidate { BlockName = name };
                        candidates.Add(name, candidate);
                    }

                    candidate.Placements.Add(new Placement { X = x, Y = y, BlockName = name });
                }
            }

            return candidates;
        }

        private static void ReadSourceCandidate(
            DaggerfallUnity dfUnity, DFLocation location, Scene preview,
            SourceCandidate candidate, List<GameObject> roots)
        {
            if (candidate.Placements.Count == 0)
            {
                AddIssue(candidate, ProbeDisposition.Unknown, "No resolved map placements.");
                return;
            }

            DFBlock block;
            if (!RMBLayout.GetBlockData(candidate.BlockName, out block) ||
                !String.Equals(block.Name, candidate.BlockName, StringComparison.OrdinalIgnoreCase))
            {
                AddIssue(candidate, ProbeDisposition.Unknown, "BLOCKS.BSA identity did not resolve to the requested RMB name.");
                return;
            }

            candidate.ArchiveRecord = block.Index;
            candidate.ArchivePosition = Convert.ToInt64(block.Position, CultureInfo.InvariantCulture);

            GameObject root = RMBLayout.CreateBaseGameObject(ref block,
                candidate.Placements[0].X, candidate.Placements[0].Y);
            if (root == null)
            {
                AddIssue(candidate, ProbeDisposition.Unknown, "RMBLayout returned no stock source root.");
                return;
            }

            root.hideFlags = HideFlags.HideAndDontSave;
            SceneManager.MoveGameObjectToScene(root, preview);
            roots.Add(root);

            MeshFilter filter = FindCombinedModels(root.transform);
            MeshRenderer renderer = filter == null ? null : filter.GetComponent<MeshRenderer>();
            DaggerfallMesh windowOwner = filter == null ? null : filter.GetComponent<DaggerfallMesh>();
            Mesh mesh = filter == null ? null : filter.sharedMesh;
            int[] textureKeys = windowOwner == null ? null : windowOwner.GetDefaultTextures();
            Material[] materials = renderer == null ? null : renderer.sharedMaterials;

            if (filter == null || renderer == null || windowOwner == null || mesh == null ||
                textureKeys == null || materials == null || textureKeys.Length != mesh.subMeshCount ||
                materials.Length != mesh.subMeshCount)
            {
                AddIssue(candidate, ProbeDisposition.Unknown,
                    "CombinedModels mesh, DaggerfallMesh owner, material, or texture-key arrays are not slot-aligned.");
                return;
            }

            candidate.SourceMeshName = filter.name;
            candidate.SourceSlots = mesh.subMeshCount;
            candidate.SourceVertices = mesh.vertexCount;
            if (candidate.SourceSlots <= 0 || candidate.SourceVertices <= 0)
                AddIssue(candidate, ProbeDisposition.Unknown, "CombinedModels source mesh is empty.");

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            if (vertices.Length != mesh.vertexCount || normals.Length != vertices.Length ||
                (tangents.Length != 0 && tangents.Length != vertices.Length))
                AddIssue(candidate, ProbeDisposition.Incompatible,
                    "Position/normal/tangent channels are not aligned for the existing one-static-mesh builder.");

            List<Vector4> uv4 = new List<Vector4>();
            mesh.GetUVs(3, uv4);
            for (int i = 0; i < uv4.Count; i++)
            {
                if (uv4[i].sqrMagnitude > 0.0000001f)
                {
                    AddIssue(candidate, ProbeDisposition.Incompatible,
                        "Source UV4 is occupied and cannot safely carry texture-family metadata.");
                    break;
                }
            }

            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                int archive, record, frame;
                MaterialReader.ReverseTextureKey(textureKeys[slot], out archive, out record, out frame);
                int triangles = mesh.GetTriangles(slot, true).Length / 3;
                candidate.SourceTriangles += triangles;

                CachedMaterial cached;
                if (!dfUnity.MaterialReader.GetCachedMaterial(archive, record, frame, out cached))
                {
                    AddIssue(candidate, ProbeDisposition.Unknown,
                        "MaterialReader has no source identity for slot " + slot + ".");
                    continue;
                }

                SlotProbe slotProbe = new SlotProbe
                {
                    Slot = slot,
                    Archive = archive,
                    Record = record,
                    Frame = frame,
                    Key = FormatTextureKey(archive, record, frame),
                    Triangles = triangles
                };

                if (cached.isWindow)
                {
                    candidate.WindowSlots.Add(slotProbe);
                    candidate.WindowTriangles += triangles;
                    Material windowMaterial = materials[slot];
                    if (windowMaterial == null || !windowMaterial.HasProperty("_MainTex") ||
                        !windowMaterial.IsKeywordEnabled("_EMISSION"))
                    {
                        AddIssue(candidate, ProbeDisposition.Incompatible,
                            "Stock dynamic window slot " + slot + " does not retain its textured emissive material.");
                    }
                    continue;
                }

                candidate.StaticSlots.Add(slotProbe);
                candidate.StaticTriangles += triangles;
            }

            if (candidate.StaticSlots.Count == 0)
                AddIssue(candidate, ProbeDisposition.Incompatible,
                    "No ordinary static geometry exists to consolidate; stock presentation is retained.");
            if (candidate.SourceTriangles <= 0 ||
                candidate.SourceTriangles != candidate.StaticTriangles + candidate.WindowTriangles)
                AddIssue(candidate, ProbeDisposition.Unknown,
                    "Source triangle accounting does not reconcile across static and dynamic-window slots.");

            // Ensure every placement name maps back to this exact retained source identity.
            for (int i = 0; i < candidate.Placements.Count; i++)
            {
                Placement placement = candidate.Placements[i];
                string resolved = dfUnity.ContentReader.MapFileReader.GetRmbBlockName(
                    location, placement.X, placement.Y);
                resolved = dfUnity.ContentReader.BlockFileReader.CheckName(resolved);
                if (!String.Equals(resolved, candidate.BlockName, StringComparison.OrdinalIgnoreCase))
                    AddIssue(candidate, ProbeDisposition.Unknown,
                        "Map placement (" + placement.X + "," + placement.Y + ") no longer resolves to this source identity.");
            }
        }

        private static VariantResult ScreenClimateVariant(
            DaggerfallUnity dfUnity, SourceCandidate candidate, ClimateBases climate, ClimateSeason season,
            Dictionary<string, VariantTextureProbe> textureVariantCache,
            Dictionary<int, TextureAlphaAudit> alphaAuditCache,
            SortedDictionary<string, FamilyUsage> sharedFamilies,
            ref int variantTextureResolutions)
        {
            VariantResult result = new VariantResult
            {
                BlockName = candidate.BlockName,
                Climate = climate,
                Season = season,
                Disposition = ProbeDisposition.Supported,
                Reason = String.Empty
            };

            if (candidate.HasIncompatibility)
            {
                result.Disposition = ProbeDisposition.Incompatible;
                result.Reason = FirstReason(candidate);
                return result;
            }
            if (candidate.HasUnknown)
            {
                result.Disposition = ProbeDisposition.Unknown;
                result.Reason = FirstReason(candidate);
                return result;
            }
            if (candidate.StaticSlots.Count == 0)
            {
                result.Disposition = ProbeDisposition.Incompatible;
                result.Reason = "No-static-geometry";
                return result;
            }

            StringBuilder identity = new StringBuilder();
            StringBuilder mapping = new StringBuilder();
            SortedSet<string> effectiveKeys = new SortedSet<string>(StringComparer.Ordinal);
            HashSet<string> familySignatures = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> textureIds = new HashSet<int>();
            bool hasIncompatibility = false;
            bool hasUnknown = false;
            string firstFailure = String.Empty;

            for (int i = 0; i < candidate.StaticSlots.Count; i++)
            {
                SlotProbe slot = candidate.StaticSlots[i];
                int effectiveArchive = ClimateSwaps.ApplyClimate(
                    slot.Archive, slot.Record, climate, season);
                string effectiveKey = FormatTextureKey(effectiveArchive, slot.Record, slot.Frame);
                effectiveKeys.Add(effectiveKey);
                if (mapping.Length > 0)
                    mapping.Append(';');
                mapping.Append(slot.Key).Append("=>").Append(effectiveKey);

                VariantTextureProbe texture = ResolveVariantTexture(
                    dfUnity, effectiveArchive, slot.Record, slot.Frame,
                    textureVariantCache, alphaAuditCache, ref variantTextureResolutions);
                result.Textures.Add(texture);

                if (texture.Disposition == ProbeDisposition.Unknown)
                {
                    hasUnknown = true;
                    if (firstFailure.Length == 0)
                        firstFailure = texture.Key + ":" + texture.Reason;
                    continue;
                }
                if (texture.Disposition == ProbeDisposition.Incompatible)
                {
                    hasIncompatibility = true;
                    if (firstFailure.Length == 0)
                        firstFailure = texture.Key + ":" + texture.Reason;
                    continue;
                }

                int textureId = texture.Texture.GetInstanceID();
                textureIds.Add(textureId);
                familySignatures.Add(texture.FamilySignature);
                identity.Append(slot.Slot.ToString(CultureInfo.InvariantCulture))
                    .Append('=').Append(textureId.ToString(CultureInfo.InvariantCulture)).Append(';');
            }

            result.SourceToEffectiveMap = mapping.ToString();
            result.UniqueTextureObjects = textureIds.Count;
            result.FamilyCount = familySignatures.Count;
            result.TextureIdentitySignature = identity.ToString();

            if (hasIncompatibility)
            {
                result.Disposition = ProbeDisposition.Incompatible;
                result.Reason = firstFailure;
                return result;
            }
            if (hasUnknown || result.Textures.Count != candidate.StaticSlots.Count)
            {
                result.Disposition = ProbeDisposition.Unknown;
                result.Reason = firstFailure.Length == 0 ? "Variant-texture-resolution-incomplete" : firstFailure;
                return result;
            }

            string variantName = climate + "/" + season;
            for (int i = 0; i < result.Textures.Count; i++)
                AddSharedFamily(sharedFamilies, result.Textures[i].Texture,
                    result.Textures[i].FamilySignature, variantName);

            return result;
        }

        private static VariantTextureProbe ResolveVariantTexture(
            DaggerfallUnity dfUnity, int archive, int record, int frame,
            Dictionary<string, VariantTextureProbe> textureVariantCache,
            Dictionary<int, TextureAlphaAudit> alphaAuditCache,
            ref int variantTextureResolutions)
        {
            string key = FormatTextureKey(archive, record, frame);
            if (textureVariantCache.TryGetValue(key, out VariantTextureProbe cachedProbe))
                return cachedProbe;

            VariantTextureProbe probe = new VariantTextureProbe
            {
                Key = key,
                Archive = archive,
                Record = record,
                Frame = frame,
                Disposition = ProbeDisposition.Unknown,
                Reason = String.Empty
            };

            if (variantTextureResolutions >= MaximumVariantTextureResolutions)
            {
                probe.Reason = "Bounded variant texture resolution cap reached.";
                textureVariantCache.Add(key, probe);
                return probe;
            }

            variantTextureResolutions++;
            try
            {
                Material material = dfUnity.MaterialReader.GetMaterial(archive, record, frame);
                if (material == null)
                {
                    probe.Reason = "MaterialReader returned no variant material.";
                    textureVariantCache.Add(key, probe);
                    return probe;
                }

                CachedMaterial cachedMaterial;
                if (!dfUnity.MaterialReader.GetCachedMaterial(archive, record, frame, out cachedMaterial))
                {
                    probe.Reason = "Resolved variant material is absent from MaterialReader cache.";
                    textureVariantCache.Add(key, probe);
                    return probe;
                }
                if (cachedMaterial.isWindow)
                {
                    probe.Disposition = ProbeDisposition.Incompatible;
                    probe.Reason = "A source-static texture resolves to a cached dynamic-window material.";
                    textureVariantCache.Add(key, probe);
                    return probe;
                }

                Texture2D texture = material.HasProperty("_MainTex")
                    ? material.GetTexture("_MainTex") as Texture2D
                    : null;
                string failure;
                bool unknown;
                ProbeDisposition staticDisposition = CheckStaticMaterial(
                    material, texture, alphaAuditCache, out failure, out unknown);
                probe.Material = material;
                probe.Texture = texture;
                probe.FamilySignature = texture == null ? String.Empty : TextureFamilySignature(texture);
                probe.Disposition = staticDisposition;
                probe.Reason = failure;
            }
            catch (Exception exception)
            {
                probe.Disposition = ProbeDisposition.Unknown;
                probe.Reason = exception.GetType().Name + ":" + exception.Message;
            }

            textureVariantCache.Add(key, probe);
            return probe;
        }

        private static ProbeDisposition CheckStaticMaterial(
            Material material, Texture2D texture, Dictionary<int, TextureAlphaAudit> alphaAuditCache,
            out string reason, out bool unknown)
        {
            reason = String.Empty;
            unknown = false;
            if (material == null || material.shader == null)
            {
                reason = "Static variant has no material/shader.";
                unknown = true;
                return ProbeDisposition.Unknown;
            }
            if (material.shader.name != "Daggerfall/Default")
            {
                reason = "Unsupported static shader " + material.shader.name + ".";
                return ProbeDisposition.Incompatible;
            }
            if (material.renderQueue >= (int)RenderQueue.AlphaTest ||
                material.IsKeywordEnabled("_EMISSION") ||
                material.IsKeywordEnabled("_NORMALMAP") ||
                material.IsKeywordEnabled("_PARALLAXMAP") ||
                material.IsKeywordEnabled("_METALLICGLOSSMAP") ||
                material.IsKeywordEnabled("_ALPHATEST_ON") ||
                material.IsKeywordEnabled("_ALPHABLEND_ON") ||
                material.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON"))
            {
                reason = "Static material is transparent, emissive, or uses an unsupported feature keyword/queue.";
                return ProbeDisposition.Incompatible;
            }
            if (!material.HasProperty("_MainTex") || !material.HasProperty("_Color"))
            {
                reason = "Static material lacks _MainTex or _Color.";
                return ProbeDisposition.Incompatible;
            }
            if (material.GetColor("_Color").a < 0.999f)
            {
                reason = "Static material tint is translucent.";
                return ProbeDisposition.Incompatible;
            }
            Vector2 scale = material.GetTextureScale("_MainTex");
            Vector2 offset = material.GetTextureOffset("_MainTex");
            if ((scale - Vector2.one).sqrMagnitude > 0.0000001f ||
                offset.sqrMagnitude > 0.0000001f)
            {
                reason = "Static material UV scale/offset is not identity.";
                return ProbeDisposition.Incompatible;
            }
            if (texture == null)
            {
                reason = "Static material has no Texture2D albedo.";
                unknown = true;
                return ProbeDisposition.Unknown;
            }
            if (texture.format != TextureFormat.RGBA32 || texture.mipmapCount < 2 ||
                texture.filterMode != FilterMode.Point ||
                texture.wrapModeU != TextureWrapMode.Repeat || texture.wrapModeV != TextureWrapMode.Repeat)
            {
                reason = "Static texture is outside the screened RGBA32/mipped/Point/Repeat class.";
                return ProbeDisposition.Incompatible;
            }

            int textureId = texture.GetInstanceID();
            if (!alphaAuditCache.TryGetValue(textureId, out TextureAlphaAudit audit))
            {
                audit = AuditTextureAlpha(texture);
                alphaAuditCache.Add(textureId, audit);
            }
            if (audit.Disposition != ProbeDisposition.Supported)
            {
                reason = audit.Reason;
                unknown = audit.Disposition == ProbeDisposition.Unknown;
                return audit.Disposition;
            }

            return ProbeDisposition.Supported;
        }

        private static TextureAlphaAudit AuditTextureAlpha(Texture2D texture)
        {
            if (texture == null)
                return new TextureAlphaAudit
                {
                    Disposition = ProbeDisposition.Unknown,
                    Reason = "Texture alpha source is missing."
                };

            try
            {
                for (int mip = 0; mip < texture.mipmapCount; mip++)
                {
                    Color32[] pixels = texture.isReadable
                        ? texture.GetPixels32(mip)
                        : ReadTextureMipForAlpha(texture, mip);
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].a != 255)
                            return new TextureAlphaAudit
                            {
                                Disposition = ProbeDisposition.Incompatible,
                                Reason = "Static texture contains non-opaque alpha in mip " + mip + "."
                            };
                    }
                }
            }
            catch (Exception exception)
            {
                return new TextureAlphaAudit
                {
                    Disposition = ProbeDisposition.Unknown,
                    Reason = "Texture alpha verification failed closed: " +
                        exception.GetType().Name + ":" + exception.Message
                };
            }

            return new TextureAlphaAudit { Disposition = ProbeDisposition.Supported, Reason = String.Empty };
        }

        private static Color32[] ReadTextureMipForAlpha(Texture2D source, int mip)
        {
            if (source == null || mip < 0 || mip >= source.mipmapCount)
                throw new ArgumentOutOfRangeException("mip", "Source texture mip is outside the texture mip chain.");
            if (!SystemInfo.copyTextureSupport.ToString().Contains("TextureToRT"))
                throw new NotSupportedException("Texture-to-RenderTexture copy is unavailable on this Editor graphics device.");

            int width = Math.Max(1, source.width >> mip);
            int height = Math.Max(1, source.height >> mip);
            RenderTextureDescriptor descriptor = new RenderTextureDescriptor(width, height);
            descriptor.graphicsFormat = source.graphicsFormat;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;

            RenderTexture previousActive = RenderTexture.active;
            RenderTexture target = null;
            Texture2D readback = null;
            try
            {
                target = new RenderTexture(descriptor);
                if (!target.Create())
                    throw new InvalidOperationException("Temporary alpha readback RenderTexture could not be created.");

                readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
                // Copy element 0 and the exact source mip; this bypasses filtering and mip bias.
                Graphics.CopyTexture(source, 0, mip, target, 0, 0);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                readback.Apply(false, false);

                Color32[] pixels = readback.GetPixels32();
                if (pixels.Length != width * height)
                    throw new InvalidOperationException("Alpha readback returned an unexpected texel count.");
                return pixels;
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (readback != null)
                    UnityEngine.Object.DestroyImmediate(readback);
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }

        private static void AddSharedFamily(
            SortedDictionary<string, FamilyUsage> families, Texture2D texture,
            string signature, string variantName)
        {
            if (texture == null || String.IsNullOrEmpty(signature))
                return;
            if (!families.TryGetValue(signature, out FamilyUsage family))
            {
                family = new FamilyUsage
                {
                    Signature = signature,
                    Width = texture.width,
                    Height = texture.height,
                    MipCount = texture.mipmapCount,
                    Format = texture.format,
                    BytesPerLayer = MipChainBytes(texture.width, texture.height, texture.mipmapCount, 4)
                };
                families.Add(signature, family);
            }

            family.TextureIds.Add(texture.GetInstanceID());
            family.Variants.Add(variantName);
        }

        private static string TextureFamilySignature(Texture2D texture)
        {
            return texture.width.ToString(CultureInfo.InvariantCulture) + "x" +
                texture.height.ToString(CultureInfo.InvariantCulture) + "|" +
                texture.format + "|mips=" + texture.mipmapCount.ToString(CultureInfo.InvariantCulture) +
                "|filter=" + texture.filterMode + "|wrap=" + texture.wrapModeU + "/" + texture.wrapModeV +
                "|aniso=" + texture.anisoLevel.ToString(CultureInfo.InvariantCulture) +
                "|mipBias=" + texture.mipMapBias.ToString("R", CultureInfo.InvariantCulture);
        }

        private static long MipChainBytes(int width, int height, int mipCount, int bytesPerPixel)
        {
            long bytes = 0;
            int w = width;
            int h = height;
            for (int mip = 0; mip < mipCount; mip++)
            {
                bytes += (long)Math.Max(1, w) * Math.Max(1, h) * bytesPerPixel;
                w = Math.Max(1, w >> 1);
                h = Math.Max(1, h >> 1);
            }
            return bytes;
        }

        private static void WriteCandidateTable(string path, IEnumerable<SourceCandidate> candidates)
        {
            StringBuilder output = new StringBuilder(16384);
            output.AppendLine("blockName\tplacements\tgridCells\tbsaRecord\tbsaPosition\tsourceSlots\tstaticSlots\twindowSlots\tvertices\ttriangles\tstaticTriangles\twindowTriangles\tbaseStructure\tTemperateWinter\teligibleHybridSlotsPerPlacement\tprojectedCitySlotSavings\treasons");
            foreach (SourceCandidate candidate in candidates)
            {
                int projectedSlots = candidate.SourceSlots;
                int citySavings = 0;
                string structure = StructureDisposition(candidate);
                if (structure == "COMPATIBLE" &&
                    candidate.TemperateWinterDisposition == ProbeDisposition.Supported &&
                    candidate.StaticSlots.Count > 0)
                {
                    projectedSlots = 1 + candidate.WindowSlots.Count;
                    citySavings = Math.Max(0, candidate.SourceSlots - projectedSlots) * candidate.Placements.Count;
                }

                output.Append(EscapeTsv(candidate.BlockName)).Append('\t')
                    .Append(candidate.Placements.Count.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(EscapeTsv(PlacementList(candidate))).Append('\t')
                    .Append(candidate.ArchiveRecord.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.ArchivePosition.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.SourceSlots.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.StaticSlots.Count.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.WindowSlots.Count.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.SourceVertices.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.SourceTriangles.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.StaticTriangles.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(candidate.WindowTriangles.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(structure).Append('\t')
                    .Append(candidate.TemperateWinterDisposition.ToString().ToUpperInvariant()).Append('\t')
                    .Append(projectedSlots.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(citySavings.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(EscapeTsv(CandidateReasonDetails(candidate))).AppendLine();
            }
            File.WriteAllText(path, output.ToString(), new UTF8Encoding(false));
        }

        private static void WriteVariantTable(string path, List<VariantResult> variants)
        {
            StringBuilder output = new StringBuilder(32768);
            output.AppendLine("blockName\tclimate\tseason\tdisposition\tsameTextureIdentityAsTemperateWinter\tuniqueTextureObjects\tfamilyCount\tsourceToEffectiveArchiveRecordFrame\treason");
            for (int i = 0; i < variants.Count; i++)
            {
                VariantResult variant = variants[i];
                output.Append(EscapeTsv(variant.BlockName)).Append('\t')
                    .Append(variant.Climate).Append('\t').Append(variant.Season).Append('\t')
                    .Append(variant.Disposition.ToString().ToUpperInvariant()).Append('\t')
                    .Append(variant.SameAsTemperateWinter ? "true" : "false").Append('\t')
                    .Append(variant.UniqueTextureObjects.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(variant.FamilyCount.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(EscapeTsv(variant.SourceToEffectiveMap)).Append('\t')
                    .Append(EscapeTsv(variant.Reason)).AppendLine();
            }
            File.WriteAllText(path, output.ToString(), new UTF8Encoding(false));
        }

        private static void WriteFamilyTable(string path, SortedDictionary<string, FamilyUsage> families)
        {
            StringBuilder output = new StringBuilder(8192);
            output.AppendLine("signature\twidth\theight\tformat\tmips\tuniqueTextureObjects\tbytesPerLayer\testimatedSharedArrayBytes\tvariants");
            foreach (FamilyUsage family in families.Values)
            {
                long bytes = family.BytesPerLayer * family.TextureIds.Count;
                output.Append(EscapeTsv(family.Signature)).Append('\t')
                    .Append(family.Width.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(family.Height.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(family.Format).Append('\t')
                    .Append(family.MipCount.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(family.TextureIds.Count.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(family.BytesPerLayer.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(bytes.ToString(CultureInfo.InvariantCulture)).Append('\t')
                    .Append(EscapeTsv(String.Join(",", family.Variants))).AppendLine();
            }
            File.WriteAllText(path, output.ToString(), new UTF8Encoding(false));
        }

        private static void WriteSummary(
            string path, DFLocation location, int placementCount,
            IEnumerable<SourceCandidate> candidates, List<VariantResult> variants,
            SortedDictionary<string, FamilyUsage> families, List<string> placementErrors,
            int variantTextureResolutions, int variantTextureCacheCount)
        {
            int identityCount = 0;
            int sourceSlots = 0;
            int sourceTriangles = 0;
            int supportedIdentities = 0;
            int incompatibleIdentities = 0;
            int unknownIdentities = 0;
            int weightedTemperateWinterSavings = 0;
            foreach (SourceCandidate candidate in candidates)
            {
                identityCount++;
                sourceSlots += candidate.SourceSlots * candidate.Placements.Count;
                sourceTriangles += candidate.SourceTriangles * candidate.Placements.Count;
                string structure = StructureDisposition(candidate);
                if (structure == "COMPATIBLE" && candidate.TemperateWinterDisposition == ProbeDisposition.Supported)
                    supportedIdentities++;
                else if (structure == "UNKNOWN" || candidate.TemperateWinterDisposition == ProbeDisposition.Unknown)
                    unknownIdentities++;
                else
                    incompatibleIdentities++;
                if (structure == "COMPATIBLE" &&
                    candidate.TemperateWinterDisposition == ProbeDisposition.Supported &&
                    candidate.StaticSlots.Count > 0)
                    weightedTemperateWinterSavings += Math.Max(0,
                        candidate.SourceSlots - 1 - candidate.WindowSlots.Count) * candidate.Placements.Count;
            }

            int supportedCells = 0;
            int incompatibleCells = 0;
            int unknownCells = 0;
            SortedDictionary<string, int[]> matrixCounts =
                new SortedDictionary<string, int[]>(StringComparer.Ordinal);
            for (int i = 0; i < variants.Count; i++)
            {
                VariantResult variant = variants[i];
                string key = variant.Climate + "/" + variant.Season;
                if (!matrixCounts.TryGetValue(key, out int[] counts))
                {
                    counts = new int[3];
                    matrixCounts.Add(key, counts);
                }
                if (variant.Disposition == ProbeDisposition.Supported)
                {
                    supportedCells++;
                    counts[0]++;
                }
                else if (variant.Disposition == ProbeDisposition.Incompatible)
                {
                    incompatibleCells++;
                    counts[1]++;
                }
                else
                {
                    unknownCells++;
                    counts[2]++;
                }
            }

            long estimatedSharedArrayBytes = 0;
            foreach (FamilyUsage family in families.Values)
                estimatedSharedArrayBytes += family.BytesPerLayer * family.TextureIds.Count;

            StringBuilder output = new StringBuilder(8192);
            output.AppendLine("UNIVERSAL_RMB_HYBRID_CITY_SCREEN; mode=Editor-only PreviewScene; playMode=false; assetsCooked=false; productionHooks=none; saveWorldTimeWrites=none");
            output.AppendLine("CITY; map=" + location.MapTableData.MapId + "; climate=" +
                ClimateSwaps.FromAPIClimateBase(location.Climate.ClimateType) + "; grid=" +
                location.Exterior.ExteriorData.Width + "x" + location.Exterior.ExteriorData.Height +
                "; placements=" + placementCount + "; uniqueIdentities=" + identityCount);
            output.AppendLine("SOURCE_STRUCTURE; weightedStockSlots=" + sourceSlots + "; weightedTriangles=" + sourceTriangles +
                "; sourceIdentitiesCompatible=" + supportedIdentities + "; sourceIdentitiesIncompatible=" +
                incompatibleIdentities + "; sourceIdentitiesUnknown=" + unknownIdentities +
                "; materialClassSlotSavingsCeiling_TemperateWinter=" + weightedTemperateWinterSavings +
                "; savingsAreStructuralNotDrawCalls=true");
            output.AppendLine("CLIMATE_MATRIX; cells=" + variants.Count + "; compatible=" + supportedCells +
                "; incompatible=" + incompatibleCells + "; unknown=" + unknownCells +
                "; climates=" + String.Join(",", ClimateBasesToProbe) +
                "; seasons=" + String.Join(",", SeasonsToProbe));
            foreach (KeyValuePair<string, int[]> item in matrixCounts)
                output.AppendLine("CLIMATE_COVERAGE; condition=" + item.Key + "; supported=" + item.Value[0] +
                    "; incompatible=" + item.Value[1] + "; unknown=" + item.Value[2]);
            output.AppendLine("SHARED_TEXTURE_ARRAY_ESTIMATE; compatibleFamilies=" + families.Count +
                "; uniqueTextureObjects=" + CountUniqueTextureObjects(families) +
                "; RGBA32ArrayPayloadBytes=" + estimatedSharedArrayBytes +
                "; approximateCpuReadableCopyBytes=" + estimatedSharedArrayBytes +
                "; excludesUnityObjectAndDriverOverhead=true");
            output.AppendLine("VARIANT_TEXTURE_RESOLUTION; reads=" + variantTextureResolutions +
                "; cachedKeys=" + variantTextureCacheCount + "; cap=" + MaximumVariantTextureResolutions);
            output.AppendLine("PLACEMENT_ERRORS; count=" + placementErrors.Count);
            for (int i = 0; i < placementErrors.Count; i++)
                output.AppendLine("PLACEMENT_ERROR; " + placementErrors[i]);
            output.AppendLine("FALLBACK; any incompatible, unknown, unsupported climate, or unqualified texture keeps stock presentation; no hybrid asset is emitted by this screen.");
            File.WriteAllText(path, output.ToString(), new UTF8Encoding(false));
        }

        private static int CountUniqueTextureObjects(SortedDictionary<string, FamilyUsage> families)
        {
            HashSet<int> ids = new HashSet<int>();
            foreach (FamilyUsage family in families.Values)
                ids.UnionWith(family.TextureIds);
            return ids.Count;
        }

        private static string StructureDisposition(SourceCandidate candidate)
        {
            if (candidate.HasIncompatibility)
                return "INCOMPATIBLE";
            if (candidate.HasUnknown || candidate.SourceSlots == 0)
                return "UNKNOWN";
            return "COMPATIBLE";
        }

        private static void AddIssue(SourceCandidate candidate, ProbeDisposition disposition, string reason)
        {
            if (candidate == null)
                return;
            if (disposition == ProbeDisposition.Incompatible)
                candidate.HasIncompatibility = true;
            else if (disposition == ProbeDisposition.Unknown)
                candidate.HasUnknown = true;
            if (!String.IsNullOrEmpty(reason) && candidate.Reasons.Count < 16 &&
                !candidate.Reasons.Contains(reason))
                candidate.Reasons.Add(reason);
        }

        private static string FirstReason(SourceCandidate candidate)
        {
            return candidate == null || candidate.Reasons.Count == 0
                ? String.Empty
                : String.Join(" | ", candidate.Reasons);
        }

        private static string CandidateReasonDetails(SourceCandidate candidate)
        {
            string structureReasons = FirstReason(candidate);
            if (String.IsNullOrEmpty(candidate.TemperateWinterReason))
                return structureReasons;
            if (String.IsNullOrEmpty(structureReasons))
                return candidate.TemperateWinterReason;
            return structureReasons + " | Temperate/Winter: " + candidate.TemperateWinterReason;
        }

        private static MeshFilter FindCombinedModels(Transform root)
        {
            if (root == null)
                return null;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter result = null;
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] == null || !String.Equals(filters[i].name, "CombinedModels", StringComparison.Ordinal))
                    continue;
                if (result != null)
                    return null;
                result = filters[i];
            }
            return result;
        }

        private static string FormatTextureKey(int archive, int record, int frame)
        {
            return archive.ToString("D3", CultureInfo.InvariantCulture) + ":" +
                record.ToString(CultureInfo.InvariantCulture) + ":" +
                frame.ToString(CultureInfo.InvariantCulture);
        }

        private static string PlacementList(SourceCandidate candidate)
        {
            StringBuilder output = new StringBuilder();
            for (int i = 0; i < candidate.Placements.Count; i++)
            {
                if (i > 0)
                    output.Append(';');
                output.Append('(').Append(candidate.Placements[i].X.ToString(CultureInfo.InvariantCulture))
                    .Append(',').Append(candidate.Placements[i].Y.ToString(CultureInfo.InvariantCulture)).Append(')');
            }
            return output.ToString();
        }

        private static string EscapeTsv(string value)
        {
            return String.IsNullOrEmpty(value)
                ? String.Empty
                : value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }
}
#endif
