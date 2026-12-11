using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Family-level semantic gate for portable handheld policies. The current
    /// project has one active handheld runtime profile, the existing RK3326
    /// profile. This gate uses that profile flag and performs no device-model
    /// detection; additional handheld profiles can join here later.
    /// </summary>
    public static class PortableRuntimeV2PortableHandheldProfile
    {
        // Full mature culler categories used by the RK3326 production profile.
        // Unknown categories remain fail-open in the policy below.
        public const int LegacyObjectDistanceCullingProductionCategoryMask =
            (1 << (int)CulledGameObjectCategory.Billboard) |
            (1 << (int)CulledGameObjectCategory.FoeSpawner) |
            (1 << (int)CulledGameObjectCategory.Enemy) |
            (1 << (int)CulledGameObjectCategory.DungeonBlock) |
            (1 << (int)CulledGameObjectCategory.ActionDoor) |
            (1 << (int)CulledGameObjectCategory.StaticNPC) |
            (1 << (int)CulledGameObjectCategory.Loot);

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        // Qualification masks remain available for bounded attribution.
        public const int LegacyObjectDistanceCullingQualificationAllNonBlockMask =
            LegacyObjectDistanceCullingProductionCategoryMask &
            ~(1 << (int)CulledGameObjectCategory.DungeonBlock);

        public const int LegacyObjectDistanceCullingQualificationAllCategoryMask =
            LegacyObjectDistanceCullingProductionCategoryMask;

        // Standard Editor/development sessions use production policy by
        // default. Qualification can explicitly override it. The dedicated
        // diagnostic release retains its Enemy + DungeonBlock A/B default.
#if PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        // This diagnostic payload starts with the mature Enemy culler and
        // selective DungeonBlock culling. A remains available through the
        // guarded in-game diagnostic command.
        private static bool legacyObjectDistanceCullingQualificationOverride = true;
        private static bool legacyObjectDistanceCullingQualificationOverrideSpecified = true;
        private static int legacyObjectDistanceCullingQualificationCategoryMask =
            (1 << (int)CulledGameObjectCategory.Enemy) |
            (1 << (int)CulledGameObjectCategory.DungeonBlock);
#else
        private static bool legacyObjectDistanceCullingQualificationOverride;
        private static bool legacyObjectDistanceCullingQualificationOverrideSpecified;
        private static int legacyObjectDistanceCullingQualificationCategoryMask =
            LegacyObjectDistanceCullingQualificationAllNonBlockMask;
#endif

        public static bool IsLegacyObjectDistanceCullingQualificationOverrideActive
        {
            get { return legacyObjectDistanceCullingQualificationOverride; }
        }

        public static bool IsLegacyObjectDistanceCullingQualificationOverrideSpecified
        {
            get { return legacyObjectDistanceCullingQualificationOverrideSpecified; }
        }

        public static int LegacyObjectDistanceCullingQualificationCategoryMask
        {
            get { return legacyObjectDistanceCullingQualificationCategoryMask; }
        }

        public static bool IsLegacyDungeonBlockCullingQualificationActive
        {
            get
            {
                return legacyObjectDistanceCullingQualificationOverrideSpecified &&
                    legacyObjectDistanceCullingQualificationOverride &&
                    (legacyObjectDistanceCullingQualificationCategoryMask &
                     (1 << (int)CulledGameObjectCategory.DungeonBlock)) != 0;
            }
        }

        public static bool TrySetLegacyObjectDistanceCullingQualificationOverride(bool enabled)
        {
            if (enabled)
            {
                if (!UnityEngine.Application.isPlaying ||
                    !PortableRuntimeV2RK3326Profile.IsActive ||
                    DaggerfallUnity.Settings == null)
                    return false;
#if !PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
                if (!DaggerfallUnity.Settings.EnableObjectCulling)
                    return false;
#endif
            }

            legacyObjectDistanceCullingQualificationOverride = enabled;
            legacyObjectDistanceCullingQualificationOverrideSpecified = true;
            if (!enabled)
                legacyObjectDistanceCullingQualificationCategoryMask =
                    LegacyObjectDistanceCullingQualificationAllNonBlockMask;
            return true;
        }

        /// <summary>
        /// Clears a temporary qualification override and restores the
        /// configuration default for this build (production, or the dedicated
        /// diagnostic build's bounded A/B default).
        /// </summary>
        public static void ResetLegacyObjectDistanceCullingQualificationOverrideToBuildDefault()
        {
#if PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
            legacyObjectDistanceCullingQualificationOverride = true;
            legacyObjectDistanceCullingQualificationOverrideSpecified = true;
            legacyObjectDistanceCullingQualificationCategoryMask =
                (1 << (int)CulledGameObjectCategory.Enemy) |
                (1 << (int)CulledGameObjectCategory.DungeonBlock);
#else
            legacyObjectDistanceCullingQualificationOverride = false;
            legacyObjectDistanceCullingQualificationOverrideSpecified = false;
            legacyObjectDistanceCullingQualificationCategoryMask =
                LegacyObjectDistanceCullingQualificationAllNonBlockMask;
#endif
        }

        /// <summary>
        /// Selects an attribution subset while the culler is disabled and has
        /// restored every object. This switch is Editor/development-only.
        /// </summary>
        public static bool TrySetLegacyObjectDistanceCullingQualificationCategoryMask(int categoryMask)
        {
            if (!UnityEngine.Application.isPlaying || legacyObjectDistanceCullingQualificationOverride)
                return false;

            CulledGameObjectManager manager = CulledGameObjectManager.Instance;
            if (manager != null && manager.GetDiagnosticSnapshot().OwnedObjects != 0)
                return false;

            legacyObjectDistanceCullingQualificationCategoryMask =
                categoryMask & LegacyObjectDistanceCullingQualificationAllCategoryMask;
            return true;
        }
#endif

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD && !PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        public static bool IsLegacyDungeonBlockCullingQualificationActive
        {
            get { return false; }
        }
#endif

        public static bool IsActive
        {
            get { return PortableRuntimeV2RK3326Profile.IsActive; }
        }

        /// <summary>
        /// Release policy for the mature culler. Ordinary Android keeps its
        /// existing setting-controlled behavior; the portable handheld gate
        /// is opened only for the active RK3326 profile.
        /// </summary>
        public static bool ShouldRunLegacyObjectDistanceCullingProduction(
            bool enableObjectCulling,
            bool portableHandheldProfileActive,
            bool rk3326ProfileActive)
        {
            return enableObjectCulling &&
                (!portableHandheldProfileActive || rk3326ProfileActive);
        }

        public static bool ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
            bool enableObjectCulling,
            bool portableHandheldProfileActive,
            bool rk3326ProfileActive)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (legacyObjectDistanceCullingQualificationOverrideSpecified)
            {
                return ShouldRunLegacyObjectDistanceCulling(
                    enableObjectCulling,
                    portableHandheldProfileActive,
                    legacyObjectDistanceCullingQualificationOverride);
            }
#elif PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
            // This release-equivalent diagnostic intentionally starts in its
            // isolated Enemy + DungeonBlock A/B mode.
            return portableHandheldProfileActive &&
                legacyObjectDistanceCullingQualificationOverride;
#endif
            return ShouldRunLegacyObjectDistanceCullingProduction(
                enableObjectCulling,
                portableHandheldProfileActive,
                rk3326ProfileActive);
        }

        /// <summary>
        /// Production category policy for the RK3326 mature culler. Unknown
        /// categories fail open; every recognized mature category, including
        /// selective DungeonBlock rendering, is eligible.
        /// </summary>
        public static bool ShouldCullLegacyObjectDistanceProductionCategory(
            CulledGameObjectCategory category,
            bool rk3326ProfileActive)
        {
            if (!rk3326ProfileActive)
                return true;

            switch (category)
            {
                case CulledGameObjectCategory.Billboard:
                case CulledGameObjectCategory.FoeSpawner:
                case CulledGameObjectCategory.Enemy:
                case CulledGameObjectCategory.DungeonBlock:
                case CulledGameObjectCategory.ActionDoor:
                case CulledGameObjectCategory.StaticNPC:
                case CulledGameObjectCategory.Loot:
                    return true;

                default:
                    return false;
            }
        }

        public static bool ShouldCullLegacyObjectDistanceCategoryForActiveConfiguration(
            CulledGameObjectCategory category,
            bool portableHandheldProfileActive,
            bool rk3326ProfileActive)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (legacyObjectDistanceCullingQualificationOverrideSpecified)
            {
                return ShouldCullLegacyObjectDistanceCategory(
                    category,
                    portableHandheldProfileActive,
                    legacyObjectDistanceCullingQualificationOverride);
            }
#elif PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
            return ShouldCullLegacyObjectDistanceCategory(
                category,
                portableHandheldProfileActive,
                legacyObjectDistanceCullingQualificationOverride);
#endif
            return ShouldCullLegacyObjectDistanceProductionCategory(category, rk3326ProfileActive);
        }

        public static bool ShouldRunLegacyObjectDistanceCulling(
            bool enableObjectCulling,
            bool portableHandheldProfileActive)
        {
            return ShouldRunLegacyObjectDistanceCullingForActiveConfiguration(
                enableObjectCulling,
                portableHandheldProfileActive,
                PortableRuntimeV2RK3326Profile.IsActive);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        public static bool ShouldRunLegacyObjectDistanceCulling(
            bool enableObjectCulling,
            bool portableHandheldProfileActive,
            bool qualificationOverride)
        {
            return enableObjectCulling &&
                (!portableHandheldProfileActive || qualificationOverride);
        }

        public static bool ShouldCullLegacyObjectDistanceCategory(
            CulledGameObjectCategory category,
            bool portableHandheldProfileActive,
            bool qualificationOverride)
        {
            return ShouldCullLegacyObjectDistanceCategory(
                category,
                portableHandheldProfileActive,
                qualificationOverride,
                legacyObjectDistanceCullingQualificationCategoryMask);
        }

        public static bool ShouldCullLegacyObjectDistanceCategory(
            CulledGameObjectCategory category,
            bool portableHandheldProfileActive,
            bool qualificationOverride,
            int qualificationCategoryMask)
        {
            if (!portableHandheldProfileActive || !qualificationOverride)
                return true;

            // Fail open to normal gameplay ownership for custom/unknown
            // categories: the qualification culler must not claim them.
            if (category == CulledGameObjectCategory.Unknown)
                return false;

            return (qualificationCategoryMask & (1 << (int)category)) != 0;
        }
#endif
    }
}
