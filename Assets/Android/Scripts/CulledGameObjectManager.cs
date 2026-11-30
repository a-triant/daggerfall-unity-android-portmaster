using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.Game
{
    public enum CulledGameObjectCategory
    {
        Unknown,
        Billboard,
        FoeSpawner,
        Enemy,
        DungeonBlock,
        ActionDoor,
        StaticNPC,
        Loot,
    }

    public struct CulledGameObject
    {
        public GameObject gameObject;
        public CulledGameObjectCategory category;
        public Transform originalParent;
        public Vector3 originalLocalPosition;
        public Quaternion originalLocalRotation;
        public bool wasOriginalParentNull;
        public bool wasObjectInside;
        public GameObject[] originalDungeonChildren;
        public bool[] originalDungeonChildActiveStates;
        public MeshRenderer[] originalDungeonModelRenderers;
        public bool[] originalDungeonModelRendererEnabledStates;
        public MeshRenderer[] originalDungeonActionRenderers;
        public bool[] originalDungeonActionRendererEnabledStates;
        public bool hasOriginalDungeonState;
        public CulledGameObject(GameObject objectToCull, CulledGameObjectCategory category)
        {
            gameObject = objectToCull;
            this.category = category;
            originalParent = objectToCull.transform.parent;
            originalLocalPosition = objectToCull.transform.localPosition;
            originalLocalRotation = objectToCull.transform.localRotation;
            wasOriginalParentNull = objectToCull.transform.parent == null;
            wasObjectInside = GameManager.Instance.IsPlayerInside;

            originalDungeonChildren = null;
            originalDungeonChildActiveStates = null;
            originalDungeonModelRenderers = null;
            originalDungeonModelRendererEnabledStates = null;
            originalDungeonActionRenderers = null;
            originalDungeonActionRendererEnabledStates = null;
            hasOriginalDungeonState = false;

            if (category == CulledGameObjectCategory.DungeonBlock)
            {
                Transform blockTransform = objectToCull.transform;
                Transform models = blockTransform.Find("Models");
                Transform actionModels = blockTransform.Find("Action Models");
                if (models && actionModels)
                {
                    int childCount = blockTransform.childCount;
                    originalDungeonChildren = new GameObject[childCount];
                    originalDungeonChildActiveStates = new bool[childCount];
                    for (int i = 0; i < childCount; i++)
                    {
                        GameObject child = blockTransform.GetChild(i).gameObject;
                        originalDungeonChildren[i] = child;
                        originalDungeonChildActiveStates[i] = child.activeSelf;
                    }

                    originalDungeonModelRenderers = models.GetComponentsInChildren<MeshRenderer>(true);
                    originalDungeonModelRendererEnabledStates = new bool[originalDungeonModelRenderers.Length];
                    for (int i = 0; i < originalDungeonModelRenderers.Length; i++)
                        originalDungeonModelRendererEnabledStates[i] = originalDungeonModelRenderers[i].enabled;

                    originalDungeonActionRenderers = actionModels.GetComponentsInChildren<MeshRenderer>(true);
                    originalDungeonActionRendererEnabledStates = new bool[originalDungeonActionRenderers.Length];
                    for (int i = 0; i < originalDungeonActionRenderers.Length; i++)
                        originalDungeonActionRendererEnabledStates[i] = originalDungeonActionRenderers[i].enabled;

                    hasOriginalDungeonState = true;
                }
            }
        }
    }

    public class CulledGameObjectManager : MonoBehaviour
    {
        public static CulledGameObjectManager Instance { get; private set; }
        public const float UnscaledBlockRange = 2060;
        public const float ScaledBlockRange = UnscaledBlockRange * MeshReader.GlobalScale;
        public const float ScaledBlockRangeSquared = ScaledBlockRange * ScaledBlockRange;
        private const float DungeonBlockUncullHysteresis = 0.9f;
        // Same 10% band for the generic categories (billboards, enemies, doors,
        // NPCs, loot, spawners): cull beyond the range, restore only well inside.
        private const float UncullHysteresis = 0.9f;

        [SerializeField]
        private GameObject culledObjectsParent;

        private Dictionary<int, CulledGameObject> culledObjects = new Dictionary<int, CulledGameObject>();
        private List<int> keysToRemove = new List<int>();
        private int cullIteration = 0;

        private int lastFrameCulledAndUnculledAllObjects = -1;

        private Vector3 lastPlayerPosition = new Vector3(0, 0, 0);
        private bool wasPlayerInside = false;
        private bool hasLoggedUnsupportedDungeonBlockOnce;

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS || PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        public struct DiagnosticSnapshot
        {
            public bool ManagerEnabled;
            public bool SettingsAvailable;
            public bool EnableObjectCulling;
            public bool LogicallyEnabled;
            public bool PortableHandheldSuppressionActive;
            public int OwnedObjects;
            public int OwnedBillboards;
            public int OwnedFoeSpawners;
            public int OwnedEnemies;
            public int OwnedDungeonBlocks;
            public int RegisteredDungeonBlocks;
            public int ActiveDungeonBlocks;
            public int InactiveDungeonBlocks;
            public int OwnedActionDoors;
            public int OwnedStaticNPCs;
            public int OwnedLoot;
            public int OwnedUnknown;
        }
#endif

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            if (culledObjectsParent == null)
            {
                culledObjectsParent = new GameObject("CulledObjectsParent");
                culledObjectsParent.transform.parent = transform;
                culledObjectsParent.SetActive(false);
            }
        }
        private void Start()
        {
            lastPlayerPosition = GameManager.Instance.PlayerMotor.transform.position;
            SaveLoadManager.OnLoad += OnLoadEvent;
        }
        private void OnDestroy()
        {
            SaveLoadManager.OnLoad -= OnLoadEvent;
            if (Instance == this)
                Instance = null;
        }
        private void Update()
        {
            bool settingEnabled = DaggerfallUnity.Settings.EnableObjectCulling;
            bool portableHandheldActive = PortableRuntimeV2PortableHandheldProfile.IsActive;
            if (!PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    settingEnabled,
                    portableHandheldActive))
            {
                // The legacy culler owns only records in this dictionary. The
                // handheld gate is active from the first game Update, before
                // any distance list is visited, so this is normally empty.
                if (culledObjects.Count > 0)
                    UnCullAllObjects();
                return;
            }

            Vector3 playerPosition = GameManager.Instance.PlayerMotor.transform.position;
            // Remove any deleted gameObjects from the culled objects
            RemoveAnyDeletedObjectsFromCulledDictionary();
            if (GameManager.Instance.IsPlayerInside != wasPlayerInside
                || (playerPosition - lastPlayerPosition).sqrMagnitude > ScaledBlockRangeSquared / 4
                || culledObjects.Count == 0) // make sure everything is updated instantly upon teleport/transition
            {
                UpdateAllCullableObjects(playerPosition);
            }
            else
                UpdateCullableObjectsBasedOnIteration(cullIteration, playerPosition); // otherwise do a new batch of objects every other frame.
            cullIteration++;
            cullIteration %= 12;
            lastPlayerPosition = playerPosition;
            wasPlayerInside = GameManager.Instance.IsPlayerInside;
        }

        public bool IsObjectCulled(GameObject obj)
        {
            return obj && culledObjects.ContainsKey(obj.GetInstanceID());
        }

        private void UpdateAllCullableObjects(Vector3 playerPosition, bool skipDoors = true)
        {
            // prevent multiple calls updating all cullable objects in the same frame
            if (Time.frameCount == lastFrameCulledAndUnculledAllObjects)
                return;
            lastFrameCulledAndUnculledAllObjects = Time.frameCount;

            // now iterate through and cull/uncull all objects
            for (int i = 0; i <= 10; i += 2)
            {
                if (skipDoors && i == 4)
                    continue; // skip doors if asked to do so
                UpdateCullableObjectsBasedOnIteration(i, playerPosition);
            }
            cullIteration = 10; // jump to iteration 10 so it's a couple frames and then it starts over
        }
        private void UpdateCullableObjectsBasedOnIteration(int cullIteration, Vector3 playerPosition)
        {
            // Cull and un-cull objects based on range. All objects outside of the ScaledBlockRange distance from player should be culled.
            switch (cullIteration)
            {
                case 0:
                    if (!GameManager.Instance.IsPlayerInside &&
                        IsQualificationCategoryEnabled(CulledGameObjectCategory.Billboard))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveBillboardObjects(true),
                            CulledGameObjectCategory.Billboard,
                            150 * 150);
                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.FoeSpawner))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveFoeSpawnerObjects(true),
                            CulledGameObjectCategory.FoeSpawner);
                    break;
                case 2:
                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.Enemy))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveEnemyObjects(true),
                            CulledGameObjectCategory.Enemy);

                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.DungeonBlock))
                    {
                        CullAndUncullDistantDungeonBlocks(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveRDBObjects(true)
                                .Where(p => !p.transform.root || p.transform.root.gameObject.name != "Automap"));
                    }
                    else
                        RestoreCulledDungeonBlocks();
                    break;
                case 4:
                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.ActionDoor))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveActionDoorObjects(true),
                            CulledGameObjectCategory.ActionDoor);
                    break;
                case 6:
                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.StaticNPC))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveStaticNPCObjects(true),
                            CulledGameObjectCategory.StaticNPC);
                    break;
                case 8:
                    if (IsQualificationCategoryEnabled(CulledGameObjectCategory.Loot))
                        CullAndUncullDistantObjects(
                            playerPosition,
                            ActiveGameObjectDatabase.GetActiveLootObjects(true),
                            CulledGameObjectCategory.Loot);
                    break;
                case 10:
                    break;
                //disabled since civilian mobile objects already cull themselves.
                //case 5:
                //    //allCullableObjects.AddRange(ActiveGameObjectDatabase.GetActiveCivilianMobileObjects(true)); 
                //    break;

            }
        }

        private static bool IsQualificationCategoryEnabled(CulledGameObjectCategory category)
        {
            return PortableRuntimeV2PortableHandheldProfile.ShouldCullLegacyObjectDistanceCategoryForActiveConfiguration(
                category,
                PortableRuntimeV2PortableHandheldProfile.IsActive,
                PortableRuntimeV2RK3326Profile.IsActive);
        }

        private void RemoveAnyDeletedObjectsFromCulledDictionary()
        {
            foreach (var kvp in culledObjects)
            {
                if (!kvp.Value.gameObject || !kvp.Value.wasOriginalParentNull && !kvp.Value.originalParent || kvp.Value.wasObjectInside != GameManager.Instance.IsPlayerInside)
                    keysToRemove.Add(kvp.Key);
            }
            foreach (int k in keysToRemove)
            {
                if (culledObjects[k].gameObject)
                {
                    Destroy(culledObjects[k].gameObject);
                }
                culledObjects.Remove(k);
            }
            keysToRemove.Clear();
        }
        private void CullAndUncullDistantObjects(
            Vector3 playerPosition,
            IEnumerable<GameObject> cullableObjects,
            CulledGameObjectCategory category,
            float maxSquaredDistance = ScaledBlockRangeSquared)
        {
            foreach (GameObject obj in cullableObjects)
            {
                if(obj.transform.position.sqrMagnitude < 0.0001f){
                    // Don't cull objects that are at the world origin; they tend to be things like enemy spawners,
                    // not stuff that's yet in the world.
                    continue;
                }
                float sqrDistance = (playerPosition - obj.transform.position).sqrMagnitude;
                // Hysteresis, matching the dungeon blocks below: an object is
                // culled beyond the range and only restored once it comes back
                // well inside it. Without this band an object sitting on the
                // boundary flips every time its slice is re-walked, which the
                // loop does every frame - that is what made the draw count
                // pulse by tens while the player stood still.
                float uncullSquaredDistance =
                    maxSquaredDistance * UncullHysteresis * UncullHysteresis;
                if (sqrDistance > maxSquaredDistance)
                {
                    if (!IsObjectCulled(obj))
                    {
                        CullObject(obj, category);
                    }
                }
                else if (sqrDistance <= uncullSquaredDistance)
                {
                    if (IsObjectCulled(obj))
                    {
                        UnCullObject(obj);
                    }
                }
            }
        }
        private void CullAndUncullDistantDungeonBlocks(
            Vector3 playerPosition,
            IEnumerable<GameObject> cullableRDBObjects)
        {
            foreach (GameObject block in cullableRDBObjects)
            {
                if (!block)
                    continue;

                // Construct bounds manually based on the block's horizontal footprint and pivot information.
                Vector3 blockCenter = block.transform.position + Vector3.one * (1024 * MeshReader.GlobalScale); // Center of the block
                Vector3 blockSize = Vector3.one * (2048 * MeshReader.GlobalScale);
                Bounds blockBounds = new Bounds(blockCenter, blockSize);

                // Dungeon blocks can contain geometry far above or below their origin. Ignore vertical distance so
                // deep and tall areas remain visible while their block is horizontally close to the player.
                float closestX = Mathf.Clamp(playerPosition.x, blockBounds.min.x, blockBounds.max.x);
                float closestZ = Mathf.Clamp(playerPosition.z, blockBounds.min.z, blockBounds.max.z);
                float deltaX = playerPosition.x - closestX;
                float deltaZ = playerPosition.z - closestZ;
                float closestPointSquaredDistance = deltaX * deltaX + deltaZ * deltaZ;
                float unCullDistanceSquared =
                    ScaledBlockRangeSquared * DungeonBlockUncullHysteresis * DungeonBlockUncullHysteresis;
                if (closestPointSquaredDistance > ScaledBlockRangeSquared)
                {
                    if (!IsObjectCulled(block))
                    {
                        CullDungeonBlock(block);
                    }
                }
                else if (closestPointSquaredDistance <= unCullDistanceSquared)
                {
                    if (IsObjectCulled(block))
                    {
                        UnCullDungeonBlock(block);
                    }
                }
            }
        }

        private bool CullObject(GameObject objectToCull, CulledGameObjectCategory category)
        {
            if (!objectToCull)
                return false;
            int objectToCullID = objectToCull.GetInstanceID();
            if (objectToCull == null || culledObjects.ContainsKey(objectToCullID))
                return false;

            CulledGameObject culledObject = new CulledGameObject(objectToCull, category);

            objectToCull.transform.SetParent(culledObjectsParent.transform, true);
            culledObjects[objectToCullID] = culledObject;
            return true;
        }

        private bool UnCullObject(GameObject objectToUnCull)
        {
            if (!objectToUnCull)
                return false;
            int objectToUncullID = objectToUnCull.GetInstanceID();
            if (!culledObjects.ContainsKey(objectToUncullID))
                return false;
            CulledGameObject culledObject = culledObjects[objectToUncullID];

            if (culledObject.gameObject != null)
            {
                if (!culledObject.wasOriginalParentNull && !culledObject.originalParent) // If the original parent was destroyed
                {
                    Destroy(culledObject.gameObject); // Destroy the object, since it would have been destroyed along with the parent
                }
                else // Parent exists or it didn't have one in the first place. Restore the original parent and transform
                {
                    culledObject.gameObject.transform.SetParent(culledObject.originalParent, true);
                    culledObject.gameObject.transform.SetLocalPositionAndRotation(culledObject.originalLocalPosition, culledObject.originalLocalRotation);
                }
            }
            culledObjects.Remove(objectToUncullID);
            return true;
        }

        private bool CullDungeonBlock(GameObject dungeonBlock)
        {
            if (!dungeonBlock)
                return false;
            int objectToCullID = dungeonBlock.GetInstanceID();
            if (dungeonBlock == null || culledObjects.ContainsKey(objectToCullID))
                return false;

            CulledGameObject culledObject = new CulledGameObject(
                dungeonBlock,
                CulledGameObjectCategory.DungeonBlock);

            // Never hide a block when its original state cannot be recorded
            // for an exact, bounded restoration.
            if (!culledObject.hasOriginalDungeonState)
            {
                if (!hasLoggedUnsupportedDungeonBlockOnce)
                {
                    Debug.LogWarning(
                        "CulledGameObjectManager left an RDB block visible because its original model ownership state could not be recorded.",
                        dungeonBlock);
                    hasLoggedUnsupportedDungeonBlockOnce = true;
                }
                return false;
            }

            SetDungeonBlockCulled(culledObject.gameObject);
            culledObjects[objectToCullID] = culledObject;
            return true;
        }

        private bool UnCullDungeonBlock(GameObject dungeonBlock)
        {
            if (!dungeonBlock)
                return false;
            int objectToUncullID = dungeonBlock.GetInstanceID();
            if (!culledObjects.ContainsKey(objectToUncullID))
                return false;
            CulledGameObject culledObject = culledObjects[objectToUncullID];
            // Forget the block before restoring it: the restore notifies the
            // block's array owner, and an owner that still saw itself as culled
            // would defer its own apply by one more frame.
            culledObjects.Remove(objectToUncullID);
            RestoreDungeonBlockState(culledObject);
            return true;
        }

        private void RestoreDungeonBlockState(CulledGameObject culledObject)
        {
            if (!culledObject.gameObject || !culledObject.hasOriginalDungeonState)
                return;

            Transform blockTransform = culledObject.gameObject.transform;
            for (int i = 0; i < culledObject.originalDungeonChildren.Length; i++)
            {
                GameObject child = culledObject.originalDungeonChildren[i];
                if (child && child.transform.parent == blockTransform)
                    child.SetActive(culledObject.originalDungeonChildActiveStates[i]);
            }

            RestoreDungeonRendererStates(
                blockTransform,
                culledObject.originalDungeonModelRenderers,
                culledObject.originalDungeonModelRendererEnabledStates);
            RestoreDungeonRendererStates(
                blockTransform,
                culledObject.originalDungeonActionRenderers,
                culledObject.originalDungeonActionRendererEnabledStates);

            LogCullEvent("show", culledObject.gameObject,
                (culledObject.originalDungeonModelRenderers != null
                    ? culledObject.originalDungeonModelRenderers.Length : 0) +
                (culledObject.originalDungeonActionRenderers != null
                    ? culledObject.originalDungeonActionRenderers.Length : 0));

            // Let the block's array owner take over again: an owner that spent
            // its retry budget while the block was hidden would otherwise leave
            // the block on the stock combined mesh for the rest of the session.
            PortableRuntimeV2RdbCombinedModelsArrayOwner.NotifyBlockUnculled(blockTransform);
        }

        private static void RestoreDungeonRendererStates(
            Transform blockTransform,
            MeshRenderer[] renderers,
            bool[] enabledStates)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (renderer && renderer.transform.IsChildOf(blockTransform))
                    renderer.enabled = enabledStates[i];
            }
        }

        private void SetDungeonBlockCulled(GameObject block)
        {
            if (!block)
                return;
            for (int i = 0; i < block.transform.childCount; ++i)
            {
                GameObject blockChild = block.transform.GetChild(i).gameObject;
                blockChild.SetActive(blockChild.name == "Models" || blockChild.name == "Action Models");
            }
            int hidden = HideBlockRenderers(block.transform, "Models");
            hidden += HideBlockRenderers(block.transform, "Action Models");
            LogCullEvent("hide", block, hidden);
        }

        /// <summary>
        /// Disables every renderer under one block child and reports how many.
        ///
        /// This walk is deliberately blind to ownership: it reaches the array
        /// presentation targets too, because they live under the same "Models"
        /// object. That is why a block cull also blanks those renderers and a
        /// block uncull restores them, which showed up as the dungeon draw count
        /// stepping by tens every half minute.
        /// </summary>
        private static int HideBlockRenderers(Transform blockTransform, string childName)
        {
            Transform child = blockTransform.Find(childName);
            if (child == null)
                return 0;
            MeshRenderer[] renderers = child.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null)
                    renderers[i].enabled = false;
            return renderers.Length;
        }

        private static int cullLogState = -1;
        private static int cullLogCount;
        private const int CullLogLimit = 60;

        private static bool CullLogEnabled
        {
            get
            {
                if (cullLogState < 0)
                    cullLogState = System.Environment.GetEnvironmentVariable("DFU_CULL_LOG") == "1" ? 1 : 0;
                return cullLogState == 1;
            }
        }

        private static void LogCullEvent(string what, GameObject block, int renderers)
        {
            if (!CullLogEnabled || cullLogCount >= CullLogLimit)
                return;
            cullLogCount++;
            Debug.Log("[PRV2 CULL] " + what +
                " block=" + (block != null ? block.name : "?") +
                " renderers=" + renderers.ToString());
        }

#if UNITY_EDITOR
        /// <summary>
        /// Restores this manager's owned state before an Editor assembly reload
        /// or Play Mode exit can discard its ownership dictionary.
        /// </summary>
        public void RestoreAllCulledObjectsForEditorLifecycle()
        {
            UnCullAllObjects();
        }
#endif

        private void UnCullAllObjects()
        {
            if (culledObjects.Count == 0)
                return;

            keysToRemove.Clear();
            foreach (var kvp in culledObjects)
                keysToRemove.Add(kvp.Key);

            foreach (int key in keysToRemove)
            {
                CulledGameObject culledObject = culledObjects[key];
                if (!culledObject.gameObject)
                {
                    culledObjects.Remove(key);
                    continue;
                }

                if (culledObject.gameObject.transform.parent == culledObjectsParent.transform)
                    UnCullObject(culledObject.gameObject);
                else
                    UnCullDungeonBlock(culledObject.gameObject);
            }

            keysToRemove.Clear();
        }

        private void RestoreCulledDungeonBlocks()
        {
            if (culledObjects.Count == 0)
                return;

            keysToRemove.Clear();
            foreach (KeyValuePair<int, CulledGameObject> entry in culledObjects)
            {
                if (entry.Value.category == CulledGameObjectCategory.DungeonBlock)
                    keysToRemove.Add(entry.Key);
            }

            foreach (int key in keysToRemove)
            {
                CulledGameObject culledObject;
                if (culledObjects.TryGetValue(key, out culledObject))
                    UnCullDungeonBlock(culledObject.gameObject);
            }

            keysToRemove.Clear();
        }

        private void OnLoadEvent(SaveData_v1 saveData)
        {
            bool settingEnabled = DaggerfallUnity.Settings.EnableObjectCulling;
            bool portableHandheldActive = PortableRuntimeV2PortableHandheldProfile.IsActive;
            if (PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                    settingEnabled,
                    portableHandheldActive))
                UpdateAllCullableObjects(GameManager.Instance.PlayerMotor.transform.position);
            else
                UnCullAllObjects();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || PORTABLE_RUNTIME_V2_FRAMEWORK_DIAGNOSTICS || PORTABLE_RUNTIME_V2_VISIBILITY_SNAPSHOT_ONLY_DIAGNOSTICS || PORTABLE_RUNTIME_V2_DUNGEONBLOCK_CULLING_DIAGNOSTIC
        /// <summary>
        /// Reads only this manager's existing ownership dictionary. It does
        /// not scan the scene or change object/render state.
        /// </summary>
        public DiagnosticSnapshot GetDiagnosticSnapshot()
        {
            DiagnosticSnapshot result = new DiagnosticSnapshot
            {
                ManagerEnabled = isActiveAndEnabled,
                PortableHandheldSuppressionActive =
                    PortableRuntimeV2PortableHandheldProfile.IsActive,
                OwnedObjects = culledObjects.Count,
            };

            if (DaggerfallUnity.HasInstance && DaggerfallUnity.Settings != null)
            {
                result.SettingsAvailable = true;
                result.EnableObjectCulling = DaggerfallUnity.Settings.EnableObjectCulling;
                result.LogicallyEnabled = result.ManagerEnabled &&
                    PortableRuntimeV2PortableHandheldProfile.ShouldRunLegacyObjectDistanceCulling(
                        result.EnableObjectCulling,
                        result.PortableHandheldSuppressionActive);
            }

            foreach (KeyValuePair<int, CulledGameObject> entry in culledObjects)
            {
                switch (entry.Value.category)
                {
                    case CulledGameObjectCategory.Billboard:
                        result.OwnedBillboards++;
                        break;
                    case CulledGameObjectCategory.FoeSpawner:
                        result.OwnedFoeSpawners++;
                        break;
                    case CulledGameObjectCategory.Enemy:
                        result.OwnedEnemies++;
                        break;
                    case CulledGameObjectCategory.DungeonBlock:
                        result.OwnedDungeonBlocks++;
                        break;
                    case CulledGameObjectCategory.ActionDoor:
                        result.OwnedActionDoors++;
                        break;
                    case CulledGameObjectCategory.StaticNPC:
                        result.OwnedStaticNPCs++;
                        break;
                    case CulledGameObjectCategory.Loot:
                        result.OwnedLoot++;
                        break;
                    default:
                        result.OwnedUnknown++;
                        break;
                }
            }

            foreach (GameObject rdb in ActiveGameObjectDatabase.GetActiveRDBObjects(true))
            {
                if (!rdb || rdb.transform.parent == null ||
                    rdb.transform.parent.GetComponent<DaggerfallDungeon>() == null)
                    continue;

                result.RegisteredDungeonBlocks++;
                if (rdb.activeSelf)
                    result.ActiveDungeonBlocks++;
                else
                    result.InactiveDungeonBlocks++;
            }

            return result;
        }
#endif
    }
}
