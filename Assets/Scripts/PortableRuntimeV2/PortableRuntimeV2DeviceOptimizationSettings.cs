using System;
using System.Globalization;
using System.IO;
using System.Text;
using DaggerfallWorkshop;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Persistent, fail-closed optimization preferences. Settings and generated
    /// device data follow Daggerfall Unity's configured data path, which can be
    /// selected on external storage by the startup setup flow.
    /// </summary>
    public static class PortableRuntimeV2DeviceOptimizationSettings
    {
        private const string SettingsRelativePath = "PortableRuntimeV2/DeviceCache/settings-v1.txt";
        private const string CacheRelativePath = "PortableRuntimeV2/DeviceCache";
        private const string Header = "PRV2_DEVICE_SETTINGS 1";
        private static readonly object Gate = new object();

        /// <summary>
        /// Owner-selectable FAR activation distance. The tier manager applies
        /// its own 10 m hysteresis around the chosen boundary, so the proxy
        /// does not flip back and forth while the player walks the edge.
        /// </summary>
        public const int DefaultFarStartDistanceMeters = 150;
        /// <summary>
        /// How many of the nearest RMB blocks keep their full stock detail.
        /// Every block beyond that count renders the FAR proxy.  A count is
        /// the honest unit for this architecture: one RMB block is a whole
        /// ~102 m district, so a metre boundary mostly measured the district
        /// the player happened to stand in.
        /// </summary>
        public const int DefaultFarDetailBlockBudget = 12;
        public const int MinFarDetailBlockBudget = 4;
        public const int MaxFarDetailBlockBudget = 32;
        public const int FarDetailBlockBudgetStep = 4;
        /// <summary>
        /// Slider range. The floor is not cosmetic: the tier settings require
        /// near + near-hysteresis &lt; far - far-hysteresis (50 + 5 &lt; far - 10),
        /// so anything at or below 65 m makes the tier manager throw.
        /// </summary>
        public const int MinFarStartDistanceMeters = 70;
        public const int MaxFarStartDistanceMeters = 250;
        public const int FarStartDistanceStepMeters = 10;

        private static string loadedRoot;
        private static bool loaded;
        private static bool combinedModelsArrayEnabled;
        private static bool rmbFarLodEnabled;
        private static bool astcTexturesEnabled;
        private static int farStartDistanceMeters = DefaultFarStartDistanceMeters;
        private static int farDetailBlockBudget = DefaultFarDetailBlockBudget;
        private static string lastPersistenceError;

#if UNITY_EDITOR
        private static string editorStorageRootOverride;
        private static bool editorArrayOverrideSet;
        private static bool editorArrayOverride;
        private static bool editorFarOverrideSet;
        private static bool editorFarOverride;
        private static bool editorAstcOverrideSet;
        private static bool editorAstcOverride;
#endif

        public static bool CombinedModelsArrayEnabled
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
#if UNITY_EDITOR
                    if (editorArrayOverrideSet) return editorArrayOverride;
#endif
                    return combinedModelsArrayEnabled;
                }
            }
        }

        public static bool RmbFarLodEnabled
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
#if UNITY_EDITOR
                    if (editorFarOverrideSet) return editorFarOverride;
#endif
                    return rmbFarLodEnabled;
                }
            }
        }

        public static bool AstcTexturesEnabled
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
#if UNITY_EDITOR
                    if (editorAstcOverrideSet) return editorAstcOverride;
#endif
                    return astcTexturesEnabled;
                }
            }
        }

        public static int FarStartDistanceMeters
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
                    return farStartDistanceMeters;
                }
            }
        }

        public static int FarDetailBlockBudget
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
                    return farDetailBlockBudget;
                }
            }
        }

        public static string SettingsPath
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
                    try { return GetSettingsPath(); }
                    catch { return "<configured game data path unavailable>"; }
                }
            }
        }

        public static string CacheRoot
        {
            get
            {
                lock (Gate)
                {
                    EnsureLoaded();
                    try { return Path.Combine(GetStorageRoot(), CacheRelativePath); }
                    catch { return string.Empty; }
                }
            }
        }

        public static string PersistenceError
        {
            get { lock (Gate) { EnsureLoaded(); return lastPersistenceError ?? string.Empty; } }
        }

        public static bool TrySetCombinedModelsArrayEnabled(bool enabled, out string error)
        {
            if (enabled && !PortableRuntimeV2RuntimeCookerPoc.TryGateArrayEnable(out error))
                return false;
            bool changed;
            bool saved;
            lock (Gate)
            {
                EnsureLoaded();
                changed = combinedModelsArrayEnabled != enabled;
                saved = TrySave(enabled, rmbFarLodEnabled, astcTexturesEnabled, farStartDistanceMeters, farDetailBlockBudget, out error);
            }

            // Loaded targets do not poll this setting. Re-run their normal,
            // cache-first application path after a successful explicit change.
            if (saved && changed)
                PortableRuntimeV2RuntimeCookerPoc.NotifyArrayCacheMayHaveChanged();

            return saved;
        }

        public static bool TrySetRmbFarLodEnabled(bool enabled, out string error)
        {
            if (enabled && !PortableRuntimeV2RuntimeCookerPoc.TryGateFarEnable(out error))
                return false;
            lock (Gate)
            {
                EnsureLoaded();
                bool changed = rmbFarLodEnabled != enabled;
                bool saved = TrySave(combinedModelsArrayEnabled, enabled, astcTexturesEnabled, farStartDistanceMeters, farDetailBlockBudget, out error);
                if (saved && changed)
                {
                    PortableRuntimeV2StockCombinedModelsTierTarget.NotifyFarDeviceCacheMayHaveChanged();
                    PortableRuntimeV2RK3326Profile.RequestExteriorTierReapplication();
                }
                return saved;
            }
        }

        /// <summary>
        /// Enables or disables the packed ASTC world-texture overrides. Newly
        /// created textures honour the value immediately; textures that are
        /// already resident keep their current format until they are recreated,
        /// so a full switch is guaranteed by the next location load or restart.
        /// </summary>
        public static bool TrySetAstcTexturesEnabled(bool enabled, out string error)
        {
            /* The dependency guards and the value written back by TrySave must
             * come from freshly loaded fields. Reading the statics before
             * EnsureLoaded() skipped the guards and could persist Array=0/FAR=0
             * over the user's saved choice. */
            lock (Gate)
            {
            EnsureLoaded();
            if (enabled)
            {
                PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                    PortableRuntimeV2PreparationDependency.Load(
                        PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                PortableRuntimeV2PreparationDependency.Evaluation evaluation =
                    PortableRuntimeV2PreparationDependency.Evaluate(snapshot, null, null,
                        PortableRuntimeV2PreparationDependency.VariantAstc);
                if (combinedModelsArrayEnabled &&
                    evaluation.Array.State != PortableRuntimeV2PreparationDependency.StageState.Ready)
                {
                    error = "Turn Array off first, or rebuild it after switching textures: " +
                        evaluation.Array.Reason;
                    return false;
                }
                if (rmbFarLodEnabled &&
                    evaluation.Far.State != PortableRuntimeV2PreparationDependency.StageState.Ready)
                {
                    error = "Turn FAR off first, or rebuild it after switching textures: " +
                        evaluation.Far.Reason;
                    return false;
                }
            }
            return TrySave(combinedModelsArrayEnabled, rmbFarLodEnabled, enabled, farStartDistanceMeters, farDetailBlockBudget, out error);
            }
        }

        /// <summary>
        /// Persists the FAR activation distance. The value is a tier boundary;
        /// the tier manager keeps a 10 m hysteresis band around it, so the
        /// proxy does not oscillate when the player walks the boundary. Any
        /// active exterior tier owner is recreated so the new distance applies
        /// without waiting for the next location load.
        /// </summary>
        public static bool TrySetFarStartDistanceMeters(int meters, out string error)
        {
            if (!IsValidFarStartDistance(meters))
            {
                error = "FAR start distance must be 70-250 meters in 10 m steps.";
                return false;
            }
            bool changed;
            bool saved;
            lock (Gate)
            {
                EnsureLoaded();
                changed = farStartDistanceMeters != meters;
                saved = TrySave(combinedModelsArrayEnabled, rmbFarLodEnabled, astcTexturesEnabled, meters, farDetailBlockBudget, out error);
            }
            if (saved && changed)
            {
                try
                {
                    PortableRuntimeV2RK3326Profile.RequestExteriorTierSettingsRefresh();
                }
                catch (Exception exception)
                {
                    // The preference is already durable; a live reapply failure
                    // must not turn a successful save into a rejected setting.
                    Debug.LogWarning("[PRV2] FAR start distance saved; live tier reapply failed: " +
                        exception.GetType().Name + ": " + exception.Message);
                }
            }
            return saved;
        }

        public static int NextFarStartDistanceMeters(int direction)
        {
            lock (Gate)
            {
                EnsureLoaded();
                return NextFarStartDistanceMetersFrom(farStartDistanceMeters, direction);
            }
        }

        /// <summary>
        /// Persists the FAR detail block budget and asks the live exterior tier
        /// owner to re-apply, so the new count takes effect without a reload.
        /// </summary>
        public static bool TrySetFarDetailBlockBudget(int blocks, out string error)
        {
            if (!IsValidFarDetailBlockBudget(blocks))
            {
                error = "FAR detail blocks must be 4-32 in 4 block steps.";
                return false;
            }
            bool changed;
            bool saved;
            lock (Gate)
            {
                EnsureLoaded();
                changed = farDetailBlockBudget != blocks;
                saved = TrySave(combinedModelsArrayEnabled, rmbFarLodEnabled, astcTexturesEnabled,
                    farStartDistanceMeters, blocks, out error);
            }
            if (saved && changed)
            {
                try
                {
                    PortableRuntimeV2RK3326Profile.RequestExteriorTierSettingsRefresh();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[PRV2] FAR detail block budget saved; live tier reapply failed: " +
                        exception.GetType().Name + ": " + exception.Message);
                }
            }
            return saved;
        }

        public static int NextFarDetailBlockBudget(int direction)
        {
            lock (Gate)
            {
                EnsureLoaded();
                return NextFarDetailBlockBudgetFrom(farDetailBlockBudget, direction);
            }
        }

        public static int NextFarDetailBlockBudgetFrom(int blocks, int direction)
        {
            int count = (MaxFarDetailBlockBudget - MinFarDetailBlockBudget) /
                        FarDetailBlockBudgetStep + 1;
            int index = (blocks - MinFarDetailBlockBudget) / FarDetailBlockBudgetStep;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            index += direction < 0 ? -1 : 1;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            return MinFarDetailBlockBudget + index * FarDetailBlockBudgetStep;
        }

        private static bool IsValidFarDetailBlockBudget(int blocks)
        {
            return blocks >= MinFarDetailBlockBudget &&
                   blocks <= MaxFarDetailBlockBudget &&
                   ((blocks - MinFarDetailBlockBudget) % FarDetailBlockBudgetStep) == 0;
        }

        /// <summary>
        /// Clamped slider step: saturates at the ends instead of wrapping, so a
        /// held direction cannot jump from 250 back to 70 mid-drag.
        /// </summary>
        public static int NextFarStartDistanceMetersFrom(int meters, int direction)
        {
            int count = (MaxFarStartDistanceMeters - MinFarStartDistanceMeters) /
                        FarStartDistanceStepMeters + 1;
            int index = (meters - MinFarStartDistanceMeters) / FarStartDistanceStepMeters;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            index += direction < 0 ? -1 : 1;
            if (index < 0) index = 0;
            if (index >= count) index = count - 1;
            return MinFarStartDistanceMeters + index * FarStartDistanceStepMeters;
        }

        private static bool IsValidFarStartDistance(int meters)
        {
            return meters >= MinFarStartDistanceMeters &&
                   meters <= MaxFarStartDistanceMeters &&
                   ((meters - MinFarStartDistanceMeters) % FarStartDistanceStepMeters) == 0;
        }


        /// <summary>Reloads preferences after the game's configured data path changes.</summary>
        public static void Reload()
        {
            lock (Gate)
            {
                loaded = false;
                EnsureLoaded();
            }
        }

        private static void EnsureLoaded()
        {
            string root;
            try
            {
                root = GetStorageRoot();
            }
            catch (Exception exception)
            {
                if (!loaded)
                {
                    combinedModelsArrayEnabled = false;
                    rmbFarLodEnabled = false;
                    astcTexturesEnabled = false;
                    farStartDistanceMeters = DefaultFarStartDistanceMeters;
                    farDetailBlockBudget = DefaultFarDetailBlockBudget;
                    lastPersistenceError = "Configured game data path is unavailable: " + exception.Message;
                    loaded = true;
                }
                return;
            }

            if (loaded && string.Equals(root, loadedRoot, StringComparison.OrdinalIgnoreCase))
                return;

            loadedRoot = root;
            combinedModelsArrayEnabled = false;
            rmbFarLodEnabled = false;
            astcTexturesEnabled = false;
            farStartDistanceMeters = DefaultFarStartDistanceMeters;
            farDetailBlockBudget = DefaultFarDetailBlockBudget;
            lastPersistenceError = string.Empty;

            string primary = GetSettingsPath();
            string backup = primary + ".bak";
            if (!File.Exists(primary) && !File.Exists(backup))
            {
                loaded = true;
                return;
            }

            string readError;
            bool arrayEnabled;
            bool farEnabled;
            bool astcEnabled;
            int farDistance;
            int detailBlocks;
            if (TryRead(primary, out arrayEnabled, out farEnabled, out astcEnabled, out farDistance, out detailBlocks, out readError) ||
                TryRead(backup, out arrayEnabled, out farEnabled, out astcEnabled, out farDistance, out detailBlocks, out readError))
            {
                combinedModelsArrayEnabled = arrayEnabled;
                rmbFarLodEnabled = farEnabled;
                astcTexturesEnabled = astcEnabled;
                farStartDistanceMeters = farDistance;
                farDetailBlockBudget = detailBlocks;
                if (!File.Exists(primary))
                    lastPersistenceError = "Recovered settings from backup; primary file is missing.";
            }
            else
            {
                // Invalid or incomplete settings must never opt into rendering changes.
                lastPersistenceError = "Settings were rejected; both optimizations are OFF. " + readError;
            }

            loaded = true;
        }

        private static bool TrySave(bool arrayEnabled, bool farEnabled, bool astcEnabled,
            int farDistanceMeters, int detailBlocks, out string error)
        {
            error = null;
            string path = "<unavailable>";
            try
            {
                path = GetSettingsPath();
                string directory = Path.GetDirectoryName(path);
                string temporary = path + ".tmp";
                string backup = path + ".bak";
                Directory.CreateDirectory(directory);
                File.WriteAllText(temporary,
                    Serialize(arrayEnabled, farEnabled, astcEnabled, farDistanceMeters, detailBlocks),
                    new UTF8Encoding(false));

                if (File.Exists(path))
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    try
                    {
                        File.Replace(temporary, path, backup);
                    }
                    catch (PlatformNotSupportedException)
                    {
                        ReplaceWithRecoverableMoves(path, temporary, backup);
                    }
                    catch (IOException)
                    {
                        ReplaceWithRecoverableMoves(path, temporary, backup);
                    }
                }
                else
                {
                    File.Move(temporary, path);
                }

                combinedModelsArrayEnabled = arrayEnabled;
                rmbFarLodEnabled = farEnabled;
                astcTexturesEnabled = astcEnabled;
                farStartDistanceMeters = farDistanceMeters;
                farDetailBlockBudget = detailBlocks;
                lastPersistenceError = string.Empty;
                loadedRoot = GetStorageRoot();
                loaded = true;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                lastPersistenceError = "Could not save settings to " + path + ": " + error;
                return false;
            }
        }

        private static void ReplaceWithRecoverableMoves(string path, string temporary, string backup)
        {
            if (File.Exists(backup))
                File.Delete(backup);
            File.Move(path, backup);
            try
            {
                File.Move(temporary, path);
            }
            catch
            {
                if (!File.Exists(path) && File.Exists(backup))
                    File.Move(backup, path);
                throw;
            }
        }

        private static bool TryRead(string path, out bool arrayEnabled, out bool farEnabled,
            out bool astcEnabled, out int farDistanceMeters, out int detailBlocks, out string error)
        {
            arrayEnabled = false;
            farEnabled = false;
            astcEnabled = false;
            farDistanceMeters = DefaultFarStartDistanceMeters;
            detailBlocks = DefaultFarDetailBlockBudget;
            error = "no readable settings file";
            if (!File.Exists(path))
                return false;

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                // Two known fields (Array, FAR) were the original schema; ASTC
                // textures and the FAR start distance are optional so older
                // files still load with their defaults. Unknown, duplicate or
                // additional fields fail closed.
                if ((lines.Length < 3 || lines.Length > 6) ||
                    !string.Equals(lines[0], Header, StringComparison.Ordinal))
                {
                    error = "settings schema or field count is invalid";
                    return false;
                }

                bool sawArray = false;
                bool sawFar = false;
                bool sawAstc = false;
                bool sawFarDistance = false;
                bool sawDetailBlocks = false;
                bool parsedArray = false;
                bool parsedFar = false;
                bool parsedAstc = false;
                int parsedFarDistance = DefaultFarStartDistanceMeters;
                int parsedDetailBlocks = DefaultFarDetailBlockBudget;
                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("CombinedModelsArray=", StringComparison.Ordinal) && !sawArray)
                    {
                        sawArray = true;
                        if (!TryParseBoolean(lines[i].Substring("CombinedModelsArray=".Length), out parsedArray))
                        {
                            error = "CombinedModelsArray setting is invalid";
                            return false;
                        }
                    }
                    else if (lines[i].StartsWith("RmbFarLod=", StringComparison.Ordinal) && !sawFar)
                    {
                        sawFar = true;
                        if (!TryParseBoolean(lines[i].Substring("RmbFarLod=".Length), out parsedFar))
                        {
                            error = "RmbFarLod setting is invalid";
                            return false;
                        }
                    }
                    else if (lines[i].StartsWith("AstcTextures=", StringComparison.Ordinal) && !sawAstc)
                    {
                        sawAstc = true;
                        if (!TryParseBoolean(lines[i].Substring("AstcTextures=".Length), out parsedAstc))
                        {
                            error = "AstcTextures setting is invalid";
                            return false;
                        }
                    }
                    else if (lines[i].StartsWith("FarStartDistance=", StringComparison.Ordinal) && !sawFarDistance)
                    {
                        sawFarDistance = true;
                        if (!int.TryParse(lines[i].Substring("FarStartDistance=".Length),
                                NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedFarDistance) ||
                            !IsValidFarStartDistance(parsedFarDistance))
                        {
                            error = "FarStartDistance setting is invalid";
                            return false;
                        }
                    }
                    else if (lines[i].StartsWith("FarDetailBlocks=", StringComparison.Ordinal) && !sawDetailBlocks)
                    {
                        sawDetailBlocks = true;
                        if (!int.TryParse(lines[i].Substring("FarDetailBlocks=".Length),
                                NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedDetailBlocks) ||
                            !IsValidFarDetailBlockBudget(parsedDetailBlocks))
                        {
                            error = "FarDetailBlocks setting is invalid";
                            return false;
                        }
                    }
                    else
                    {
                        error = "unknown or duplicate settings field";
                        return false;
                    }
                }

                if (!sawArray || !sawFar)
                {
                    error = "settings file is incomplete";
                    return false;
                }

                arrayEnabled = parsedArray;
                farEnabled = parsedFar;
                astcEnabled = parsedAstc;
                farDistanceMeters = parsedFarDistance;
                detailBlocks = parsedDetailBlocks;
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool TryParseBoolean(string value, out bool result)
        {
            if (string.Equals(value, "1", StringComparison.Ordinal))
            {
                result = true;
                return true;
            }
            if (string.Equals(value, "0", StringComparison.Ordinal))
            {
                result = false;
                return true;
            }
            result = false;
            return false;
        }

        private static string Serialize(bool arrayEnabled, bool farEnabled, bool astcEnabled,
            int farDistanceMeters, int detailBlocks)
        {
            return Header + "\nCombinedModelsArray=" + (arrayEnabled ? "1" : "0") +
                "\nRmbFarLod=" + (farEnabled ? "1" : "0") +
                "\nAstcTextures=" + (astcEnabled ? "1" : "0") +
                "\nFarStartDistance=" + farDistanceMeters.ToString(CultureInfo.InvariantCulture) +
                "\nFarDetailBlocks=" + detailBlocks.ToString(CultureInfo.InvariantCulture) + "\n";
        }

        private static string GetStorageRoot()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(editorStorageRootOverride))
                return Path.GetFullPath(editorStorageRootOverride);
#endif
            string root = DaggerfallUnityApplication.PersistentDataPath;
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("Daggerfall Unity has no configured persistent data path.");
            return Path.GetFullPath(root);
        }

        private static string GetSettingsPath()
        {
            return Path.Combine(GetStorageRoot(), SettingsRelativePath);
        }

#if UNITY_EDITOR
        public static string ExchangeEditorStorageRootForContractTesting(string root)
        {
            lock (Gate)
            {
                string previous = editorStorageRootOverride;
                editorStorageRootOverride = string.IsNullOrWhiteSpace(root)
                    ? null
                    : Path.GetFullPath(root);
                loaded = false;
                loadedRoot = null;
                return previous;
            }
        }

        public static void SetEditorOverridesForContractTesting(bool? arrayEnabled, bool? farEnabled)
        {
            lock (Gate)
            {
                editorArrayOverrideSet = arrayEnabled.HasValue;
                editorArrayOverride = arrayEnabled.GetValueOrDefault();
                editorFarOverrideSet = farEnabled.HasValue;
                editorFarOverride = farEnabled.GetValueOrDefault();
            }
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Optimization Manager/Run Device Settings Persistence Contract")]
        private static void RunPersistenceContractFromMenu()
        {
            string detail;
            if (RunPersistenceContractForEditor(out detail))
                Debug.Log("[PortableRuntimeV2DeviceSettings] " + detail);
            else
                Debug.LogError("[PortableRuntimeV2DeviceSettings] " + detail);
        }

        public static bool RunPersistenceContractForEditor(out string detail)
        {
            string previousOverride = editorStorageRootOverride;
            bool previousLoaded = loaded;
            string previousRoot = loadedRoot;
            bool previousArray = combinedModelsArrayEnabled;
            bool previousFar = rmbFarLodEnabled;
            bool previousAstc = astcTexturesEnabled;
            int previousFarDistance = farStartDistanceMeters;
            string previousError = lastPersistenceError;
            bool previousArrayOverrideSet = editorArrayOverrideSet;
            bool previousArrayOverride = editorArrayOverride;
            bool previousFarOverrideSet = editorFarOverrideSet;
            bool previousFarOverride = editorFarOverride;
            bool previousAstcOverrideSet = editorAstcOverrideSet;
            bool previousAstcOverride = editorAstcOverride;
            string temporaryRoot = Path.Combine(Path.GetTempPath(), "PRV2DeviceSettingsContract_" + Guid.NewGuid().ToString("N"));
            try
            {
                editorArrayOverrideSet = false;
                editorFarOverrideSet = false;
                editorAstcOverrideSet = false;
                editorStorageRootOverride = temporaryRoot;
                loaded = false;
                EnsureLoaded();
                if (combinedModelsArrayEnabled || rmbFarLodEnabled || astcTexturesEnabled)
                    return FailContract("missing settings did not default OFF", out detail);

                string error;
                if (!TrySave(true, false, true, DefaultFarStartDistanceMeters, DefaultFarDetailBlockBudget, out error) || !combinedModelsArrayEnabled || rmbFarLodEnabled || !astcTexturesEnabled)
                    return FailContract("atomic save failed: " + error, out detail);

                if (FarStartDistanceMeters != DefaultFarStartDistanceMeters)
                    return FailContract("missing distance did not default to 150 m", out detail);
                if (!TrySetFarStartDistanceMeters(250, out error) || FarStartDistanceMeters != 250)
                    return FailContract("FAR start distance save failed: " + error, out detail);

                loaded = false;
                EnsureLoaded();
                if (!combinedModelsArrayEnabled || rmbFarLodEnabled || !astcTexturesEnabled ||
                    FarStartDistanceMeters != 250)
                    return FailContract("saved preferences did not reload exactly", out detail);

                // The original two-field schema must keep loading, with ASTC
                // textures and the FAR distance taking their defaults rather
                // than failing the whole file.
                File.WriteAllText(GetSettingsPath(), Header + "\nCombinedModelsArray=0\nRmbFarLod=1\n", new UTF8Encoding(false));
                loaded = false;
                EnsureLoaded();
                if (combinedModelsArrayEnabled || !rmbFarLodEnabled || astcTexturesEnabled ||
                    FarStartDistanceMeters != DefaultFarStartDistanceMeters)
                    return FailContract("legacy two-field settings did not load", out detail);

                // An unsupported distance fails closed like any other field.
                File.WriteAllText(GetSettingsPath(),
                    Header + "\nCombinedModelsArray=0\nRmbFarLod=0\nAstcTextures=0\nFarStartDistance=65\n",
                    new UTF8Encoding(false));
                loaded = false;
                EnsureLoaded();
                if (combinedModelsArrayEnabled || rmbFarLodEnabled || astcTexturesEnabled)
                    return FailContract("invalid FAR distance did not fail closed", out detail);

                File.WriteAllText(GetSettingsPath(), "invalid", new UTF8Encoding(false));
                string backup = GetSettingsPath() + ".bak";
                if (File.Exists(backup))
                    File.Delete(backup);
                loaded = false;
                EnsureLoaded();
                if (combinedModelsArrayEnabled || rmbFarLodEnabled || astcTexturesEnabled)
                    return FailContract("invalid settings did not fail closed", out detail);

                detail = "PASS: missing defaults OFF; atomic save/readback; FAR distance steps; legacy two-field file loads; invalid settings fail closed";
                return true;
            }
            catch (Exception exception)
            {
                detail = "FAIL: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
            finally
            {
                editorStorageRootOverride = previousOverride;
                loaded = previousLoaded;
                loadedRoot = previousRoot;
                combinedModelsArrayEnabled = previousArray;
                rmbFarLodEnabled = previousFar;
                astcTexturesEnabled = previousAstc;
                farStartDistanceMeters = previousFarDistance;
                lastPersistenceError = previousError;
                editorArrayOverrideSet = previousArrayOverrideSet;
                editorArrayOverride = previousArrayOverride;
                editorFarOverrideSet = previousFarOverrideSet;
                editorFarOverride = previousFarOverride;
                editorAstcOverrideSet = previousAstcOverrideSet;
                editorAstcOverride = previousAstcOverride;
                try
                {
                    string fullTemporaryRoot = Path.GetFullPath(temporaryRoot);
                    string fullTemporaryParent = Path.GetFullPath(Path.GetTempPath());
                    if (Directory.Exists(fullTemporaryRoot) &&
                        fullTemporaryRoot.StartsWith(fullTemporaryParent, StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileName(fullTemporaryRoot).StartsWith(
                            "PRV2DeviceSettingsContract_", StringComparison.Ordinal))
                        Directory.Delete(fullTemporaryRoot, true);
                }
                catch { }
            }
        }

        private static bool FailContract(string message, out string detail)
        {
            detail = "FAIL: " + message;
            return false;
        }
#endif
    }
}
