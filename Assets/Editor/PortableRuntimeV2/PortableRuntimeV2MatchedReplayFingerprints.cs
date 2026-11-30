#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using UnityEditor;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Editor
{
    internal static partial class PortableRuntimeV2MatchedReplayQualification
    {
        private const int MaximumReplayMeshVertices = 250000;
        private const int MaximumReplayTexturePixels = 4000000;
        private const int MaximumTargetRendererObservations = 8192;

        internal sealed class TargetRendererFingerprintObservation
        {
            public int RuntimeTargetInstanceId;
            public string StableSourceIdentity;
            public string StableRendererIdentity;
            public string RendererType;
            public bool HybridActive;
            public bool ReleasePending;
            public bool ActiveInHierarchy;
            public bool Enabled;
            public bool Visible;
            public bool ForceRenderingOff;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 LossyScale;
            public string MeshFingerprint;
            public string MaterialFingerprint;
        }

        /// <summary>
        /// Hashes target renderer observations without Unity instance IDs.
        /// The source block/climate/season identity, renderer hierarchy key,
        /// exact mesh/material content, mode and visible transform state are
        /// required so a record can be compared across separate Play sessions.
        /// </summary>
        internal static bool TryBuildStableTargetRendererFingerprint(
            IList<TargetRendererFingerprintObservation> observations,
            int expectedTargetCount,
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            if (observations == null || observations.Count == 0 ||
                observations.Count > MaximumTargetRendererObservations ||
                expectedTargetCount <= 0)
            {
                error = "stable target renderer observations are missing or exceed the bound";
                return false;
            }

            SortedDictionary<string, string> renderers =
                new SortedDictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> targetModes =
                new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < observations.Count; i++)
            {
                TargetRendererFingerprintObservation observation = observations[i];
                if (observation == null ||
                    string.IsNullOrEmpty(observation.StableSourceIdentity) ||
                    string.IsNullOrEmpty(observation.StableRendererIdentity) ||
                    !string.Equals(observation.RendererType, "MeshRenderer", StringComparison.Ordinal) ||
                    string.IsNullOrEmpty(observation.MeshFingerprint) ||
                    string.IsNullOrEmpty(observation.MaterialFingerprint))
                {
                    error = "stable target renderer observation lacks source/content identity or exact MeshRenderer data";
                    return false;
                }

                string mode = (observation.HybridActive ? "hybrid" : "stock") +
                    "/releasePending=" + (observation.ReleasePending ? "1" : "0");
                string previousMode;
                if (targetModes.TryGetValue(observation.StableSourceIdentity, out previousMode) &&
                    !string.Equals(previousMode, mode, StringComparison.Ordinal))
                {
                    error = "one source target has conflicting Hybrid ownership observations";
                    return false;
                }
                targetModes[observation.StableSourceIdentity] = mode;

                string key = observation.StableSourceIdentity + "/" +
                    observation.StableRendererIdentity;
                if (renderers.ContainsKey(key))
                {
                    error = "duplicate stable target renderer identity";
                    return false;
                }

                StringBuilder row = new StringBuilder(512);
                row.Append("mode=").Append(mode)
                    .Append("|type=").Append(observation.RendererType)
                    .Append("|active=").Append(observation.ActiveInHierarchy ? '1' : '0')
                    .Append("|enabled=").Append(observation.Enabled ? '1' : '0')
                    .Append("|visible=").Append(observation.Visible ? '1' : '0')
                    .Append("|forceOff=").Append(observation.ForceRenderingOff ? '1' : '0')
                    .Append("|position=").Append(FormatVector3(observation.Position))
                    .Append("|rotation=").Append(FormatQuaternion(observation.Rotation))
                    .Append("|scale=").Append(FormatVector3(observation.LossyScale))
                    .Append("|mesh=").Append(observation.MeshFingerprint)
                    .Append("|materials=").Append(observation.MaterialFingerprint);
                renderers.Add(key, row.ToString());
            }

            if (targetModes.Count != expectedTargetCount)
            {
                error = "stable target renderer source count differs from the required target count";
                return false;
            }

            StringBuilder canonical = new StringBuilder(renderers.Count * 640);
            canonical.Append("stable-target-content-v1|targets=")
                .Append(targetModes.Count.ToString(CultureInfo.InvariantCulture))
                .Append("|renderers=")
                .Append(renderers.Count.ToString(CultureInfo.InvariantCulture)).AppendLine();
            foreach (KeyValuePair<string, string> renderer in renderers)
            {
                canonical.Append(renderer.Key.Length.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(renderer.Key)
                    .Append('|').Append(renderer.Value.Length.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(renderer.Value).AppendLine();
            }

            fingerprint = HashText(canonical.ToString());
            return true;
        }

        internal static bool TryCaptureStableTargetRendererFingerprint(
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            PortableRuntimeV2UniversalRmbRuntimeTarget[] targets =
                UnityEngine.Object.FindObjectsOfType<PortableRuntimeV2UniversalRmbRuntimeTarget>();
            if (targets.Length != PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount)
            {
                error = "stable target fingerprint requires exactly " +
                    PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount +
                    " active runtime targets; observed " + targets.Length;
                return false;
            }

            List<TargetRendererFingerprintObservation> observations =
                new List<TargetRendererFingerprintObservation>();
            for (int i = 0; i < targets.Length; i++)
            {
                PortableRuntimeV2UniversalRmbRuntimeTarget target = targets[i];
                if (target == null)
                {
                    error = "runtime target is missing";
                    return false;
                }

                string sourceIdentity;
                if (!target.TryGetEditorMatchedReplaySourceIdentity(out sourceIdentity, out error))
                    return false;

                string stableTargetIdentity = sourceIdentity + "|owner=" +
                    BuildStableComponentIdentity(target);
                if (stableTargetIdentity.EndsWith("|owner=", StringComparison.Ordinal))
                {
                    error = "runtime target stable hierarchy identity could not be built";
                    return false;
                }

                Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
                if (renderers == null || renderers.Length == 0)
                {
                    error = "runtime target has no renderer observations";
                    return false;
                }

                for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    Renderer renderer = renderers[rendererIndex];
                    if (!(renderer is MeshRenderer))
                    {
                        error = "runtime target renderer type is outside the stable fingerprint contract: " +
                            (renderer == null ? "null" : renderer.GetType().FullName);
                        return false;
                    }

                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null)
                    {
                        error = "runtime target MeshRenderer has no shared MeshFilter mesh";
                        return false;
                    }

                    string meshFingerprint;
                    if (!TryBuildExactMeshFingerprint(filter.sharedMesh, out meshFingerprint, out error))
                        return false;

                    string materialFingerprint;
                    if (!TryBuildExactMaterialFingerprint(
                            renderer.sharedMaterials,
                            out materialFingerprint,
                            out error))
                        return false;

                    string rendererIdentity = BuildStableComponentIdentity(renderer);
                    if (string.IsNullOrEmpty(rendererIdentity))
                    {
                        error = "runtime target renderer stable hierarchy identity could not be built";
                        return false;
                    }

                    observations.Add(new TargetRendererFingerprintObservation
                    {
                        RuntimeTargetInstanceId = target.GetInstanceID(),
                        StableSourceIdentity = stableTargetIdentity,
                        StableRendererIdentity = rendererIdentity,
                        RendererType = renderer.GetType().Name,
                        HybridActive = target.IsHybridActive,
                        ReleasePending = target.IsHybridReleasePending,
                        ActiveInHierarchy = renderer.gameObject.activeInHierarchy,
                        Enabled = renderer.enabled,
                        Visible = renderer.isVisible,
                        ForceRenderingOff = renderer.forceRenderingOff,
                        Position = renderer.transform.position,
                        Rotation = renderer.transform.rotation,
                        LossyScale = renderer.transform.lossyScale,
                        MeshFingerprint = meshFingerprint,
                        MaterialFingerprint = materialFingerprint,
                    });
                }
            }

            return TryBuildStableTargetRendererFingerprint(
                observations,
                PortableRuntimeV2UniversalRmbAbaCaptureController.RequiredTargetCount,
                out fingerprint,
                out error);
        }

        /// <summary>
        /// Builds stable, content-backed fingerprints from a boundary snapshot.
        /// Unity instance IDs are intentionally excluded because they change
        /// across separate Play sessions. Unsupported dynamic renderer types,
        /// unreadable runtime resources, duplicate hierarchy identities, and
        /// truncated observations fail closed.
        /// </summary>
        internal static bool TryBuildDynamicRendererFingerprints(
            PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererSnapshot snapshot,
            out string actorFingerprint,
            out string rendererFingerprint,
            out string error)
        {
            actorFingerprint = null;
            rendererFingerprint = null;
            error = null;
            if (snapshot == null || snapshot.Observations == null ||
                snapshot.OmittedCount != 0 ||
                snapshot.TotalCount != snapshot.Observations.Count)
            {
                error = "dynamic renderer snapshot is missing or truncated";
                return false;
            }

            try
            {
                SortedDictionary<string, string> actors =
                    new SortedDictionary<string, string>(StringComparer.Ordinal);
                SortedDictionary<string, string> renderers =
                    new SortedDictionary<string, string>(StringComparer.Ordinal);

                if (!TryAddActorIdentities(UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>(), actors, out error) ||
                    !TryAddActorIdentities(UnityEngine.Object.FindObjectsOfType<EnemyMotor>(), actors, out error) ||
                    !TryAddActorIdentities(UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>(), actors, out error))
                    return false;

                SortedSet<string> rendererOwners = new SortedSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < snapshot.Observations.Count; i++)
                {
                    PortableRuntimeV2UniversalRmbAbaCaptureController.DynamicRendererObservation observation =
                        snapshot.Observations[i];
                    Component owner = observation.OwnerComponent;
                    Renderer renderer = observation.RendererComponent;
                    if (owner == null || renderer == null ||
                        !observation.HasTransformPositionSnapshot ||
                        !observation.HasTransformPoseSnapshot)
                    {
                        error = "dynamic renderer observation has no live component identity or complete pose";
                        return false;
                    }

                    if (!(renderer is MeshRenderer))
                    {
                        error = "dynamic renderer type is outside the exact replay fingerprint contract: " +
                            renderer.GetType().FullName;
                        return false;
                    }

                    string ownerKey = BuildStableComponentIdentity(owner);
                    
                    rendererOwners.Add(ownerKey);
                    string rendererKey = BuildStableComponentIdentity(renderer);
                    if (string.IsNullOrEmpty(ownerKey) || string.IsNullOrEmpty(rendererKey))
                    {
                        error = "stable hierarchy/component identity could not be constructed";
                        return false;
                    }

                    string ownerState = observation.OwnerType;
                    string previousOwnerState;
                    if (actors.TryGetValue(ownerKey, out previousOwnerState) &&
                        !string.Equals(previousOwnerState, ownerState, StringComparison.Ordinal))
                    {
                        error = "one stable actor identity has conflicting captured poses";
                        return false;
                    }
                    if (!actors.ContainsKey(ownerKey))
                        actors.Add(ownerKey, ownerState);

                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    if (filter == null || filter.sharedMesh == null)
                    {
                        error = "dynamic MeshRenderer has no shared mesh";
                        return false;
                    }

                    string meshFingerprint;
                    if (!TryBuildExactMeshFingerprint(
                            filter.sharedMesh,
                            out meshFingerprint,
                            out error))
                        return false;

                    string materialFingerprint;
                    if (!TryBuildExactMaterialFingerprint(
                            renderer.sharedMaterials,
                            out materialFingerprint,
                            out error))
                        return false;

                    string rendererState = ownerKey + "|" +
                        renderer.GetType().FullName + "|" +
                        renderer.gameObject.name + "|" +
                        (observation.Active ? "active" : "inactive") + "|" +
                        (observation.Enabled ? "enabled" : "disabled") + "|" +
                        (observation.Visible ? "visible" : "not-visible") + "|" +
                        (observation.ForceRenderingOff ? "forced-off" : "render-allowed") + "|" +
                        FormatVector3(observation.RendererPosition) + "|" +
                        FormatQuaternion(observation.RendererRotation) + "|" +
                        FormatVector3(observation.RendererLossyScale) + "|" +
                        meshFingerprint + "|" + materialFingerprint;

                    if (renderers.ContainsKey(rendererKey))
                    {
                        error = "duplicate stable renderer component identity: " + rendererKey;
                        return false;
                    }
                    renderers.Add(rendererKey, rendererState);
                }

                foreach (string actorKey in actors.Keys)
                {
                    if (!rendererOwners.Contains(actorKey))
                    {
                        error = "active actor has no renderer observation for exact replay state";
                        return false;
                    }
                }

                if (actors.Count == 0 || renderers.Count == 0)
                {
                    error = "dynamic actor/renderer set is empty";
                    return false;
                }

                actorFingerprint = HashCanonicalMap(actors);
                rendererFingerprint = HashCanonicalMap(renderers);
                return true;
            }
            catch (Exception exception)
            {
                error = "exact dynamic fingerprint failed: " +
                    exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static string BuildStableComponentIdentity(Component component)
        {
            if (component == null)
                return string.Empty;

            List<string> hierarchy = new List<string>();
            Transform transform = component.transform;
            while (transform != null)
            {
                string name = transform.name ?? string.Empty;
                hierarchy.Add(name.Length.ToString(CultureInfo.InvariantCulture) +
                    ":" + name + "#" +
                    transform.GetSiblingIndex().ToString(CultureInfo.InvariantCulture));
                transform = transform.parent;
            }
            hierarchy.Reverse();

            Component[] sameType = component.GetComponents(component.GetType());
            int ordinal = Array.IndexOf(sameType, component);
            if (ordinal < 0)
                return string.Empty;

            return string.Join("/", hierarchy.ToArray()) + "|" +
                component.GetType().FullName + "#" +
                ordinal.ToString(CultureInfo.InvariantCulture);
        }

        private static bool TryBuildExactMeshFingerprint(
            Mesh mesh,
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            if (mesh == null)
            {
                error = "mesh is missing";
                return false;
            }

            if (mesh.vertexCount > MaximumReplayMeshVertices)
            {
                error = "dynamic mesh exceeds the bounded exact-fingerprint vertex cap";
                return false;
            }

            StringBuilder value = new StringBuilder(Math.Max(256, mesh.vertexCount * 96));
            string assetPath = AssetDatabase.GetAssetPath(mesh);
            value.Append("mesh=").Append(mesh.name)
                .Append("|asset=").Append(assetPath)
                .Append("|vertices=").Append(mesh.vertexCount.ToString(CultureInfo.InvariantCulture))
                .Append("|submeshes=").Append(mesh.subMeshCount.ToString(CultureInfo.InvariantCulture))
                .Append("|bounds=").Append(FormatVector3(mesh.bounds.center))
                .Append('/').Append(FormatVector3(mesh.bounds.extents));

            if (!mesh.isReadable)
            {
                if (string.IsNullOrEmpty(assetPath))
                {
                    error = "runtime mesh is unreadable and has no stable source asset path";
                    return false;
                }

                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    value.Append("|submesh=").Append(submesh.ToString(CultureInfo.InvariantCulture))
                        .Append(':').Append(mesh.GetTopology(submesh).ToString())
                        .Append(':').Append(mesh.GetIndexCount(submesh).ToString(CultureInfo.InvariantCulture));
                }
                fingerprint = HashText(value.ToString());
                return true;
            }

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Color[] colors = mesh.colors;
            value.Append("|v=");
            for (int i = 0; i < vertices.Length; i++)
                value.Append(FormatVector3(vertices[i])).Append(';');
            value.Append("|n=");
            for (int i = 0; i < normals.Length; i++)
                value.Append(FormatVector3(normals[i])).Append(';');
            value.Append("|t=");
            for (int i = 0; i < tangents.Length; i++)
                value.Append(FormatVector4(tangents[i])).Append(';');
            value.Append("|c=");
            for (int i = 0; i < colors.Length; i++)
                value.Append(FormatColor(colors[i])).Append(';');

            for (int channel = 0; channel < 8; channel++)
            {
                List<Vector4> uvs = new List<Vector4>();
                mesh.GetUVs(channel, uvs);
                value.Append("|uv").Append(channel.ToString(CultureInfo.InvariantCulture)).Append('=');
                for (int i = 0; i < uvs.Count; i++)
                    value.Append(FormatVector4(uvs[i])).Append(';');
            }

            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                int[] indices = mesh.GetIndices(submesh, true);
                value.Append("|submesh=").Append(submesh.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(mesh.GetTopology(submesh).ToString()).Append(':');
                for (int i = 0; i < indices.Length; i++)
                    value.Append(indices[i].ToString(CultureInfo.InvariantCulture)).Append(',');
            }

            fingerprint = HashText(value.ToString());
            return true;
        }

        private static bool TryBuildExactMaterialFingerprint(
            Material[] materials,
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            StringBuilder value = new StringBuilder(512);
            value.Append("materialCount=")
                .Append(materials == null ? 0 : materials.Length)
                .Append('|');

            if (materials != null)
            {
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    Material material = materials[materialIndex];
                    if (material == null)
                    {
                        value.Append("null-material|");
                        continue;
                    }

                    Shader shader = material.shader;
                    if (shader == null)
                    {
                        error = "dynamic material has no shader";
                        return false;
                    }

                    value.Append("material=").Append(material.name)
                        .Append("|shader=").Append(shader.name)
                        .Append("|shaderAsset=").Append(AssetDatabase.GetAssetPath(shader))
                        .Append("|queue=").Append(material.renderQueue.ToString(CultureInfo.InvariantCulture))
                        .Append("|instancing=").Append(material.enableInstancing ? "1" : "0")
                        .Append("|doubleSidedGI=").Append(material.doubleSidedGI ? "1" : "0")
                        .Append("|giFlags=").Append(material.globalIlluminationFlags.ToString())
                        .Append("|crc=").Append(material.ComputeCRC().ToString(CultureInfo.InvariantCulture));

                    string[] keywords = material.shaderKeywords;
                    Array.Sort(keywords, StringComparer.Ordinal);
                    value.Append("|keywords=");
                    for (int i = 0; i < keywords.Length; i++)
                        value.Append(keywords[i]).Append(',');

                    List<int> propertyIndices = new List<int>();
                    int propertyCount = ShaderUtil.GetPropertyCount(shader);
                    for (int i = 0; i < propertyCount; i++)
                        propertyIndices.Add(i);
                    propertyIndices.Sort(delegate(int left, int right)
                    {
                        return string.Compare(
                            ShaderUtil.GetPropertyName(shader, left),
                            ShaderUtil.GetPropertyName(shader, right),
                            StringComparison.Ordinal);
                    });

                    for (int propertyListIndex = 0; propertyListIndex < propertyIndices.Count; propertyListIndex++)
                    {
                        int propertyIndex = propertyIndices[propertyListIndex];
                        string propertyName = ShaderUtil.GetPropertyName(shader, propertyIndex);
                        string propertyType = ShaderUtil.GetPropertyType(shader, propertyIndex).ToString();
                        value.Append("|p=").Append(propertyName).Append(':').Append(propertyType).Append('=');
                        if (propertyType == "Color")
                            value.Append(FormatColor(material.GetColor(propertyName)));
                        else if (propertyType == "Vector")
                            value.Append(FormatVector4(material.GetVector(propertyName)));
                        else if (propertyType == "Float" || propertyType == "Range")
                            value.Append(FormatFloat(material.GetFloat(propertyName)));
                        else if (propertyType == "Int")
                            value.Append(material.GetInt(propertyName).ToString(CultureInfo.InvariantCulture));
                        else if (propertyType == "TexEnv")
                        {
                            Texture texture = material.GetTexture(propertyName);
                            string textureFingerprint;
                            if (!TryBuildExactTextureFingerprint(
                                    texture,
                                    out textureFingerprint,
                                    out error))
                                return false;
                            value.Append(textureFingerprint)
                                .Append("|scale=").Append(FormatVector2(material.GetTextureScale(propertyName)))
                                .Append("|offset=").Append(FormatVector2(material.GetTextureOffset(propertyName)));
                        }
                        else
                        {
                            error = "shader property type is unsupported for exact replay fingerprinting: " +
                                propertyType;
                            return false;
                        }
                    }
                }
            }

            fingerprint = HashText(value.ToString());
            return true;
        }

        private static bool TryBuildExactTextureFingerprint(
            Texture texture,
            out string fingerprint,
            out string error)
        {
            fingerprint = null;
            error = null;
            if (texture == null)
            {
                fingerprint = "null-texture";
                return true;
            }

            string assetPath = AssetDatabase.GetAssetPath(texture);
            StringBuilder value = new StringBuilder(128);
            value.Append(texture.GetType().FullName)
                .Append('|').Append(texture.name)
                .Append('|').Append(texture.width.ToString(CultureInfo.InvariantCulture))
                .Append('x').Append(texture.height.ToString(CultureInfo.InvariantCulture))
                .Append("|asset=").Append(assetPath);

            Texture2D texture2D = texture as Texture2D;
            if (texture2D != null && texture2D.isReadable)
            {
                long pixelCount = (long)texture2D.width * texture2D.height;
                if (pixelCount > MaximumReplayTexturePixels)
                {
                    error = "dynamic texture exceeds the bounded exact-fingerprint pixel cap";
                    return false;
                }

                Color32[] pixels = texture2D.GetPixels32();
                StringBuilder pixelBytes = new StringBuilder(pixels.Length * 8);
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixelBytes.Append(pixels[i].r.ToString("X2", CultureInfo.InvariantCulture))
                        .Append(pixels[i].g.ToString("X2", CultureInfo.InvariantCulture))
                        .Append(pixels[i].b.ToString("X2", CultureInfo.InvariantCulture))
                        .Append(pixels[i].a.ToString("X2", CultureInfo.InvariantCulture));
                }
                value.Append("|format=").Append(texture2D.format.ToString())
                    .Append("|pixels=").Append(HashText(pixelBytes.ToString()));
            }
            else if (string.IsNullOrEmpty(assetPath))
            {
                error = "runtime texture is unreadable and has no stable source asset path";
                return false;
            }
            else if (texture2D != null)
            {
                value.Append("|format=").Append(texture2D.format.ToString());
            }

            fingerprint = HashText(value.ToString());
            return true;
        }

        private static string HashCanonicalMap(SortedDictionary<string, string> values)
        {
            StringBuilder canonical = new StringBuilder(values.Count * 128);
            foreach (KeyValuePair<string, string> pair in values)
            {
                canonical.Append(pair.Key.Length.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(pair.Key)
                    .Append('=')
                    .Append(pair.Value.Length.ToString(CultureInfo.InvariantCulture))
                    .Append(':').Append(pair.Value).AppendLine();
            }
            return HashText(canonical.ToString());
        }

        private static string HashText(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                StringBuilder hex = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        private static string FormatFloat(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string FormatVector2(Vector2 value)
        {
            return FormatFloat(value.x) + "," + FormatFloat(value.y);
        }

        private static string FormatVector3(Vector3 value)
        {
            return FormatFloat(value.x) + "," + FormatFloat(value.y) + "," + FormatFloat(value.z);
        }

        private static string FormatVector4(Vector4 value)
        {
            return FormatFloat(value.x) + "," + FormatFloat(value.y) + "," +
                FormatFloat(value.z) + "," + FormatFloat(value.w);
        }

        private static string FormatQuaternion(Quaternion value)
        {
            return FormatFloat(value.x) + "," + FormatFloat(value.y) + "," +
                FormatFloat(value.z) + "," + FormatFloat(value.w);
        }

        private static string FormatColor(Color value)
        {
            return FormatFloat(value.r) + "," + FormatFloat(value.g) + "," +
                FormatFloat(value.b) + "," + FormatFloat(value.a);
        }
    

private static bool TryAddActorIdentities<T>(
            T[] components,
            SortedDictionary<string, string> actors,
            out string error)
            where T : Component
        {
            error = null;
            if (components == null)
            {
                error = "active actor identity enumeration is unavailable";
                return false;
            }

            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null)
                    continue;

                string stableKey = BuildStableComponentIdentity(component);
                if (string.IsNullOrEmpty(stableKey))
                {
                    error = "stable identity could not be built for actor component " +
                        component.GetType().FullName;
                    return false;
                }

                string identityType = component.GetType().Name;
                string existingType;
                if (actors.TryGetValue(stableKey, out existingType))
                {
                    if (!string.Equals(existingType, identityType, StringComparison.Ordinal))
                    {
                        error = "stable actor identity collides across component types";
                        return false;
                    }
                }
                else
                {
                    actors.Add(stableKey, identityType);
                }
            }

            return true;
        }
}
}
#endif
