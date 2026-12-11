using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
#pragma warning disable 618
using MemoryProfilerApi = Unity.Profiling.Memory.MemoryProfiler;
#pragma warning restore 618

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Dormant, environment-gated Unity memory snapshot capture.
    ///
    /// The component is created only when the process environment contains
    /// DFU_MEMORY_SNAPSHOT=1. Any other value, a missing variable, or an
    /// unreadable environment leaves the runtime completely untouched: no
    /// GameObject, no Update callback, no allocation and no log output.
    ///
    /// When active it captures exactly two Unity memory snapshots per process:
    ///   menu.snapshot  about 35 s after the startup scene becomes active
    ///   game.snapshot  about 12 s after DaggerfallUnityGame becomes active
    /// Captures are serialised; the second starts only after the first
    /// callback has fired. Neither snapshot is ever taken twice.
    ///
    /// Output is confined to the absolute directory in DFU_MEMORY_SNAPSHOT_DIR.
    /// This is diagnostics only; it never writes gameplay, scene, asset, or
    /// build-setting state.
    /// </summary>
    public sealed class PortableRuntimeV2MemorySnapshotDiagnostics : MonoBehaviour
    {
        public const string ActivationEnvironmentVariable = "DFU_MEMORY_SNAPSHOT";
        public const string OutputDirectoryEnvironmentVariable = "DFU_MEMORY_SNAPSHOT_DIR";
        public const string LogPrefix = "[DFU_MEMORY_SNAPSHOT]";

        private const string ActivationValue = "1";
        private const string StartupSceneName = "DaggerfallUnityStartup";
        private const string GameSceneName = "DaggerfallUnityGame";
        private const string MenuSnapshotFileName = "menu.snapshot";
        private const string GameSnapshotFileName = "game.snapshot";
        private const double MenuDelaySeconds = 35.0;
        private const double GameDelaySeconds = 12.0;

        private static PortableRuntimeV2MemorySnapshotDiagnostics activeInstance;

        private string outputDirectory;
        private string menuSnapshotPath;
        private string gameSnapshotPath;

        private double menuDueTime;
        private double gameDueTime;
        private bool startupSceneSeen;
        private bool gameSceneSeen;
        private bool menuCaptureStarted;
        private bool gameCaptureStarted;
        private bool capturing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // A live instance already owns capture for this process.
            if (activeInstance != null)
                return;

            if (!IsActivationRequested())
                return;

            string directory = ResolveOutputDirectory();
            if (directory == null)
                return; // ResolveOutputDirectory already logged the single error.

            var host = new GameObject("PortableRuntimeV2MemorySnapshotDiagnostics");
            host.SetActive(false);

            var diagnostics = host.AddComponent<PortableRuntimeV2MemorySnapshotDiagnostics>();
            diagnostics.outputDirectory = directory;
            diagnostics.menuSnapshotPath = Path.Combine(directory, MenuSnapshotFileName);
            diagnostics.gameSnapshotPath = Path.Combine(directory, GameSnapshotFileName);

            UnityEngine.Object.DontDestroyOnLoad(host);
            host.SetActive(true);
        }

        /// <summary>
        /// True only for an explicit DFU_MEMORY_SNAPSHOT=1 request. Off by
        /// default; a missing, empty, other, or unreadable value is off.
        /// </summary>
        public static bool IsActivationRequested()
        {
            string value;
            try
            {
                value = Environment.GetEnvironmentVariable(ActivationEnvironmentVariable);
            }
            catch (Exception)
            {
                return false;
            }

            return value != null && value.Trim() == ActivationValue;
        }

        /// <summary>
        /// Validates DFU_MEMORY_SNAPSHOT_DIR. Returns null after logging one
        /// error when the value is missing, not absolute, or not an existing
        /// directory. Never creates or writes anything.
        /// </summary>
        public static string ResolveOutputDirectory()
        {
            string value;
            try
            {
                value = Environment.GetEnvironmentVariable(OutputDirectoryEnvironmentVariable);
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + " error=output-directory-unreadable reason=" + e.GetType().Name);
                return null;
            }

            if (value == null || value.Trim().Length == 0)
            {
                Debug.LogError(LogPrefix + " error=output-directory-missing variable=" + OutputDirectoryEnvironmentVariable);
                return null;
            }

            string directory = value.Trim();
            bool rooted;
            try
            {
                rooted = Path.IsPathRooted(directory);
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + " error=output-directory-invalid reason=" + e.GetType().Name);
                return null;
            }

            if (!rooted)
            {
                Debug.LogError(LogPrefix + " error=output-directory-not-absolute path=" + directory);
                return null;
            }

            bool exists;
            try
            {
                exists = Directory.Exists(directory);
            }
            catch (Exception e)
            {
                Debug.LogError(LogPrefix + " error=output-directory-unreadable reason=" + e.GetType().Name);
                return null;
            }

            if (!exists)
            {
                Debug.LogError(LogPrefix + " error=output-directory-not-found path=" + directory);
                return null;
            }

            return directory;
        }

        private void Awake()
        {
            if (activeInstance != null && activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            activeInstance = this;

            ObserveScene(SceneManager.GetActiveScene().name, Time.realtimeSinceStartupAsDouble);

            Debug.Log(LogPrefix
                + " armed dir=" + outputDirectory
                + " menuDelay=" + MenuDelaySeconds.ToString("F0", CultureInfo.InvariantCulture)
                + " gameDelay=" + GameDelaySeconds.ToString("F0", CultureInfo.InvariantCulture)
                + " scene=" + SceneManager.GetActiveScene().name);
        }

        private void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            ObserveScene(SceneManager.GetActiveScene().name, now);

            // Strict serialisation: nothing new starts while a capture runs.
            if (capturing)
                return;

            if (!menuCaptureStarted && menuDueTime > 0.0 && now >= menuDueTime)
            {
                menuCaptureStarted = true;
                Capture("menu", menuSnapshotPath);
                return;
            }

            if (!gameCaptureStarted && gameDueTime > 0.0 && now >= gameDueTime)
            {
                gameCaptureStarted = true;
                Capture("game", gameSnapshotPath);
            }
        }

        private void OnDestroy()
        {
            if (activeInstance == this)
                activeInstance = null;
        }

        private void ObserveScene(string sceneName, double now)
        {
            if (!startupSceneSeen && sceneName == StartupSceneName)
            {
                startupSceneSeen = true;
                menuDueTime = now + MenuDelaySeconds;
            }

            if (!gameSceneSeen && sceneName == GameSceneName)
            {
                gameSceneSeen = true;
                gameDueTime = now + GameDelaySeconds;
            }
        }

        private void Capture(string label, string path)
        {
            capturing = true;

            Debug.Log(LogPrefix
                + " start name=" + label + ".snapshot"
                + " path=" + path
                + " scene=" + SceneManager.GetActiveScene().name
                + " t=" + Time.realtimeSinceStartup.ToString("F3", CultureInfo.InvariantCulture));

            try
            {
#pragma warning disable 618
                MemoryProfilerApi.TakeSnapshot(path, (snapshotPath, succeeded) => OnCaptureFinished(label, snapshotPath, succeeded));
#pragma warning restore 618
            }
            catch (Exception e)
            {
                capturing = false;
                Debug.LogError(LogPrefix
                    + " failure name=" + label + ".snapshot"
                    + " error=" + e.GetType().Name
                    + " message=" + e.Message);
            }
        }

        private void OnCaptureFinished(string label, string snapshotPath, bool succeeded)
        {
            capturing = false;

            if (!succeeded)
            {
                Debug.LogError(LogPrefix
                    + " failure name=" + label + ".snapshot"
                    + " path=" + (snapshotPath ?? "<null>")
                    + " t=" + Time.realtimeSinceStartup.ToString("F3", CultureInfo.InvariantCulture));
                return;
            }

            Debug.Log(LogPrefix
                + " complete name=" + label + ".snapshot"
                + " path=" + (snapshotPath ?? "<null>")
                + " t=" + Time.realtimeSinceStartup.ToString("F3", CultureInfo.InvariantCulture));
        }
    }
}
