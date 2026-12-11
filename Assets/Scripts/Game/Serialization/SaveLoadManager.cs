// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    Lypyl (lypyldf@gmail.com)
// 
// Notes:
//

using UnityEngine;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using FullSerializer;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility.AssetInjection;

namespace DaggerfallWorkshop.Game.Serialization
{
    /// <summary>
    /// Implements save/load logic.
    /// Games are saved in PersistentDataPath\Saves.
    /// Each save game will have a screenshot and multiple files.
    /// </summary>
    public class SaveLoadManager : MonoBehaviour
    {
        #region Fields

        const int latestSaveVersion = 1;

        const string rootSaveFolder = "Saves";
        const string savePrefix = "SAVE";
        const string quickSaveName = "QuickSave";
        const string autoSaveName = "AutoSave";
        const string saveInfoFilename = "SaveInfo.txt";
        // A save is committed as a set: every file is written as <name>.new,
        // then the live files are renamed to <name>.bak before the new ones take
        // their place. A leftover .bak means the commit was interrupted, so the
        // whole set is rolled back on the next start instead of loading a mix of
        // two saves.
        const string pendingSaveSuffix = ".new";
        const string backupSaveSuffix = ".bak";
        const string saveDataFilename = "SaveData.txt";
        const string factionDataFilename = "FactionData.txt";
        const string containerDataFilename = "ContainerData.txt";
        const string questDataFilename = "QuestData.txt";
        const string discoveryDataFilename = "DiscoveryData.txt";
        const string conversationDataFilename = "ConversationData.txt";
        const string notebookDataFilename = "NotebookData.txt";
        const string worldVariationDataFilename = "WorldVariationData.txt";
        const string automapDataFilename = "AutomapData.txt";
        const string questExceptionsFilename = "QuestExceptions.txt";
        const string screenshotFilename = "Screenshot.jpg";
        const string bioFileName = "bio.txt";
        const string notReadyExceptionText = "SaveLoad not ready.";

        // Serializable state manager for stateful game objects
        SerializableStateManager stateManager = new SerializableStateManager();

        // Enumerated save info
        Dictionary<int, string> enumeratedSaveFolders = new Dictionary<int, string>();
        Dictionary<int, SaveInfo_v1> enumeratedSaveInfo = new Dictionary<int, SaveInfo_v1>();
        Dictionary<string, List<int>> enumeratedCharacterSaves = new Dictionary<string, List<int>>();

        string unitySavePath = string.Empty;
        string daggerfallSavePath = string.Empty;
        bool loadInProgress = false;

        string saveDataJsonCache;
        SaveData_v1 saveDataCache;

#if PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC
        string deviceDiagnosticPendingSaveName = string.Empty;
        string deviceDiagnosticPendingCharacterName = string.Empty;
        string deviceDiagnosticLastSuccessfulSaveName = string.Empty;
        string deviceDiagnosticLastSuccessfulCharacterName = string.Empty;

        public string DeviceDiagnosticLastSuccessfulSaveName
        {
            get { return deviceDiagnosticLastSuccessfulSaveName; }
        }

        public string DeviceDiagnosticLastSuccessfulCharacterName
        {
            get { return deviceDiagnosticLastSuccessfulCharacterName; }
        }
#endif

        #endregion

        #region Properties

        public static SerializableStateManager StateManager
        {
            get { return Instance.stateManager; }
        }

        public int LatestSaveVersion
        {
            get { return latestSaveVersion; }
        }

        public string UnitySavePath
        {
            get { return GetUnitySavePath(); }
        }

        public string DaggerfallSavePath
        {
            get { return GetDaggerfallSavePath(); }
        }

        public int CharacterCount
        {
            get { return enumeratedCharacterSaves.Count; }
        }

        public string[] CharacterNames
        {
            get { return GetCharacterNames(); }
        }

        public bool LoadInProgress
        {
            get { return loadInProgress; }
        }

        public bool IsSavingPrevented
        {
            get { return PreventSaveConditions.Exists(p => p()); }
        }

        #endregion

        #region Singleton

        static SaveLoadManager instance = null;
        public static SaveLoadManager Instance
        {
            get
            {
                if (instance == null)
                {
                    if (!FindSingleton(out instance))
                        return null;
                }
                return instance;
            }
        }

        public static bool HasInstance
        {
            get { return (instance != null); }
        }

        #endregion

        #region Unity

        void Awake()
        {
            sceneUnloaded = false;
        }

        void Start()
        {
            SetupSingleton();

            // Init classic game startup time at startup
            // This will also be modified when deserializing save game data
            DaggerfallUnity.Instance.WorldTime.Now.SetClassicGameStartTime();

            // Update save game enumerations
            GameManager.Instance.SaveLoadManager.EnumerateSaves();

            OnLoad += (_ => {
                saveDataJsonCache = null;
                saveDataCache = null;
            });
        }

        static bool sceneUnloaded = false;
        void OnApplicationQuit()
        {
            sceneUnloaded = true;
        }

        void OnDestroy()
        {
            sceneUnloaded = true;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Checks if save/load system is ready.
        /// </summary>
        /// <returns>True if ready.</returns>
        public bool IsReady()
        {
            if (!DaggerfallUnity.Instance.IsReady || !DaggerfallUnity.Instance.IsPathValidated)
                return false;

            return true;
        }

        /// <summary>
        /// Updates save game enumerations.
        /// Must call this before working with existing saves.
        /// For example, this is called in save UI every time window pushed to stack.
        /// </summary>
        public void EnumerateSaves()
        {
            RecoverInterruptedSaveTransactions();
            enumeratedSaveFolders = EnumerateSaveFolders();
            enumeratedSaveInfo = EnumerateSaveInfo(enumeratedSaveFolders);
            enumeratedCharacterSaves = EnumerateCharacterSaves(enumeratedSaveInfo);
        }

        /// <summary>
        /// Gets array of save keys for the specified character.
        /// </summary>
        /// <param name="characterName">Name of character.</param>
        /// <returns>Array of save keys</returns>
        public int[] GetCharacterSaveKeys(string characterName)
        {
            if (!enumeratedCharacterSaves.ContainsKey(characterName))
                return new int[0];

            return enumeratedCharacterSaves[characterName].ToArray();
        }

        public string[] GetCharacterNames()
        {
            List<string> names = new List<string>();
            foreach(var kvp in enumeratedCharacterSaves)
            {
                names.Add(kvp.Key);
            }

            return names.ToArray();
        }

        /// <summary>
        /// Gets folder containing save by key.
        /// </summary>
        /// <param name="key">Save key.</param>
        /// <returns>Path to save folder or empty string if key not found.</returns>
        public string GetSaveFolder(int key)
        {
            if (!enumeratedSaveFolders.ContainsKey(key))
                return string.Empty;

            return enumeratedSaveFolders[key];
        }

        /// <summary>
        /// Gets save information by key.
        /// </summary>
        /// <param name="key">Save key.</param>
        /// <returns>SaveInfo populated with save details, or empty struct if save not found.</returns>
        public SaveInfo_v1 GetSaveInfo(int key)
        {
            if (!enumeratedSaveInfo.ContainsKey(key))
                return new SaveInfo_v1();

            return enumeratedSaveInfo[key];
        }

        public Texture2D GetSaveScreenshot(int key)
        {
            if (!enumeratedSaveFolders.ContainsKey(key))
                return null;

            string path = Path.Combine(GetSaveFolder(key), screenshotFilename);
            byte[] data = File.ReadAllBytes(path);

            Texture2D screenshot = new Texture2D(0, 0);
            if (screenshot.LoadImage(data))
                return screenshot;

            return null;
        }

        /// <summary>
        /// Finds existing save folder.
        /// </summary>
        /// <param name="characterName">Name of character to match.</param>
        /// <param name="saveName">Name of save to match.</param>
        /// <returns>Save key or -1 if save not found.</returns>
        public int FindSaveFolderByNames(string characterName, string saveName)
        {
            int[] saves = GetCharacterSaveKeys(characterName);
            foreach (int key in saves)
            {
                SaveInfo_v1 compareInfo = GetSaveInfo(key);
                if (compareInfo.characterName == characterName &&
                    compareInfo.saveName == saveName)
                {
                    return key;
                }
            }

            return -1;
        }

        /// <summary>
        /// Finds most recent save.
        /// </summary>
        /// <returns>Save key of most recent save, or -1 if no saves found.</returns>
        public int FindMostRecentSave()
        {
            long mostRecentTime = -1;
            int mostRecentKey = -1;
            foreach (var kvp in enumeratedSaveInfo)
            {
                if (kvp.Value.dateAndTime.realTime > mostRecentTime)
                {
                    mostRecentTime = kvp.Value.dateAndTime.realTime;
                    mostRecentKey = kvp.Key;
                }
            }

            return mostRecentKey;
        }

        /// <summary>
        /// Deletes save folder.
        /// </summary>
        /// <param name="key">Save key.</param>
        public void DeleteSaveFolder(int key)
        {
            if (!enumeratedSaveFolders.ContainsKey(key))
                return;

            // For safety only delete known save files - do not perform a recursive delete
            // This way we don't blow up folder if user has placed something custom inside
            string path = GetSaveFolder(key);
            File.Delete(Path.Combine(path, saveDataFilename));
            File.Delete(Path.Combine(path, saveInfoFilename));
            File.Delete(Path.Combine(path, screenshotFilename));
            File.Delete(Path.Combine(path, containerDataFilename));
            File.Delete(Path.Combine(path, automapDataFilename));
            File.Delete(Path.Combine(path, questExceptionsFilename));
            File.Delete(Path.Combine(path, conversationDataFilename));
            File.Delete(Path.Combine(path, discoveryDataFilename));
            File.Delete(Path.Combine(path, factionDataFilename));
            File.Delete(Path.Combine(path, questDataFilename));
            File.Delete(Path.Combine(path, bioFileName));
            File.Delete(Path.Combine(path, notebookDataFilename));
            File.Delete(Path.Combine(path, worldVariationDataFilename));
            if (ModManager.Instance != null)
            {
                foreach (Mod mod in ModManager.Instance.GetAllModsWithSaveData())
                    File.Delete(Path.Combine(path, GetModDataFilename(mod)));
            }

            // A save transaction can leave pending or backup files behind; they
            // belong to this save only, so they go with it.
            DeleteTransactionLeftovers(path);

            // Check if folder is empty
            if (!Directory.GetFileSystemEntries(path, "*", SearchOption.AllDirectories).Any())
            {
                // Attempt to delete path itself
                // Even if delete fails path should be invalid with save info removed
                // Folder index will be excluded from enumeration and recycled later
                try
                {
                    Directory.Delete(path);
                }
                catch (Exception ex)
                {
                    LogFolderException("save", path, ex);

                    // We could not delete the folder for some reason, attempt to
                    // make a backup.
                    TryBackupDeletedSaveFolder(path);
                }
            }
            else
            {
                // Unexpected files in the folder, attempt to make a backup.
                TryBackupDeletedSaveFolder(path);
            }

            // Update saves
            EnumerateSaves();
        }

        public void Save(string characterName, string saveName, bool instantReload = false)
        {
            // Must be ready
            if (!IsReady())
                throw new Exception(notReadyExceptionText);

            // Do nothing if load in progress
            if (LoadInProgress)
                return;

            // Save game
            StartCoroutine(SaveGame(characterName, saveName, instantReload));
        }

        public void QuickSave(bool instantReload = false)
        {
            if (!LoadInProgress)
            {
                if (GameManager.Instance.SaveLoadManager.IsSavingPrevented)
                    DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotSaveNow"));
                else
                    Save(GameManager.Instance.PlayerEntity.Name, quickSaveName, instantReload);
            }
        }

        public void Load(int key)
        {
            // Must be ready
            if (!IsReady())
                throw new Exception(notReadyExceptionText);

            // Load must not be in progress
            if (loadInProgress)
                return;

            // Get folder
            string path;
            if (key == -1)
                return;
            else
                path = GetSaveFolder(key);

#if PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC
            SaveInfo_v1 diagnosticSaveInfo = GetSaveInfo(key);
            deviceDiagnosticPendingSaveName = diagnosticSaveInfo.saveName ?? string.Empty;
            deviceDiagnosticPendingCharacterName = diagnosticSaveInfo.characterName ?? string.Empty;
#endif

            // Load game
            loadInProgress = true;
            GameManager.Instance.PauseGame(false);
            // Cover from the first frame of the load: the file reads and the scene
            // clear happen before the coroutine's first body instruction.
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadScreen.Show();
            StartCoroutine(LoadGame(path));

            // Notify
            DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("gameLoaded"));
        }

        public void Load(string characterName, string saveName)
        {
            //// Must be ready
            //if (!IsReady())
            //    throw new Exception(notReadyExceptionText);

            //// Load must not be in progress
            //if (loadInProgress)
            //    return;

            // Look for existing save with this character and name
            int key = FindSaveFolderByNames(characterName, saveName);
            Load(key);

            //// Get folder
            //string path;
            //if (key == -1)
            //    return;
            //else
            //    path = GetSaveFolder(key);

            //// Load game
            //loadInProgress = true;
            //GameManager.Instance.PauseGame(false);
            //StartCoroutine(LoadGame(path));

            //// Notify
            //DaggerfallUI.Instance.PopupMessage(HardStrings.gameLoaded);
        }

        public void QuickLoad()
        {
            Load(GameManager.Instance.PlayerEntity.Name, quickSaveName);
        }

        /// <summary>
        /// Checks if quick save folder exists.
        /// </summary>
        /// <returns>True if quick save exists.</returns>
        public bool HasQuickSave(string characterName)
        {
            // Look for existing save with this character and name
            int key = FindSaveFolderByNames(characterName, quickSaveName);

            // Get folder
            return key != -1;
        }

        /// <summary>
        /// Checks for a mod mismatch in the QuickSave, and displays a warning message before proceeding
        /// </summary>
        /// <param name="characterName">Character's name in the save</param>
        /// <param name="loadGameAction">The steps taken to load a save after finding no mismatches, or after user proceeds to load anyway</param>
        public void PromptQuickLoadGame(string characterName, Action loadGameAction)
        {
            PromptLoadGame(characterName, quickSaveName, loadGameAction);
        }

        /// <summary>
        /// Checks for a mod mismatch in a save, and displays a warning message before proceeding
        /// </summary>
        /// <param name="characterName">Character's name in the save</param>
        /// <param name="saveName">Name of the save to be loaded</param>
        /// <param name="loadGameAction">The steps taken to load a save after finding no mismatches, or after user proceeds to load anyway</param>
        public void PromptLoadGame(string characterName, string saveName, Action loadGameAction)
        {
            string[] modMessage = SaveModConflictMessage(characterName, saveName, out saveDataJsonCache, out saveDataCache);

            if (modMessage != null)
            {
                DaggerfallMessageBox modBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow);

                modBox.EnableVerticalScrolling(80);
                modBox.SetText(modMessage);
                modBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes, true);
                modBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No);
                modBox.PauseWhileOpen = true;

                modBox.OnButtonClick += ((s, messageBoxButton) =>
                {
                    s.CloseWindow();
                    if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
                    {
                        loadGameAction();
                    }
                });

                modBox.Show();
            }
            else
            {
                loadGameAction();
            }
        }

        public void Rename(int key, string newSaveName)
        {
            if (!enumeratedSaveFolders.ContainsKey(key))
                return;

            // Get save info
            SaveInfo_v1 saveInfo = GetSaveInfo(key);

            // Write save info only if save name has been modified
            if (newSaveName != saveInfo.saveName)
            {
                saveInfo.saveName = newSaveName;
                string saveInfoJson = Serialize(saveInfo.GetType(), saveInfo);
                string path = GetSaveFolder(key);
                WriteSaveFile(Path.Combine(path, saveInfoFilename), saveInfoJson);
                CommitSaveTransaction(path);
            }
        }

        #endregion

        #region Public Static Methods

        public static bool FindSingleton(out SaveLoadManager singletonOut)
        {
            singletonOut = FindObjectOfType<SaveLoadManager>();
            return singletonOut != null;
        }

        /// <summary>
        /// Register ISerializableGameObject with SerializableStateManager.
        /// </summary>
        public static void RegisterSerializableGameObject(ISerializableGameObject serializableObject)
        {
            if (sceneUnloaded)
                return;
            Instance.stateManager.RegisterStatefulGameObject(serializableObject);
        }

        /// <summary>
        /// Deregister ISerializableGameObject from SerializableStateManager.
        /// </summary>
        public static void DeregisterSerializableGameObject(ISerializableGameObject serializableObject)
        {
            if (sceneUnloaded)
                return;
            Instance.stateManager.DeregisterStatefulGameObject(serializableObject);
        }

        /// <summary>
        /// Force deregister all ISerializableGameObject instances from SerializableStateManager.
        /// </summary>
        public static void DeregisterAllSerializableGameObjects(bool keepPlayer = true)
        {
            if (sceneUnloaded)
                return;
            Instance.stateManager.DeregisterAllStatefulGameObjects(keepPlayer);
        }

        /// <summary>
        /// Stores the current scene in the SerializableStateManager cache using the given name.
        /// </summary>
        public static void CacheScene(string sceneName)
        {
            if (!sceneUnloaded)
                Instance.stateManager.CacheScene(sceneName);
        }

        /// <summary>
        /// Restores the current scene from the SerializableStateManager cache using the given name.
        /// </summary>
        public static void RestoreCachedScene(string sceneName)
        {
            if (!sceneUnloaded)
                Instance.StartCoroutine(Instance.RestoreCachedSceneNextFrame(sceneName));
        }

        private IEnumerator RestoreCachedSceneNextFrame(string sceneName)
        {
            // Wait another frame so everthing has a chance to register
            yield return new WaitForEndOfFrame();
            // Restore the scene from cache
            stateManager.RestoreCachedScene(sceneName);
        }

        /// <summary>
        /// Clears the SerializableStateManager scene cache.
        /// </summary>
        /// <param name="start">True if starting a new or loaded game, so also clear permanent scene list</param>
        public static void ClearSceneCache(bool start)
        {
            if (!sceneUnloaded)
                Instance.stateManager.ClearSceneCache(start);
        }

        #endregion

        #region Serialization Helpers

        static readonly fsSerializer _serializer = new fsSerializer();

        public static string Serialize(Type type, object value, bool pretty = true)
        {
            // Serialize the data
            fsData data;
            _serializer.TrySerialize(type, value, out data).AssertSuccessWithoutWarnings();

            // Emit the data via JSON
            return (pretty) ? fsJsonPrinter.PrettyJson(data) : fsJsonPrinter.CompressedJson(data);
        }

        public static object Deserialize(Type type, string serializedState)
        {
            return Deserialize(type, serializedState, false);
        }

        public static object Deserialize(Type type, string serializedState, bool assertSuccess)
        {
            // Step 1: Parse the JSON data
            fsData data = fsJsonParser.Parse(serializedState);

            // Step 2: Deserialize the data
            object deserialized = null;
            if (assertSuccess)
                _serializer.TryDeserialize(data, type, ref deserialized).AssertSuccess();
            else
                _serializer.TryDeserialize(data, type, ref deserialized).AssertSuccessWithoutWarnings();

            return deserialized;
        }

        #region Load blackout

        // A save load blocks the main thread for seconds while the world is half
        // built.  Presenting those frames is what reads as "the picture appeared
        // and froze", so a full-screen IMGUI cover is shown for the whole load and
        // removed right before OnLoad is raised.  A camera mask was tried first and
        // did not hide the world at all.
        private static void BeginLoadBlackout()
        {
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadScreen.Show();
        }

        private static void EndLoadBlackout()
        {
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadScreen.Hide();
        }

        #endregion

        #region Deferred conversation restore

        // Measured on the R36S: the fullSerializer parse of the conversation file
        // alone costs ~2.8 s of the blocking save load, more than the whole
        // interior build.  Parsing runs on a worker thread while the rest of the
        // load continues; applying it to TalkManager happens on the main thread
        // as soon as the load is done, and always before the player can talk.
        private static volatile bool conversationParseDone = true;
        private static TalkManager.SaveDataConversation conversationParsedData;

        private static void StartConversationParse(string json)
        {
            conversationParsedData = null;
            conversationParseDone = string.IsNullOrEmpty(json);
            if (conversationParseDone)
                return;

            System.Threading.Thread thread = new System.Threading.Thread(delegate()
            {
                fsData parsed = null;
                object restored = null;
                try
                {
                    parsed = fsJsonParser.Parse(json);
                    if (parsed != null)
                    {
                        // A private serializer: the shared one is not thread-safe.
                        fsSerializer serializer = new fsSerializer();
                        serializer.TryDeserialize(parsed,
                            typeof(TalkManager.SaveDataConversation), ref restored)
                            .AssertSuccessWithoutWarnings();
                    }
                }
                catch (Exception)
                {
                    restored = null;
                }
                conversationParsedData = restored as TalkManager.SaveDataConversation;
                conversationParseDone = true;
            });
            // Only spare cycles: on the four-core R36S a normal-priority worker
            // starved the main thread and made an interior build 7x slower.
            thread.Priority = System.Threading.ThreadPriority.BelowNormal;
            thread.IsBackground = true;
            thread.Start();
        }

        private IEnumerator ApplyDeferredConversation()
        {
            while (!conversationParseDone)
                yield return null;

            GameManager.Instance.TalkManager.RestoreConversationData(
                conversationParsedData);
            conversationParsedData = null;
        }

        #endregion

        #endregion

        #region Private Methods

        private void SetupSingleton()
        {
            if (instance == null)
                instance = this;
            else if (instance != this)
            {
                if (Application.isPlaying)
                {
                    DaggerfallUnity.LogMessage("Multiple SaveLoad instances detected in scene!", true);
                    Destroy(gameObject);
                }
            }
        }

        string GetUnitySavePath()
        {
            if (!string.IsNullOrEmpty(unitySavePath))
                return unitySavePath;

            string result = string.Empty;

            // Try settings
            result = DaggerfallUnity.Settings.MyDaggerfallUnitySavePath;
            if (string.IsNullOrEmpty(result) || !Directory.Exists(result))
            {
                // Default to dataPath
                result = Path.Combine(DaggerfallUnity.Settings.PersistentDataPath, rootSaveFolder);
                if (!Directory.Exists(result))
                {
                    // Attempt to create path
                    Directory.CreateDirectory(result);
                }
            }

            // Test result is a valid path
            if (!Directory.Exists(result))
                throw new Exception("Could not locate valid path for Unity save files. Check 'MyDaggerfallUnitySavePath' in settings.ini.");

            // Log result and save path
            DaggerfallUnity.LogMessage(string.Format("Using path '{0}' for Unity saves.", result), true);
            unitySavePath = result;

            return result;
        }

        string GetDaggerfallSavePath()
        {
            if (!string.IsNullOrEmpty(daggerfallSavePath))
                return daggerfallSavePath;

            string result = string.Empty;

            // Test result is a valid path
            result = Path.GetDirectoryName(DaggerfallUnity.Instance.Arena2Path);
            if (!Directory.Exists(result))
                throw new Exception("Could not locate valid path for Daggerfall save files. Check 'MyDaggerfallPath' in settings.ini points to your Daggerfall folder.");

            // Log result and save path
            DaggerfallUnity.LogMessage(string.Format("Using path '{0}' for Daggerfall save importing.", result), true);
            daggerfallSavePath = result;

            return result;
        }

        void WriteSaveFile(string path, string json)
        {
            // Atomic per file: a crash or a full SD card must never leave a
            // truncated SaveData/QuestData behind, because the loader reads these
            // with assertSuccess and a truncated file wedges the session. The
            // live file is only replaced by CommitSaveTransaction.
            string temporary = path + pendingSaveSuffix;
            File.WriteAllText(temporary, json);
        }

        void WriteSaveBytes(string path, byte[] data)
        {
            string temporary = path + pendingSaveSuffix;
            File.WriteAllBytes(temporary, data);
        }

        /// <summary>
        /// Swaps the .new files of one save folder into place. The live files of
        /// that folder are renamed aside first, so a crash at any point leaves
        /// either the previous set or the new one once recovery has run.
        /// </summary>
        void CommitSaveTransaction(string folder)
        {
            string[] pending = Directory.GetFiles(folder, "*" + pendingSaveSuffix,
                SearchOption.TopDirectoryOnly);
            if (pending.Length == 0)
                return;

            // Pass 1: rename every live file that is about to be replaced.
            for (int i = 0; i < pending.Length; i++)
            {
                string live = pending[i].Substring(0,
                    pending[i].Length - pendingSaveSuffix.Length);
                string backup = live + backupSaveSuffix;
                try
                {
                    if (File.Exists(backup))
                        File.Delete(backup);
                    if (File.Exists(live))
                        File.Move(live, backup);
                }
                catch (Exception ex)
                {
                    DaggerfallUnity.LogMessage("Save commit: cannot set aside " +
                        Path.GetFileName(live) + ": " + ex.Message, true);
                }
            }

            // Pass 2: move the new set in.
            for (int i = 0; i < pending.Length; i++)
            {
                string live = pending[i].Substring(0,
                    pending[i].Length - pendingSaveSuffix.Length);
                try
                {
                    File.Move(pending[i], live);
                }
                catch (Exception ex)
                {
                    DaggerfallUnity.LogMessage("Save commit: cannot install " +
                        Path.GetFileName(live) + ": " + ex.Message, true);
                }
            }

            // Pass 3: the set is complete, so the previous one is no longer needed.
            // If any pending file survived pass 2 the commit is incomplete, so the
            // backups stay and the next start rolls the whole set back.
            string[] stillPending = Directory.GetFiles(folder, "*" + pendingSaveSuffix,
                SearchOption.TopDirectoryOnly);
            if (stillPending.Length > 0)
            {
                DaggerfallUnity.LogMessage("Save commit: incomplete set kept in " +
                    Path.GetFileName(folder) + "; backups retained for rollback", true);
                return;
            }

            string[] backups = Directory.GetFiles(folder, "*" + backupSaveSuffix,
                SearchOption.TopDirectoryOnly);
            for (int i = 0; i < backups.Length; i++)
            {
                try { File.Delete(backups[i]); }
                catch (Exception) { }
            }
        }

        /// <summary>
        /// Drops the pending files of a save that could not be completed, so the
        /// next commit does not pick up a half-written set.
        /// </summary>
        void DiscardPendingSaveFiles(string folder)        {
            string[] pending;
            try
            {
                pending = Directory.GetFiles(folder, "*" + pendingSaveSuffix,
                    SearchOption.TopDirectoryOnly);
            }
            catch (Exception) { return; }

            for (int i = 0; i < pending.Length; i++)
            {
                try { File.Delete(pending[i]); }
                catch (Exception) { }
            }
        }

        /// <summary>
        /// Removes every pending and backup file of a save folder. Used only when
        /// the folder itself is going away.
        /// </summary>
        void DeleteTransactionLeftovers(string folder)
        {
            string[] leftovers;
            try
            {
                leftovers = Directory.GetFiles(folder, "*" + pendingSaveSuffix,
                    SearchOption.TopDirectoryOnly);
                string[] backups = Directory.GetFiles(folder, "*" + backupSaveSuffix,
                    SearchOption.TopDirectoryOnly);
                string[] both = new string[leftovers.Length + backups.Length];
                leftovers.CopyTo(both, 0);
                backups.CopyTo(both, leftovers.Length);
                leftovers = both;
            }
            catch (Exception) { return; }

            for (int i = 0; i < leftovers.Length; i++)
            {
                try { File.Delete(leftovers[i]); }
                catch (Exception) { }
            }
        }

        /// <summary>
        /// Settles a save transaction that a crash interrupted. A leftover .bak
        /// proves the commit did not finish, so every backup is restored and the
        /// pending files are discarded; without one, the pending files are just
        /// an abandoned write of the next save.
        /// </summary>
        void RecoverInterruptedSaveTransactions()
        {
            string[] folders;
            try
            {
                folders = Directory.GetDirectories(UnitySavePath, savePrefix + "*",
                    SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex)
            {
                DaggerfallUnity.LogMessage("Save recovery: cannot list saves: " + ex.Message, true);
                return;
            }

            for (int i = 0; i < folders.Length; i++)
            {
                string folder = folders[i];
                string[] backups;
                try
                {
                    backups = Directory.GetFiles(folder, "*" + backupSaveSuffix,
                        SearchOption.TopDirectoryOnly);
                }
                catch (Exception) { continue; }

                if (backups.Length > 0)
                {
                    for (int j = 0; j < backups.Length; j++)
                    {
                        string live = backups[j].Substring(0,
                            backups[j].Length - backupSaveSuffix.Length);
                        try
                        {
                            if (File.Exists(live))
                                File.Delete(live);
                            File.Move(backups[j], live);
                        }
                        catch (Exception ex)
                        {
                            DaggerfallUnity.LogMessage("Save recovery: cannot restore " +
                                Path.GetFileName(live) + ": " + ex.Message, true);
                        }
                    }
                    DaggerfallUnity.LogMessage("Save recovery: rolled back an interrupted " +
                        "save in " + Path.GetFileName(folder), true);
                }

                string[] pending;
                try
                {
                    pending = Directory.GetFiles(folder, "*" + pendingSaveSuffix,
                        SearchOption.TopDirectoryOnly);
                }
                catch (Exception) { continue; }
                for (int j = 0; j < pending.Length; j++)
                {
                    try { File.Delete(pending[j]); }
                    catch (Exception) { }
                }
            }
        }

        void HandleSaveUnauthorizedAccess(UnauthorizedAccessException ex)
        {
            Debug.LogWarning("Android denied access while saving game: " + ex.Message);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!AndroidUtils.HasAllFilesAccess())
            {
                DaggerfallMessageBox messageBox = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
                messageBox.SetText("Android denied access while saving the game. Grant Daggerfall Unity all files access, then save again.");
                messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
                messageBox.AddButton(DaggerfallMessageBox.MessageBoxButtons.No, true);
                messageBox.OnButtonClick += (sender, messageBoxButton) =>
                {
                    sender.CloseWindow();

                    if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.Yes)
                        AndroidUtils.OpenAllFilesAccessSettings();
                };
                DaggerfallUI.UIManager.PushWindow(messageBox);
                return;
            }
#endif

            DaggerfallUI.MessageBox("Could not save game: " + ex.Message, true);
        }

        string ReadSaveFile(string path)
        {
            try
            {
                return File.ReadAllText(path);
            }
            catch(Exception ex)
            {
                DaggerfallUnity.LogMessage(ex.Message);
                return string.Empty;
            }
        }

        Dictionary<int, string> EnumerateSaveFolders()
        {
            // Get directories in save path matching prefix
            string[] directories = Directory.GetDirectories(UnitySavePath, savePrefix + "*", SearchOption.TopDirectoryOnly);

            // Build dictionary keyed by save index
            Dictionary<int, string> saveFolders = new Dictionary<int, string>();
            foreach (string directory in directories)
            {
                // Get everything right of prefix in folder name (should be a number)
                int key;
                string indexStr = Path.GetFileName(directory).Substring(savePrefix.Length);
                if (int.TryParse(indexStr, out key))
                {
                    // Must contain a save info file to be a valid save folder
                    if (File.Exists(Path.Combine(directory, saveInfoFilename)))
                        saveFolders.Add(key, directory);
                }
            }

            return saveFolders;
        }

        Dictionary<int, SaveInfo_v1> EnumerateSaveInfo(Dictionary<int, string> saveFolders)
        {
            Dictionary<int, SaveInfo_v1> saveInfoDict = new Dictionary<int, SaveInfo_v1>();
            foreach (var kvp in saveFolders)
            {
                try
                {
                    SaveInfo_v1 saveInfo = ReadSaveInfo(kvp.Value);
                    saveInfoDict.Add(kvp.Key, saveInfo);
                }
                catch (Exception ex)
                {
                    DaggerfallUnity.LogMessage(string.Format("Failed to read {0} in save folder {1}. Exception.Message={2}", saveInfoFilename, kvp.Value, ex.Message));
                }
            }

            return saveInfoDict;
        }

        Dictionary<string, List<int>> EnumerateCharacterSaves(Dictionary<int, SaveInfo_v1> saveInfo)
        {
            Dictionary<string, List<int>> characterSaves = new Dictionary<string, List<int>>();
            foreach (var kvp in saveInfo)
            {
                // Add character to name dictionary
                if (!characterSaves.ContainsKey(kvp.Value.characterName))
                {
                    characterSaves.Add(kvp.Value.characterName, new List<int>());
                }

                // Add save key to character save list
                characterSaves[kvp.Value.characterName].Add(kvp.Key);
            }

            return characterSaves;
        }

        SaveInfo_v1 ReadSaveInfo(string saveFolder)
        {
            string saveInfoJson = ReadSaveFile(Path.Combine(saveFolder, saveInfoFilename));
            SaveInfo_v1 saveInfo = Deserialize(typeof(SaveInfo_v1), saveInfoJson) as SaveInfo_v1;

            return saveInfo;
        }

        /// <summary>
        /// Checks if save folder exists.
        /// </summary>
        /// <param name="folderName">Folder name of save.</param>
        /// <returns>True if folder exists.</returns>
        bool HasSaveFolder(string folderName)
        {
            return Directory.Exists(Path.Combine(UnitySavePath, folderName));
        }

        private void TryBackupDeletedSaveFolder(string path)
        {
            try
            {
                BackupDeletedSaveFolder(path);
            }
            catch (Exception ex)
            {
                LogFolderException("backup", path, ex);
            }
        }

        private void BackupDeletedSaveFolder(string path)
        {
            var saveName = Path.GetFileName(path);
            var basePath = Path.GetDirectoryName(path);
            var backupBasePath = Path.Combine(basePath, "DELETED");

            if (!Directory.Exists(backupBasePath))
            {
                Directory.CreateDirectory(backupBasePath);
            }

            string dstPath = Path.Combine(backupBasePath, saveName);

            var dstFolderSuffix = 2;

            while (Directory.Exists(dstPath))
            {
                dstPath = Path.Combine(backupBasePath, $"{saveName}_{dstFolderSuffix++}");
            }

            DaggerfallUnity.LogMessage($"Moving '{saveName}' to backup '{dstPath}'.");
            Directory.Move(path, dstPath);
        }

        private void LogFolderException(string action, string path, Exception ex) =>
            DaggerfallUnity.LogMessage($"Could not {action} save folder '{path}'. Exception message: {ex.Message}");

        #endregion

        #region Saving

        SaveData_v1 BuildSaveData()
        {
            SaveData_v1 saveData = new SaveData_v1();
            saveData.header = new SaveDataDescription_v1();
            saveData.currentUID = DaggerfallUnity.CurrentUID;
            saveData.dateAndTime = GetDateTimeData();
            saveData.playerData = stateManager.GetPlayerData();
            saveData.dungeonData = GetDungeonData();
            saveData.enemyData = stateManager.GetEnemyData();
            saveData.lootContainers = stateManager.GetLootContainerData();
            saveData.bankAccounts = GetBankAccountData();
            saveData.bankDeeds = GetBankDeedData();
            saveData.escortingFaces = DaggerfallUI.Instance.DaggerfallHUD.EscortingFaces.GetSaveData();
            saveData.sceneCache = stateManager.GetSceneCache();
            saveData.travelMapData = DaggerfallUI.Instance.DfTravelMapWindow.GetTravelMapSaveData();
            saveData.advancedClimbingState = GameManager.Instance.ClimbingMotor.GetSaveData();
            saveData.modInfoData = GetModInfoData();

            return saveData;
        }

        ModInfo_v1[] GetModInfoData()
        {
            if (ModManager.Instance == null)
                return null;

            List<ModInfo_v1> records = new List<ModInfo_v1>();
            foreach (var mod in ModManager.Instance.Mods)
            {
                if (mod.Enabled)
                {
                    var record = new ModInfo_v1();
                    record.fileName = mod.FileName;
                    record.title = mod.Title;
                    record.guid = mod.GUID;
                    record.version = mod.ModInfo.ModVersion;
                    record.loadPriority = mod.LoadPriority;

                    records.Add(record);
                }
            }
            return records.ToArray();
        }

        DateAndTime_v1 GetDateTimeData()
        {
            DateAndTime_v1 data = new DateAndTime_v1();
            data.gameTime = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
            data.realTime = DateTime.Now.Ticks;

            return data;
        }

        DungeonData_v1 GetDungeonData()
        {
            DungeonData_v1 data = new DungeonData_v1();
            data.actionDoors = stateManager.GetActionDoorData();
            data.actionObjects = stateManager.GetActionObjectData();

            return data;
        }

        BankRecordData_v1[] GetBankAccountData()
        {
            List<BankRecordData_v1> records = new List<BankRecordData_v1>();

            foreach (var record in DaggerfallBankManager.BankAccounts)
            {
                if (record == null)
                    continue;
                else if (record.accountGold == 0 && record.loanTotal == 0 && record.loanDueDate == 0)
                    continue;
                else
                    records.Add(record);
            }

            return records.ToArray();
        }

        BankDeedData_v1 GetBankDeedData()
        {
            return new BankDeedData_v1() {
                shipType = (int) DaggerfallBankManager.OwnedShip,
                houses = GetHousesData(),
            };
        }

        HouseData_v1[] GetHousesData()
        {
            List<HouseData_v1> records = new List<HouseData_v1>();
            foreach (var record in DaggerfallBankManager.Houses)
            {
                if (record == null)
                    continue;
                else if (record.mapID == 0 && record.buildingKey == 0)
                    continue;
                else
                    records.Add(record);
            }
            return records.ToArray();
        }

        /// <summary>
        /// Gets a specific save path.
        /// </summary>
        /// <param name="folderName">Folder name of save.</param>
        /// <param name="create">Creates folder if it does not exist.</param>
        /// <returns>Save path.</returns>
        string GetSavePath(string folderName, bool create)
        {
            // Compose folder path
            string path = Path.Combine(UnitySavePath, folderName);

            // Create directory if it does not exist
            if (create && !Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            return path;
        }

        /// <summary>
        /// Creates a new indexed save path.
        /// </summary>
        /// <param name="saveFolders">Save folder enumeration.</param>
        /// <returns>Save path.</returns>
        string CreateNewSavePath(Dictionary<int, string> saveFolders)
        {
            // Find first available save index in dictionary
            int key = 0;
            while (saveFolders.ContainsKey(key))
            {
                key++;
            }

            return GetSavePath(savePrefix + key, true);
        }

        #endregion

        #region Loading

        void RestoreSaveData(SaveData_v1 saveData)
        {
            DaggerfallUnity.CurrentUID = saveData.currentUID;
            RestoreDateTimeData(saveData.dateAndTime);
            stateManager.RestorePlayerData(saveData.playerData);
            RestoreDungeonData(saveData.dungeonData);
            stateManager.RestoreEnemyData(saveData.enemyData);
            stateManager.RestoreLootContainerData(saveData.lootContainers);
            RestoreBankData(saveData.bankAccounts);
            RestoreBankDeedData(saveData.bankDeeds);
            RestoreEscortingFacesData(saveData.escortingFaces);
            stateManager.RestoreSceneCache(saveData.sceneCache);
        }

        void RestoreDateTimeData(DateAndTime_v1 dateTimeData)
        {
            if (dateTimeData == null)
                return;

            DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.FromSeconds(dateTimeData.gameTime);
        }

        void RestoreDungeonData(DungeonData_v1 dungeonData)
        {
            if (dungeonData == null)
                return;

            stateManager.RestoreActionDoorData(dungeonData.actionDoors);
            stateManager.RestoreActionObjectData(dungeonData.actionObjects);
        }

        void RestoreBankData(BankRecordData_v1[] bankData)
        {
            DaggerfallBankManager.SetupAccounts();
            DaggerfallBankManager.SetupHouses();    // Covers case when loading old save with no house data

            if (bankData == null)
                return;

            for (int i = 0; i < bankData.Length; i++)
            {
                if (bankData[i].regionIndex < 0 || bankData[i].regionIndex >= DaggerfallBankManager.BankAccounts.Length)
                    continue;

                DaggerfallBankManager.BankAccounts[bankData[i].regionIndex] = bankData[i];
            }
        }

        void RestoreBankDeedData(BankDeedData_v1 deedData)
        {
            DaggerfallBankManager.OwnedShip = (deedData == null) ? ShipType.None : (ShipType) deedData.shipType;
            if (deedData != null)
                RestoreHousesData(deedData.houses);
        }

        void RestoreHousesData(HouseData_v1[] housesData)
        {
            DaggerfallBankManager.SetupHouses();

            if (housesData == null)
                return;

            for (int i = 0; i < housesData.Length; i++)
            {
                if (housesData[i].regionIndex < 0 || housesData[i].regionIndex >= DaggerfallBankManager.Houses.Length)
                    continue;

                DaggerfallBankManager.Houses[housesData[i].regionIndex] = housesData[i];
            }
        }

        void RestoreEscortingFacesData(FaceDetails[] escortingFaces)
        {
            if (DaggerfallUI.Instance.DaggerfallHUD == null)
                return;

            if (escortingFaces == null)
                DaggerfallUI.Instance.DaggerfallHUD.EscortingFaces.ClearFaces();
            else
                DaggerfallUI.Instance.DaggerfallHUD.EscortingFaces.RestoreSaveData(escortingFaces);
        }

        #endregion

        #region Utility

        IEnumerator SaveGame(string characterName, string saveName, bool instantReload = false)
        {
            // Look for existing save with this character and name
            int key = FindSaveFolderByNames(characterName, saveName);

            // Get or create folder
            string path;
            if (key == -1)
                path = CreateNewSavePath(enumeratedSaveFolders);
            else
                path = GetSaveFolder(key);

            // Build save data
            SaveData_v1 saveData = BuildSaveData();

            // Build save info
            SaveInfo_v1 saveInfo = new SaveInfo_v1();
            saveInfo.saveVersion = LatestSaveVersion;
            saveInfo.saveName = saveName;
            saveInfo.characterName = saveData.playerData.playerEntity.name;
            saveInfo.dateAndTime = saveData.dateAndTime;
            saveInfo.dfuVersion = VersionInfo.DaggerfallUnityVersion;

            // Build faction data
            FactionData_v2 factionData = stateManager.GetPlayerFactionData();

            // Build quest data
            QuestMachine.QuestMachineData_v1 questData = QuestMachine.Instance.GetSaveData();

            // Get discovery data
            Dictionary<int, PlayerGPS.DiscoveredLocation> discoveryData = GameManager.Instance.PlayerGPS.GetDiscoverySaveData();

            // Get conversation data
            TalkManager.SaveDataConversation conversationData = GameManager.Instance.TalkManager.GetConversationSaveData();

            // Get notebook data
            PlayerNotebook.NotebookData_v1 notebookData = GameManager.Instance.PlayerEntity.Notebook.GetNotebookSaveData();

            // Get WorldData Variants data
            WorldDataVariants.WorldVariationData_v1 worldVariationData = WorldDataVariants.GetWorldVariationSaveData();

            // Serialize save data to JSON strings
            string saveDataJson = Serialize(saveData.GetType(), saveData);
            string saveInfoJson = Serialize(saveInfo.GetType(), saveInfo);
            string factionDataJson = Serialize(factionData.GetType(), factionData);
            string questDataJson = Serialize(questData.GetType(), questData);
            string discoveryDataJson = Serialize(discoveryData.GetType(), discoveryData);
            string conversationDataJson = Serialize(conversationData.GetType(), conversationData);
            string notebookDataJson = Serialize(notebookData.GetType(), notebookData);
            string worldVariationDataJson = Serialize(worldVariationData.GetType(), worldVariationData);

            //// Attempt to hide UI for screenshot
            //bool rawImageEnabled = false;
            //UnityEngine.UI.RawImage rawImage = GUI.GetDiegeticCanvasRawImage();
            //if (rawImage)
            //{
            //    rawImageEnabled = rawImage.enabled;
            //    rawImage.enabled = false;
            //}

            // Create screenshot for save
            // TODO: Hide UI for screenshot or use a different method
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            Texture2D screenshot = new Texture2D(AScreen.width, AScreen.height);
            screenshot.ReadPixels(new Rect(0, 0, AScreen.width, AScreen.height), 0, 0);
            screenshot.Apply();

            //// Restore UI after screenshot
            //if (rawImageEnabled)
            //{
            //    rawImage.enabled = true;
            //}

            // First write probes storage permission before the rest of the save is committed.
            try
            {
                WriteSaveFile(Path.Combine(path, saveDataFilename), saveDataJson);
            }
            catch (UnauthorizedAccessException ex)
            {
                DiscardPendingSaveFiles(path);
                HandleSaveUnauthorizedAccess(ex);
                yield break;
            }

            // Save data to files
            WriteSaveFile(Path.Combine(path, factionDataFilename), factionDataJson);
            WriteSaveFile(Path.Combine(path, questDataFilename), questDataJson);
            WriteSaveFile(Path.Combine(path, discoveryDataFilename), discoveryDataJson);
            WriteSaveFile(Path.Combine(path, conversationDataFilename), conversationDataJson);
            WriteSaveFile(Path.Combine(path, notebookDataFilename), notebookDataJson);
            WriteSaveFile(Path.Combine(path, worldVariationDataFilename), worldVariationDataJson);

            // Save quest exceptions
            QuestMachine.StoredException[] storedExceptions = QuestMachine.Instance.GetStoredExceptions();
            string questExceptionsJson = Serialize(storedExceptions.GetType(), storedExceptions);
            WriteSaveFile(Path.Combine(path, questExceptionsFilename), questExceptionsJson);

            // Save backstory text
            if (!File.Exists(Path.Combine(path, bioFileName)))
            {
                StreamWriter file = new StreamWriter(Path.Combine(path, bioFileName).ToString());
                foreach (string line in GameManager.Instance.PlayerEntity.BackStory)
                {
                    file.WriteLine(line);
                }
                file.Close();
            }

            // Save automap state
            try
            {
                Dictionary<string, Automap.AutomapDungeonState> automapState = GameManager.Instance.InteriorAutomap.GetState();
                string automapDataJson = Serialize(automapState.GetType(), automapState);
                WriteSaveFile(Path.Combine(path, automapDataFilename), automapDataJson);
            }
            catch(Exception ex)
            {
                string message = string.Format("Failed to save automap state. Message: {0}", ex.Message);
                Debug.Log(message);
            }

            // Save mod data
            if (ModManager.Instance != null)
            {
                foreach (Mod mod in ModManager.Instance.GetAllModsWithSaveData())
                {
                    try
                    {
                        object modData = mod.SaveDataInterface.GetSaveData();
                        if (modData != null)
                        {
                            string modDataJson = Serialize(modData.GetType(), modData);
                            WriteSaveFile(Path.Combine(path, GetModDataFilename(mod)), modDataJson);
                        }
                        else
                        {
                            File.Delete(Path.Combine(path, GetModDataFilename(mod)));
                        }
                    }
                    catch (Exception ex)
                    {
                        DaggerfallUI.AddHUDText(string.Format("Failed to save mod data for `{0}`. Check log for errors.", mod.ModInfo.ModTitle), 3);
                        DaggerfallUnity.LogMessage(string.Format("Failed to save mod data for `{0}`. Exception: {1}", mod.ModInfo.ModTitle, ex.Message), true);
                    }
                }
            }

            // Save screenshot
            byte[] bytes = screenshot.EncodeToJPG();
            WriteSaveBytes(Path.Combine(path, screenshotFilename), bytes);

            // SaveInfo.txt is written last: EnumerateSaveFolders only accepts a
            // folder that has it, so an interrupted save never appears in the list.
WriteSaveFile(Path.Combine(path, saveInfoFilename), saveInfoJson);

            // Every file of the set now exists as <name>.new. One commit swaps
            // them in, and a crash before it leaves the previous save untouched.
            CommitSaveTransaction(path);

            // Raise OnSaveEvent
            RaiseOnSaveEvent(saveData);

            // Update saves if needed
            if (key == -1)
                EnumerateSaves();

            // Notify
            DaggerfallUI.Instance.PopupMessage(TextManager.Instance.GetLocalizedText("gameSaved"));

            // Reload this save instantly if requested
            if (instantReload)
                Load(saveData.playerData.playerEntity.name, saveName);
        }

        string[] SaveModConflictMessage(string characterName, string saveName, out string saveDataJson, out SaveData_v1 saveData)
        {
            // Init 'out' params as null so they don't carry over into LoadGame() if there is an error (!isReady, loadInProgress, key is -1)
            saveDataJson = null;
            saveData = null;

            if (ModManager.Instance == null)
                return null;

            int key = FindSaveFolderByNames(characterName, saveName);

            // Must be ready
            if (!IsReady())
                throw new Exception(notReadyExceptionText);

            // Load must not be in progress
            if (loadInProgress)
                return null;

            // Get folder
            string path;
            if (key == -1)
                return null;
            else
                path = GetSaveFolder(key);

            // Set 'out' params and read save game data
            saveDataJson = ReadSaveFile(Path.Combine(path, saveDataFilename));
            saveData = Deserialize(typeof(SaveData_v1), saveDataJson) as SaveData_v1;

            // Use dictionary for faster indexing
            Dictionary<string, Mod> dict = ModManager.Instance.Mods.ToDictionary(m => m.GUID);
            // Need to use a string collection because of MessageBox's SetText method
            List<string> message = new List<string>();

            if (saveData.modInfoData != null && saveData.modInfoData.Length > 0)
            {
                Mod mod;

                // Verify that every mod recorded in the save is included in the current mod list, or has a newer version loaded
                // Otherwise add a warning for each missing mod or version conflict
                foreach (ModInfo_v1 record in saveData.modInfoData)
                {
                    if (dict.TryGetValue(record.guid, out mod))
                    {
                        if (mod.ModInfo.ModVersion != record.version)
                        {
                            bool? comp = ModManager.IsVersionLowerOrEqual(record.version, mod.ModInfo.ModVersion);

                            if (comp == false)
                            {
                                message.Add("- " + record.title + " (v. " + record.version + ")");
                                message.Add("Incoming version is older: '" + mod.Title + " (v. " + mod.ModInfo.ModVersion + ")'");
                                message.Add(String.Empty);
                            }
                            else if (comp == null)
                            {
                                message.Add("- " + record.title + " (v. " + record.version + ")");
                                message.Add("Incoming version is different: '" + mod.Title + " (v. " + mod.ModInfo.ModVersion + ")'");
                                message.Add(String.Empty);
                            }
                        }
                    }
                    else
                    {
                        message.Add("- " + record.title + " (v. " + record.version + ")");
                        message.Add("Mod is either not loaded or has been altered");
                        message.Add(String.Empty);
                    }
                }

                if (message.Count > 0)
                {
                    message.Insert(0, "The currently used mods do not match the ones used by this save:");
                    message.Insert(1, String.Empty);

                    message.Add("Errors may occur during gameplay. Proceed?");
                    message.Add(String.Empty);

                    return message.ToArray();
                }
            }

            return null;
        }

        IEnumerator LoadGame(string path)
        {
            try
            {
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.BeginLoad();
            long phaseStamp = DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.Stamp();
            // The measured load blocks the main thread for ~31 s in a dungeon and
            // ~4 s in a building.  Rendering a half-built world during those blocks
            // is what makes the screen look frozen mid-picture, so the camera draws
            // black until the world is restored, and the player only ever sees the
            // finished frame.
            // The cover is already up: Load(int) raises it before the coroutine runs.
            GameManager.Instance.PlayerDeath.ClearDeathAnimation();
            GameManager.Instance.PlayerMotor.CancelMovement = true;
            InputManager.Instance.ClearAllActions();
            /* A load can begin while the run and auto-run latches are still set
             * from the session before it.  ClearAllActions() zeroes the cached
             * axes but leaves ToggleAutorun/ToggleRun and the speed changer's
             * run modes untouched, and ToggleAutorun re-applies full forward
             * force every frame on its own.  The restored world then starts
             * with the character running forward until a backwards input or a
             * second AutoRun press clears the latch.  Reset both the latches
             * and Unity's cached axes at the load boundary. */
            InputManager.Instance.ToggleAutorun = false;
            InputManager.Instance.ToggleRun = false;
            if (GameManager.Instance.SpeedChanger != null)
            {
                GameManager.Instance.SpeedChanger.runningMode = false;
                GameManager.Instance.SpeedChanger.sneakingMode = false;
                GameManager.Instance.SpeedChanger.isRunning = false;
            }
            QuestMachine.Instance.ClearState();
            stateManager.ClearSceneCache();
            PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
            playerEntity.Reset();

            // Read save data from files
            string saveDataJson = saveDataJsonCache ?? ReadSaveFile(Path.Combine(path, saveDataFilename));
            string factionDataJson = ReadSaveFile(Path.Combine(path, factionDataFilename));
            string questDataJson = ReadSaveFile(Path.Combine(path, questDataFilename));
            string discoveryDataJson = ReadSaveFile(Path.Combine(path, discoveryDataFilename));
            string conversationDataJson = ReadSaveFile(Path.Combine(path, conversationDataFilename));
            string notebookDataJson = ReadSaveFile(Path.Combine(path, notebookDataFilename));
            string worldVariantsDataJson = ReadSaveFile(Path.Combine(path, worldVariationDataFilename));

            // Read quest exceptions
            if (File.Exists(Path.Combine(path, questExceptionsFilename)))
            {
                string questExceptionsJson = ReadSaveFile(Path.Combine(path, questExceptionsFilename));
                QuestMachine.StoredException[] storedExceptions = Deserialize(typeof(QuestMachine.StoredException[]), questExceptionsJson) as QuestMachine.StoredException[];
                QuestMachine.Instance.SetStoredExceptions(storedExceptions);
            }

            // Load backstory text
            playerEntity.BackStory = new List<string>();
            if (File.Exists(Path.Combine(path, bioFileName)))
            {
                StreamReader file = new StreamReader(Path.Combine(path, bioFileName).ToString());
                string line;
                while ((line = file.ReadLine()) != null)
                {
                    playerEntity.BackStory.Add(line);
                }
                file.Close();
            }

            // Deserialize JSON strings
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("prelude", ref phaseStamp);
            SaveData_v1 saveData = saveDataCache ?? Deserialize(typeof(SaveData_v1), saveDataJson) as SaveData_v1;
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("deserialize", ref phaseStamp);

            // Must have a serializable player
            if (!stateManager.SerializablePlayer)
                yield break;

            // Call start load event
            RaiseOnStartLoadEvent(saveData);

            // Give the loading card one frame to render before the restore
            // work starts. Without this the card is enabled inside a frame that
            // then runs to completion, so a save load never showed it.
            yield return null;

            // Free the world being left before the new one is restored, so the
            // allocator reserve does not grow to the sum of both locations.
            yield return DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2MemoryGovernor.ShedBeforeLoad();
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("shed", ref phaseStamp);

            // Immediately set date so world is loaded with correct season
            RestoreDateTimeData(saveData.dateAndTime);

            // When loading an interior save, restore world compensation height early before initworld
            // Ensures exterior world level is aligned with building height at time of save
            // Only works with floating origin v3 saves and above with both serialized world compensation and context
            if (saveData.playerData.playerPosition.worldContext == WorldContext.Interior)
                GameManager.Instance.StreamingWorld.RestoreWorldCompensationHeight(saveData.playerData.playerPosition.worldCompensation.y);
            else
                GameManager.Instance.StreamingWorld.RestoreWorldCompensationHeight(0);

            // Restore discovery data
            if (!string.IsNullOrEmpty(discoveryDataJson))
            {
                Dictionary<int, PlayerGPS.DiscoveredLocation> discoveryData =
                    Deserialize(typeof(Dictionary<int, PlayerGPS.DiscoveredLocation>), discoveryDataJson) as Dictionary<int, PlayerGPS.DiscoveredLocation>;
                GameManager.Instance.PlayerGPS.RestoreDiscoveryData(discoveryData);
            }
            else
            {
                // Clear discovery data when not in save, or live state will be retained from previous session
                GameManager.Instance.PlayerGPS.ClearDiscoveryData();
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("discovery", ref phaseStamp);

            // Must have PlayerEnterExit to respawn player at saved location
            PlayerEnterExit playerEnterExit = stateManager.SerializablePlayer.GetComponent<PlayerEnterExit>();
            if (!playerEnterExit)
                yield break;

            // Restore building summary, house ownership, and guild membership early for interior layout code
            if (saveData.playerData.playerPosition.insideBuilding)
            {
                playerEnterExit.BuildingDiscoveryData = saveData.playerData.playerPosition.buildingDiscoveryData;
                playerEnterExit.IsPlayerInsideOpenShop = saveData.playerData.playerPosition.insideOpenShop;
                if (saveData.bankDeeds != null)
                    RestoreHousesData(saveData.bankDeeds.houses);
                GameManager.Instance.GuildManager.RestoreMembershipData(saveData.playerData.guildMemberships);
                GameManager.Instance.GuildManager.RestoreMembershipData(saveData.playerData.vampireMemberships, true);
            }

            // Restore faction data to player entity
            // This is done early as later objects may require faction information on restore
            if (!string.IsNullOrEmpty(factionDataJson))
            {
                FactionData_v2 factionData = Deserialize(typeof(FactionData_v2), factionDataJson) as FactionData_v2;
                stateManager.RestoreFactionData(factionData);
                Debug.Log("LoadGame() restored faction state from save.");
            }
            else
            {
                Debug.Log("LoadGame() did not find saved faction data. Player will resume with default faction state.");
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("faction", ref phaseStamp);

            // Restore quest machine state
            if (!string.IsNullOrEmpty(questDataJson))
            {
                QuestMachine.QuestMachineData_v1 questData = Deserialize(typeof(QuestMachine.QuestMachineData_v1), questDataJson, true) as QuestMachine.QuestMachineData_v1;
                QuestMachine.Instance.RestoreSaveData(questData);
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("quest", ref phaseStamp);

            // Restore conversation data (must be done after quest data restoration).
            // Measured on the R36S, the fullSerializer parse of this one file costs
            // ~2.8 s of the blocking load, so it is parsed on a worker thread while
            // the rest of the load runs and applied on the main thread right after
            // the load completes (see ApplyDeferredConversation).
            StartConversationParse(conversationDataJson);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("conversation", ref phaseStamp);

            // Restore notebook data
            if (!string.IsNullOrEmpty(notebookDataJson))
            {
                PlayerNotebook.NotebookData_v1 notebookData = Deserialize(typeof(PlayerNotebook.NotebookData_v1), notebookDataJson) as PlayerNotebook.NotebookData_v1;
                playerEntity.Notebook.RestoreNotebookData(notebookData);
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("notebook", ref phaseStamp);

            // Try to restore WorldData variants data
            // If this fails for some reason then whole game will fail loading
            // Handle exception, display an informational message, and try to keep loading
            try
            {
                if (!string.IsNullOrEmpty(worldVariantsDataJson))
                {
                    WorldDataVariants.WorldVariationData_v1 worldVariantsData = Deserialize(typeof(WorldDataVariants.WorldVariationData_v1), worldVariantsDataJson) as WorldDataVariants.WorldVariationData_v1;
                    WorldDataVariants.RestoreWorldVariationData(worldVariantsData);
                }
            }
            catch (Exception ex)
            {
                DaggerfallUI.AddHUDText("Failed to load `WorldVariationData`. Load will try to continue without world variants.", 3);
                DaggerfallUnity.LogMessage(string.Format("Failed to load world variants. `WorldVariationData.txt` may be corrupt or variants failed to restore. Exception: {0}", ex.Message), true);
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("variants", ref phaseStamp);

            // Restore player position to world
            playerEnterExit.RestorePositionHelper(saveData.playerData.playerPosition, true, false);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("restore-position", ref phaseStamp);

            //Restore Travel Map settings
            DaggerfallUI.Instance.DfTravelMapWindow.SetTravelMapFromSaveData(saveData.travelMapData);

            // Restore climbing state
            GameManager.Instance.ClimbingMotor.RestoreSaveData(saveData.advancedClimbingState);

            // Smash to black while respawning
            DaggerfallUI.Instance.FadeBehaviour.SmashHUDToBlack();

            // Keep yielding frames until world is ready again
            while (playerEnterExit.IsRespawning)
            {
                yield return new WaitForEndOfFrame();
            }

            // Wait another frame so everthing has a chance to register
            yield return new WaitForEndOfFrame();
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("respawn-wait", ref phaseStamp);

            // Restore save data to objects in newly spawned world
            RestoreSaveData(saveData);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("restore-world", ref phaseStamp);

            // Load automap state
            try
            {
                string automapDataJson = ReadSaveFile(Path.Combine(path, automapDataFilename));
                Dictionary<string, Automap.AutomapDungeonState> automapState = null;

                if (!string.IsNullOrEmpty(automapDataJson))
                    automapState = Deserialize(typeof(Dictionary<string, Automap.AutomapDungeonState>), automapDataJson) as Dictionary<string, Automap.AutomapDungeonState>;

                if (automapState != null)
                    GameManager.Instance.InteriorAutomap.SetState(automapState);
            }
            catch (Exception ex)
            {
                string message = string.Format("Failed to load automap state. Message: {0}", ex.Message);
                Debug.Log(message);
            }
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("automap", ref phaseStamp);

            // Clear any orphaned quest items
            RemoveAllOrphanedItems();

            // Check mod manager is available
            if (ModManager.Instance != null)
            {
                // Restore mod data
                foreach (Mod mod in ModManager.Instance.GetAllModsWithSaveData())
                {
                    try
                    {
                        string modDataPath = Path.Combine(path, GetModDataFilename(mod));
                        object modData;
                        if (File.Exists(modDataPath))
                            modData = Deserialize(mod.SaveDataInterface.SaveDataType, ReadSaveFile(modDataPath));
                        else
                            modData = mod.SaveDataInterface.NewSaveData();
                        mod.SaveDataInterface.RestoreSaveData(modData);
                    }
                    catch (Exception ex)
                    {
                        DaggerfallUI.AddHUDText(string.Format("Failed to load mod data for `{0}`. Check log for errors.", mod.ModInfo.ModTitle), 3);
                        DaggerfallUnity.LogMessage(string.Format("Failed to load mod data for `{0}`. Exception: {1}", mod.ModInfo.ModTitle, ex.Message), true);
                    }
                }
            }

            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("mods", ref phaseStamp);
            // Clamp legal reputation
            playerEntity.ClampLegalReputations();

            // The conversation state is applied while the load cover is still up:
            // RestoreConversationData runs on the main thread and costs seconds, and
            // letting it run after the cover lifted turned into a freeze right on
            // the first visible frame.
            long conversationApplyStamp = DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.Stamp();
            yield return ApplyDeferredConversation();
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("conversation-apply", ref conversationApplyStamp);

            // Everything that still blocks the main thread stays under the cover.
            // Measured on device, the work after OnLoad is what the player saw as
            // "the picture appeared and froze": OnLoad rebuilds the whole dungeon
            // automap, the memory governor runs UnloadUnusedAssets plus a full
            // collection, and DaggerfallGC fires its asset unload six frames later.
            DaggerfallUI.Instance.FadeBehaviour.FadeHUDFromBlack(1.0f);

#if PORTABLE_RUNTIME_V2_DEVICE_PAUSE_DIAGNOSTIC
            deviceDiagnosticLastSuccessfulSaveName = deviceDiagnosticPendingSaveName;
            deviceDiagnosticLastSuccessfulCharacterName = deviceDiagnosticPendingCharacterName;
            deviceDiagnosticPendingSaveName = string.Empty;
            deviceDiagnosticPendingCharacterName = string.Empty;
#endif

            // Raise OnLoad event
            RaiseOnLoadEvent(saveData);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("onload-events", ref conversationApplyStamp);

            yield return DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2MemoryGovernor.WaitForSaveLoadRelease();
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("release-wait", ref conversationApplyStamp);
            // The load itself schedules DaggerfallGC's forced asset unload: it
            // counts six frames and then calls Resources.UnloadUnusedAssets
            // (~2.2 s measured here).  Wait for it, otherwise it lands on a
            // visible frame.  Bounded so a stuck unload cannot keep the cover.
            float unloadDeadline = Time.realtimeSinceStartup + 15f;
            while (DaggerfallGC.IsUnloadingAssets &&
                   Time.realtimeSinceStartup < unloadDeadline)
                yield return null;
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("unload-wait", ref conversationApplyStamp);
            yield return new WaitForSecondsRealtime(0.5f);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.MarkLoad("settle", ref conversationApplyStamp);
            DaggerfallWorkshop.PortableRuntimeV2.PortableRuntimeV2LoadTiming.LogLoad("load", true);
            EndLoadBlackout();
                    }
            finally
            {
                // A failed or early-exited load must never leave the
                // progress flag set or the cover up: one corrupt save
                // used to wedge save and load for the whole session.
                loadInProgress = false;
                EndLoadBlackout();
            }
        }

        /// <summary>
        /// Looks for orphaned items (e.g. quest no longer active or invalid template) remaining in player item collections.
        /// </summary>
        void RemoveAllOrphanedItems()
        {
            int count = 0;
            Entity.PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
            count += playerEntity.Items.RemoveOrphanedItems();
            count += playerEntity.WagonItems.RemoveOrphanedItems();
            count += playerEntity.OtherItems.RemoveOrphanedItems();
            if (count > 0)
            {
                Debug.LogFormat("Removed {0} orphaned items.", count);
            }
        }

        private static string GetModDataFilename(Mod mod)
        {
            // Use filename because title may contains invalid path chars.
            return string.Format("mod_{0}.txt", mod.FileName);
        }

        #endregion

        #region Events

        // OnSave
        public delegate void OnSaveEventHandler(SaveData_v1 saveData);
        public static event OnSaveEventHandler OnSave;
        protected virtual void RaiseOnSaveEvent(SaveData_v1 saveData)
        {
            if (OnSave != null)
                OnSave(saveData);
        }

        // OnStartLoad
        public delegate void OnStartLoadEventHandler(SaveData_v1 saveData);
        public static event OnStartLoadEventHandler OnStartLoad;
        protected virtual void RaiseOnStartLoadEvent(SaveData_v1 saveData)
        {
            if (OnStartLoad != null)
                OnStartLoad(saveData);
        }

        // OnLoad
        public delegate void OnLoadEventHandler(SaveData_v1 saveData);
        public static event OnLoadEventHandler OnLoad;
        protected virtual void RaiseOnLoadEvent(SaveData_v1 saveData)
        {
            if (OnLoad != null)
                OnLoad(saveData);
        }

        // List of conditions that could prevent saving
        private List<Func<bool>> PreventSaveConditions = new List<Func<bool>>();
        public void RegisterPreventSaveCondition(Func<bool> handler)
        {
            PreventSaveConditions.Add(handler);
        }

        public void UnregisterPreventSaveCondition(Func<bool> handler)
        {
            PreventSaveConditions.Remove(handler);
        }

        #endregion
    }
}
