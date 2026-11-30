using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dependency contract between the texture cook, the Array cook and the
    /// FAR LOD cook.
    ///
    /// The texture pack has its own generation. The Array generation records
    /// which texture generation it consumed. The FAR generation records which
    /// Array generation it consumed. Changing textures therefore makes Array
    /// and FAR stale by comparison, without deleting the still-usable old
    /// generations. The Optimization Manager can then offer the exact rebuild
    /// order: Textures -> Array -> FAR.
    /// </summary>
    public static class PortableRuntimeV2PreparationDependency
    {
        public const string StateFileName = "prepare-dependencies-v1.txt";

        /// <summary>
        /// Schema 1 recorded only the texture generation plus Array/FAR
        /// generations. Schema 2 adds the texture scope and, more importantly,
        /// the texture variant the cook consumed: <c>astc</c> when world
        /// textures come from the packed ASTC cache and <c>stock</c> when they
        /// come from the original CIF/CIFRLE path. Array and FAR read source
        /// pixels, so a variant change makes both stale even though the texture
        /// pack bytes themselves are unchanged.
        /// </summary>
        public const int CurrentSchema = 2;
        public const string VariantAstc = "astc";
        public const string VariantStock = "stock";
        const int MaximumTextBytes = 2048;

        public enum Stage
        {
            Textures,
            Array,
            Far,
        }

        public enum StageState
        {
            Missing,
            Ready,
            Stale,
            Failed,
        }

        public sealed class Snapshot
        {
            public int Schema;
            public string TextureGeneration;
            public int TextureCount;
            public string TexturePreset;
            public string TextureBlock;
            public string TextureScope;
            public string TextureVariant;
            public string ArrayGeneration;
            public string ArraySourceTextureGeneration;
            public string ArraySourceVariant;
            public string FarGeneration;
            public string FarSourceArrayGeneration;
            public string FarSourceTextureScope;
            public string FarSourceVariant;
            public string Error;
        }

        public sealed class StageEvaluation
        {
            public Stage Stage;
            public StageState State;
            public string Reason;
        }

        public sealed class Evaluation
        {
            public StageEvaluation Textures;
            public StageEvaluation Array;
            public StageEvaluation Far;
            public List<Stage> Plan = new List<Stage>();
        }

        static string StatePath(string root)
        {
            return Path.Combine(Path.GetFullPath(root), StateFileName);
        }

        static byte[] Sha(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(bytes);
        }

        static string Hex(byte[] bytes)
        {
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        static bool IsGeneration(string value, bool allowNull)
        {
            if (string.IsNullOrEmpty(value))
                return allowNull;
            if (value == "-")
                return allowNull;
            if (value.Length != 64)
                return false;
            foreach (char c in value)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                    return false;
            return true;
        }

        static string GenerationValue(string value)
        {
            return string.IsNullOrEmpty(value) || value == "-" ? "-" : value;
        }

        static bool IsPreset(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 32)
                return false;
            foreach (char c in value)
                if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
                    return false;
            return true;
        }

        static bool IsBlock(string value)
        {
            return value == "6x6" || value == "8x8" || value == "12x12";
        }

        public static bool IsKnownScope(string value)
        {
            return value == "all" || value == "city" || value == "dungeon";
        }

        public static bool IsKnownVariant(string value)
        {
            return value == VariantAstc || value == VariantStock;
        }

        /// <summary>Variant of the world-texture source the runtime reads now.</summary>
        public static string EffectiveVariant
        {
            get
            {
                try
                {
                    return PortableRuntimeV2AstcProbe.IsEnabled ? VariantAstc : VariantStock;
                }
                catch (Exception)
                {
                    return VariantStock;
                }
            }
        }

        public static Snapshot Load(string root)
        {
            Snapshot snapshot = new Snapshot();
            try
            {
                string path = StatePath(root);
                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                    return snapshot;
                if (info.Length < 1 || info.Length > MaximumTextBytes)
                    throw new InvalidDataException("Preparation dependency state length");
                string text = File.ReadAllText(path, Encoding.UTF8);
                int checksum = text.LastIndexOf("sha=", StringComparison.Ordinal);
                if (checksum < 0 ||
                    text.Substring(checksum + 4).Trim() != Hex(Sha(Encoding.UTF8.GetBytes(text.Substring(0, checksum)))))
                    throw new InvalidDataException("Preparation dependency state checksum");
                Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string line in text.Substring(0, checksum).Split('\n'))
                {
                    if (line.Length == 0)
                        continue;
                    int equals = line.IndexOf('=');
                    if (equals <= 0 || values.ContainsKey(line.Substring(0, equals)))
                        throw new InvalidDataException("Preparation dependency state field");
                    values.Add(line.Substring(0, equals), line.Substring(equals + 1));
                }
                if (values.Count != 9 && values.Count != 11 && values.Count != 12 &&
                    values.Count != 13 && values.Count != 14)
                    throw new InvalidDataException("Preparation dependency schema");
                bool current = values.Count >= 11;
                if (values["schema"] != (current ? "2" : "1"))
                    throw new InvalidDataException("Preparation dependency schema");
                snapshot.Schema = current ? 2 : 1;
                snapshot.TextureGeneration = NullIfDash(values["textureGeneration"]);
                snapshot.TextureCount = int.Parse(values["textureCount"], CultureInfo.InvariantCulture);
                snapshot.TexturePreset = NullIfDash(values["texturePreset"]);
                snapshot.TextureBlock = NullIfDash(values["textureBlock"]);
                if (current)
                {
                    snapshot.TextureScope = NullIfDash(values["textureScope"]);
                    snapshot.TextureVariant = NullIfDash(values["textureVariant"]);
                }
                snapshot.ArrayGeneration = NullIfDash(values["arrayGeneration"]);
                snapshot.ArraySourceTextureGeneration = NullIfDash(values["arraySourceTextureGeneration"]);
                if (values.ContainsKey("arraySourceVariant"))
                    snapshot.ArraySourceVariant = NullIfDash(values["arraySourceVariant"]);
                snapshot.FarGeneration = NullIfDash(values["farGeneration"]);
                snapshot.FarSourceArrayGeneration = NullIfDash(values["farSourceArrayGeneration"]);
                if (values.ContainsKey("farSourceTextureScope"))
                    snapshot.FarSourceTextureScope = NullIfDash(values["farSourceTextureScope"]);
                if (values.ContainsKey("farSourceVariant"))
                    snapshot.FarSourceVariant = NullIfDash(values["farSourceVariant"]);
                if (!IsGeneration(snapshot.TextureGeneration, true) ||
                    !IsGeneration(snapshot.ArrayGeneration, true) ||
                    !IsGeneration(snapshot.ArraySourceTextureGeneration, true) ||
                    !IsGeneration(snapshot.FarGeneration, true) ||
                    !IsGeneration(snapshot.FarSourceArrayGeneration, true) ||
                    snapshot.TextureCount < 0 ||
                    (snapshot.TexturePreset != null && !IsPreset(snapshot.TexturePreset)) ||
                    (snapshot.TextureBlock != null && !IsBlock(snapshot.TextureBlock)) ||
                    (snapshot.TextureScope != null && !IsKnownScope(snapshot.TextureScope)) ||
                    (snapshot.TextureVariant != null && !IsKnownVariant(snapshot.TextureVariant)) ||
                    (snapshot.ArraySourceVariant != null && !IsKnownVariant(snapshot.ArraySourceVariant)) ||
                    (snapshot.FarSourceVariant != null && !IsKnownVariant(snapshot.FarSourceVariant)) ||
                    (snapshot.FarSourceTextureScope != null && !IsKnownScope(snapshot.FarSourceTextureScope)))
                    throw new InvalidDataException("Preparation dependency value");
                return snapshot;
            }
            catch (Exception ex)
            {
                snapshot.Error = ex.Message;
                snapshot.TextureGeneration = null;
                snapshot.TexturePreset = null;
                snapshot.TextureBlock = null;
                snapshot.TextureScope = null;
                snapshot.TextureVariant = null;
                snapshot.ArrayGeneration = null;
                snapshot.ArraySourceTextureGeneration = null;
                snapshot.ArraySourceVariant = null;
                snapshot.FarGeneration = null;
                snapshot.FarSourceArrayGeneration = null;
                snapshot.FarSourceTextureScope = null;
                snapshot.FarSourceVariant = null;
                return snapshot;
            }
        }

        static string NullIfDash(string value)
        {
            return string.IsNullOrEmpty(value) || value == "-" ? null : value;
        }

        public static bool TrySave(string root, Snapshot snapshot, out string error)
        {
            error = null;
            try
            {
                if (snapshot == null)
                    throw new ArgumentNullException("snapshot");
                if (!IsGeneration(snapshot.TextureGeneration, true) ||
                    !IsGeneration(snapshot.ArrayGeneration, true) ||
                    !IsGeneration(snapshot.ArraySourceTextureGeneration, true) ||
                    !IsGeneration(snapshot.FarGeneration, true) ||
                    !IsGeneration(snapshot.FarSourceArrayGeneration, true) ||
                    snapshot.TextureCount < 0 ||
                    (snapshot.TexturePreset != null && !IsPreset(snapshot.TexturePreset)) ||
                    (snapshot.TextureBlock != null && !IsBlock(snapshot.TextureBlock)) ||
                    (snapshot.TextureScope != null && !IsKnownScope(snapshot.TextureScope)) ||
                    (snapshot.TextureVariant != null && !IsKnownVariant(snapshot.TextureVariant)) ||
                    (snapshot.ArraySourceVariant != null && !IsKnownVariant(snapshot.ArraySourceVariant)) ||
                    (snapshot.FarSourceVariant != null && !IsKnownVariant(snapshot.FarSourceVariant)) ||
                    (snapshot.FarSourceTextureScope != null && !IsKnownScope(snapshot.FarSourceTextureScope)))
                    throw new InvalidDataException("Preparation dependency value");
                string body = "schema=2\n" +
                    "textureGeneration=" + GenerationValue(snapshot.TextureGeneration) + "\n" +
                    "textureCount=" + snapshot.TextureCount.ToString(CultureInfo.InvariantCulture) + "\n" +
                    "texturePreset=" + GenerationValue(snapshot.TexturePreset) + "\n" +
                    "textureBlock=" + GenerationValue(snapshot.TextureBlock) + "\n" +
                    "textureScope=" + GenerationValue(snapshot.TextureScope) + "\n" +
                    "textureVariant=" + GenerationValue(snapshot.TextureVariant) + "\n" +
                    "arrayGeneration=" + GenerationValue(snapshot.ArrayGeneration) + "\n" +
                    "arraySourceTextureGeneration=" + GenerationValue(snapshot.ArraySourceTextureGeneration) + "\n" +
                    "arraySourceVariant=" + GenerationValue(snapshot.ArraySourceVariant) + "\n" +
                    "farGeneration=" + GenerationValue(snapshot.FarGeneration) + "\n" +
                    "farSourceArrayGeneration=" + GenerationValue(snapshot.FarSourceArrayGeneration) + "\n" +
                    "farSourceTextureScope=" + GenerationValue(snapshot.FarSourceTextureScope) + "\n" +
                    "farSourceVariant=" + GenerationValue(snapshot.FarSourceVariant) + "\n";
                snapshot.Schema = CurrentSchema;
                string path = StatePath(root);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                byte[] bytes = Encoding.UTF8.GetBytes(body + "sha=" + Hex(Sha(Encoding.UTF8.GetBytes(body))) + "\n");
                string temporary = path + ".tmp";
                string backup = path + ".bak";
                using (FileStream file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    file.Write(bytes, 0, bytes.Length);
                    file.Flush(true);
                }
                if (!File.Exists(path))
                {
                    File.Move(temporary, path);
                    return true;
                }
                try
                {
                    File.Replace(temporary, path, backup);
                }
                catch (PlatformNotSupportedException)
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    File.Move(path, backup);
                    File.Move(temporary, path);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool TryRecordTextures(string root, string generation, int count,
            string preset, string block, out string error)
        {
            return TryRecordTextures(root, generation, count, preset, block, null, null, out error);
        }

        /// <summary>
        /// Records the texture generation together with the exact plan that
        /// produced it: preset, block, scope and the texture variant the
        /// Array/FAR cooks will read. Recording the variant is what lets
        /// <see cref="Evaluate"/> invalidate Array and FAR when the ASTC switch
        /// changes, because both stages consume source pixels.
        /// </summary>
        public static bool TryRecordTextures(string root, string generation, int count,
            string preset, string block, string scope, string variant, out string error)
        {
            if (!IsGeneration(generation, false) || count <= 0)
            {
                error = "Texture generation/count is empty";
                return false;
            }
            Snapshot snapshot = Load(root);
            if (snapshot.Error != null)
            {
                error = snapshot.Error;
                return false;
            }
            if (variant != null && !IsKnownVariant(variant))
            {
                error = "Unknown texture variant: " + variant;
                return false;
            }
            if (scope != null && !IsKnownScope(scope))
            {
                error = "Unknown texture scope: " + scope;
                return false;
            }
            snapshot.TextureGeneration = generation;
            snapshot.TextureCount = count;
            snapshot.TexturePreset = preset;
            snapshot.TextureBlock = block;
            snapshot.TextureScope = scope;
            snapshot.TextureVariant = variant;
            // The recorded Array/FAR generations are deliberately left in place
            // when the texture identity or variant changes: the old cache bytes
            // are still on disk, so Evaluate reports them as Stale (they no
            // longer match) rather than Missing (never built).
            return TrySave(root, snapshot, out error);
        }

        /// <summary>
        /// Clears the recorded Array and FAR generations after their caches were
        /// deleted because a new texture generation invalidated them.
        /// </summary>
        public static bool TryClearDownstream(string root, out string error)
        {
            Snapshot snapshot = Load(root);
            if (snapshot.Error != null)
            {
                error = snapshot.Error;
                return false;
            }
            snapshot.ArrayGeneration = null;
            snapshot.ArraySourceTextureGeneration = null;
            snapshot.ArraySourceVariant = null;
            snapshot.FarGeneration = null;
            snapshot.FarSourceArrayGeneration = null;
            snapshot.FarSourceTextureScope = null;
            snapshot.FarSourceVariant = null;
            return TrySave(root, snapshot, out error);
        }

        public static bool TryRecordArray(string root, string generation, out string error)
        {
            Snapshot snapshot = Load(root);
            if (snapshot.Error != null)
            {
                error = snapshot.Error;
                return false;
            }
            if (string.IsNullOrEmpty(snapshot.TextureGeneration))
            {
                error = "Array cannot be recorded without a texture generation";
                return false;
            }
            snapshot.ArrayGeneration = generation;
            snapshot.ArraySourceTextureGeneration = snapshot.TextureGeneration;
            snapshot.ArraySourceVariant = EffectiveVariant;
            return TrySave(root, snapshot, out error);
        }

        public static bool TryRecordFar(string root, string generation, out string error)
        {
            Snapshot snapshot = Load(root);
            if (snapshot.Error != null)
            {
                error = snapshot.Error;
                return false;
            }
            if (string.IsNullOrEmpty(snapshot.ArrayGeneration))
            {
                error = "FAR cannot be recorded without an Array generation";
                return false;
            }
            snapshot.FarGeneration = generation;
            snapshot.FarSourceArrayGeneration = snapshot.ArrayGeneration;
            snapshot.FarSourceTextureScope = snapshot.TextureScope;
            snapshot.FarSourceVariant = EffectiveVariant;
            return TrySave(root, snapshot, out error);
        }

        /// <summary>
        /// True when a cook with this plan would reproduce the committed pack
        /// bytes: same preset, same block, same scope, and a committed
        /// generation exists. The texture variant is deliberately not part of
        /// this test — the pack bytes do not depend on which source the runtime
        /// reads afterwards. The variant only invalidates Array and FAR, which
        /// <see cref="DescribePlanDifference"/> still reports.
        /// </summary>
        public static bool IsSamePackPlan(Snapshot snapshot, string preset, string block, string scope)
        {
            if (snapshot == null || snapshot.Error != null)
                return false;
            if (string.IsNullOrEmpty(snapshot.TextureGeneration) || snapshot.TextureCount <= 0)
                return false;
            if (!string.Equals(snapshot.TexturePreset, preset, StringComparison.Ordinal) ||
                !string.Equals(snapshot.TextureBlock, block, StringComparison.Ordinal))
                return false;
            // A schema-1 record predates scope/variant. Its pack bytes are still
            // exactly the committed ones, so adopting it avoids a pointless
            // full-world recook; the next real cook writes schema 2.
            if (string.IsNullOrEmpty(snapshot.TextureScope) &&
                string.IsNullOrEmpty(snapshot.TextureVariant))
                return true;
            return string.Equals(snapshot.TextureScope, scope, StringComparison.Ordinal);
        }

        /// <summary>
        /// The end of a generation hash safe for a single 640x480 body row.
        /// The full hash stays available on the texture details page.
        /// </summary>
        public static string ShortGeneration(string generation)
        {
            return Short(generation);
        }

        /// <summary>
        /// Human-readable difference between the recorded plan and a requested
        /// one, used by the cook preflight. Returns an empty string when the
        /// plan already matches.
        /// </summary>
        public static string DescribePlanDifference(Snapshot snapshot, string preset, string block,
            string scope, string variant)
        {
            if (snapshot == null || snapshot.Error != null)
                return "the dependency record is unreadable (" + (snapshot == null ? "missing" : snapshot.Error) + ")";
            if (string.IsNullOrEmpty(snapshot.TextureGeneration) || snapshot.TextureCount <= 0)
                return "no committed texture generation exists";
            List<string> changes = new List<string>();
            if (!string.Equals(snapshot.TexturePreset, preset, StringComparison.Ordinal))
                changes.Add("preset " + (snapshot.TexturePreset ?? "none") + " -> " + preset);
            if (!string.Equals(snapshot.TextureBlock, block, StringComparison.Ordinal))
                changes.Add("block " + (snapshot.TextureBlock ?? "none") + " -> " + block);
            if (!string.Equals(snapshot.TextureScope, scope, StringComparison.Ordinal))
                changes.Add("scope " + (snapshot.TextureScope ?? "unrecorded") + " -> " + scope);
            if (!string.Equals(snapshot.TextureVariant, variant, StringComparison.Ordinal))
                changes.Add("texture variant " + (snapshot.TextureVariant ?? "unrecorded") + " -> " + variant);
            return changes.Count == 0 ? string.Empty : string.Join(", ", changes.ToArray());
        }

        /// <summary>
        /// Stable fingerprint of the current FAR pack/index files. It changes
        /// when a FAR rebuild replaces or appends cache files, so it can serve
        /// as the FAR generation in the dependency contract.
        /// </summary>
        public static bool TryComputeFileSetFingerprint(string directory, out string fingerprint, out string error)
        {
            fingerprint = null;
            error = null;
            try
            {
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                {
                    error = "FAR cache directory missing";
                    return false;
                }
                List<string> files = new List<string>();
                files.AddRange(Directory.GetFiles(directory, "*.pak", SearchOption.TopDirectoryOnly));
                files.AddRange(Directory.GetFiles(directory, "*.idx", SearchOption.TopDirectoryOnly));
                files.Sort(StringComparer.Ordinal);
                if (files.Count == 0)
                {
                    error = "FAR cache has no pack/index files";
                    return false;
                }
                StringBuilder body = new StringBuilder();
                for (int i = 0; i < files.Count; i++)
                {
                    FileInfo info = new FileInfo(files[i]);
                    body.Append(Path.GetFileName(files[i])).Append('|')
                        .Append(info.Length.ToString(CultureInfo.InvariantCulture)).Append('|')
                        .Append(info.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
                }
                fingerprint = Hex(Sha(Encoding.UTF8.GetBytes(body.ToString())));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static Evaluation Evaluate(Snapshot snapshot,
            string desiredPreset = null, string desiredBlock = null, string desiredVariant = null)
        {
            Evaluation result = new Evaluation();
            result.Textures = EvaluateTextures(snapshot, desiredPreset, desiredBlock);
            result.Array = EvaluateArray(snapshot, result.Textures, desiredVariant);
            result.Far = EvaluateFar(snapshot, result.Array);
            if (result.Textures.State != StageState.Ready)
                result.Plan.Add(Stage.Textures);
            if (result.Array.State != StageState.Ready)
                result.Plan.Add(Stage.Array);
            if (result.Far.State != StageState.Ready)
                result.Plan.Add(Stage.Far);
            return result;
        }

        static StageEvaluation EvaluateTextures(Snapshot snapshot, string desiredPreset, string desiredBlock)
        {
            StageEvaluation result = new StageEvaluation { Stage = Stage.Textures };
            if (snapshot == null || snapshot.Error != null)
            {
                result.State = StageState.Failed;
                result.Reason = snapshot == null ? "no dependency state" : snapshot.Error;
                return result;
            }
            if (string.IsNullOrEmpty(snapshot.TextureGeneration) || snapshot.TextureCount <= 0)
            {
                result.State = StageState.Missing;
                result.Reason = "texture pack missing";
                return result;
            }
            if (!string.IsNullOrEmpty(desiredPreset) &&
                !string.Equals(snapshot.TexturePreset, desiredPreset, StringComparison.Ordinal))
            {
                result.State = StageState.Stale;
                result.Reason = "texture preset changed: " + (snapshot.TexturePreset ?? "none") + " -> " + desiredPreset;
                return result;
            }
            if (!string.IsNullOrEmpty(desiredBlock) &&
                !string.Equals(snapshot.TextureBlock, desiredBlock, StringComparison.Ordinal))
            {
                result.State = StageState.Stale;
                result.Reason = "texture block changed: " + (snapshot.TextureBlock ?? "none") + " -> " + desiredBlock;
                return result;
            }
            result.State = StageState.Ready;
            result.Reason = "texture generation " + Short(snapshot.TextureGeneration) +
                ", " + snapshot.TextureCount.ToString(CultureInfo.InvariantCulture) + " records";
            return result;
        }

        static StageEvaluation EvaluateArray(Snapshot snapshot, StageEvaluation textures, string desiredVariant)
        {
            StageEvaluation result = new StageEvaluation { Stage = Stage.Array };
            if (snapshot == null || snapshot.Error != null)
            {
                result.State = StageState.Failed;
                result.Reason = snapshot == null ? "no dependency state" : snapshot.Error;
                return result;
            }
            if (string.IsNullOrEmpty(snapshot.ArrayGeneration))
            {
                result.State = StageState.Missing;
                result.Reason = "Array cache missing";
                return result;
            }
            if (textures.State != StageState.Ready)
            {
                result.State = StageState.Stale;
                result.Reason = "Array must be rebuilt after textures";
                return result;
            }
            if (!string.Equals(snapshot.ArraySourceTextureGeneration, snapshot.TextureGeneration,
                StringComparison.Ordinal))
            {
                result.State = StageState.Stale;
                result.Reason = "Array was built from texture " +
                    Short(snapshot.ArraySourceTextureGeneration) + ", current is " +
                    Short(snapshot.TextureGeneration);
                return result;
            }
            // Array reads source pixels, and those pixels depend on whether the
            // runtime serves world textures from the packed ASTC cache or from
            // stock CIF data. A recorded variant that differs from the current
            // one therefore invalidates the Array even when the texture pack
            // generation did not change.
            if (!string.IsNullOrEmpty(desiredVariant) &&
                !string.Equals(snapshot.ArraySourceVariant, desiredVariant, StringComparison.Ordinal))
            {
                result.State = StageState.Stale;
                result.Reason = snapshot.ArraySourceVariant == null
                    ? "Array source variant is unrecorded; current variant is " + desiredVariant +
                        ", so Array must be rebuilt to prove its pixels match"
                    : "Array was built for " + snapshot.ArraySourceVariant + " textures; current is " + desiredVariant;
                return result;
            }
            result.State = StageState.Ready;
            result.Reason = "Array generation " + Short(snapshot.ArrayGeneration) +
                " matches texture " + Short(snapshot.TextureGeneration) +
                (snapshot.TextureVariant == null ? string.Empty : " (" + snapshot.TextureVariant + ")");
            return result;
        }

        static StageEvaluation EvaluateFar(Snapshot snapshot, StageEvaluation arrays)
        {
            StageEvaluation result = new StageEvaluation { Stage = Stage.Far };
            if (snapshot == null || snapshot.Error != null)
            {
                result.State = StageState.Failed;
                result.Reason = snapshot == null ? "no dependency state" : snapshot.Error;
                return result;
            }
            if (string.IsNullOrEmpty(snapshot.FarGeneration))
            {
                result.State = StageState.Missing;
                result.Reason = "FAR cache missing";
                return result;
            }
            if (arrays.State != StageState.Ready)
            {
                result.State = StageState.Stale;
                result.Reason = "FAR must be rebuilt after Array";
                return result;
            }
            bool hasSourceIdentity =
                !string.IsNullOrEmpty(snapshot.FarSourceVariant) ||
                !string.IsNullOrEmpty(snapshot.FarSourceTextureScope);
            if (hasSourceIdentity)
            {
                // FAR colours come from the source texture files, so neither a
                // texture pack re-cook with another ASTC block size/preset nor
                // switching between packed ASTC and stock textures changes them.
                // Reuse the FAR cache while the source scope stays the same.
                if (!string.IsNullOrEmpty(snapshot.FarSourceTextureScope) &&
                    !string.IsNullOrEmpty(snapshot.TextureScope) &&
                    !string.Equals(snapshot.FarSourceTextureScope, snapshot.TextureScope,
                        StringComparison.Ordinal))
                {
                    result.State = StageState.Stale;
                    result.Reason = "FAR was built for texture scope " +
                        snapshot.FarSourceTextureScope + ", current is " + snapshot.TextureScope;
                    return result;
                }
            }
            else if (!string.Equals(snapshot.FarSourceArrayGeneration, snapshot.ArrayGeneration,
                StringComparison.Ordinal))
            {
                result.State = StageState.Stale;
                result.Reason = "FAR was built from Array " +
                    Short(snapshot.FarSourceArrayGeneration) + ", current is " +
                    Short(snapshot.ArrayGeneration);
                return result;
            }
            result.State = StageState.Ready;
            result.Reason = "FAR generation " + Short(snapshot.FarGeneration) +
                (hasSourceIdentity
                    ? " matches source " + (snapshot.FarSourceVariant ?? "?") +
                        " textures (" + (snapshot.FarSourceTextureScope ?? "all") + ")"
                    : " matches Array " + Short(snapshot.ArrayGeneration));
            return result;
        }

        static string Short(string generation)
        {
            return string.IsNullOrEmpty(generation) ? "none" :
                generation.Length <= 12 ? generation : generation.Substring(0, 12);
        }
    }
}
