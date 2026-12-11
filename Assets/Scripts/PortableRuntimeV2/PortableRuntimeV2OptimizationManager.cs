#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_OPTIMIZATION_MANAGER_DIAGNOSTIC
using System;
using System.Collections.Generic;
using System.Globalization;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Temporary, build-gated controller menu for the existing bounded runtime
    /// cooker POCs. It never starts a job without an explicit selection.
    ///
    /// Page layout rules ():
    /// 1. Interactive rows are laid out first; every text block below them is
    ///    measured with GUIStyle.CalcHeight for the exact body width instead of
    ///    using hand-tuned rectangles, so nothing is clipped top or bottom.
    /// 2. A page whose measured text stack exceeds the body area becomes a
    ///    scroll view rather than silently cutting the last lines.
    /// 3. Exactly one authoritative status line is drawn on every page, and a
    ///    bounded timestamped activity log records what happened during the
    ///    current run. Both are cleared by the start of each run.
    /// </summary>
    [DefaultExecutionOrder(-31800)]
    public sealed partial class PortableRuntimeV2OptimizationManager : MonoBehaviour
    {
        private enum Page
        {
            Main,
            TextureActions,
            TextureDetails,
            TexturePrepareConfirm,
            ArrayActions,
            FarActions,
            FarRangeActions,
            CacheDetails,
            OptimizationSettings,
            JobStatus,
            ArrayFreshActions,
            ConfirmFreshArray,
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            FpsDiagnostics,
#endif
        }

        private const int BaseWidth = 640;
        private const int BaseHeight = 480;
        private const float NavigationThreshold = 0.58f;
        private const float NavigationRepeatSeconds = 0.22f;
        private const float LogScrollPixelsPerSecond = 520f;
        // 640x480 body geometry. Every page derives from these values.
        private const float PanelLeft = 18f;
        private const float PanelTop = 14f;
        private const float PanelWidth = 604f;
        private const float PanelHeight = 452f;
        private const float HeaderLeft = 38f;
        private const float HeaderTop = 17f;
        private const float HeaderWidth = 565f;
        private const float HeaderHeight = 30f;
        private const float BodyLeft = 42f;
        private const float BodyWidth = 548f;
        private const float BodyTop = 54f;
        private const float StatusLeft = 38f;
        private const float StatusTop = 412f;
        private const float StatusWidth = 565f;
        private const float StatusHeight = 18f;
        private const float FooterTop = 432f;
        private const float FooterHeight = 24f;
        private const float JournalRowHeight = 20f;
        private const float BlockGap = 5f;
        private const int MaximumActivityLines = 10;
        // Growth of the D-pad/axis navigation: the R36S loader delivers the
        // GO-Super D-pad as Unity joystick buttons 16-19. Other Android pads
        // commonly deliver arrow keys.
        private const KeyCode DpadUp = KeyCode.JoystickButton16;
        private const KeyCode DpadDown = KeyCode.JoystickButton17;
        private const KeyCode DpadLeft = KeyCode.JoystickButton18;
        private const KeyCode DpadRight = KeyCode.JoystickButton19;
        private static PortableRuntimeV2OptimizationManager instance;

        /// <summary>
        /// True while this diagnostic menu owns startup rendering and input.
        /// Stock Daggerfall UI and input entry points use this gate while
        /// keeping their MonoBehaviours enabled so normal startup
        /// initialization still completes.
        /// </summary>
        public static bool OwnsStartupInterface
        {
            get { return instance != null && instance.visible; }
        }

        private Page page = Page.Main;
        private Page jobReturnPage = Page.Main;
        private int selectedRow;
        private string texturePreset = "medium";
        private string textureBlock = "8x8";
        private bool textureSelectionLoaded;
        private bool textureSelectionInitialized;
        private bool mainTextureSelectionSynced;
        private string textureCommittedSummary = "unknown";
        private string texturePreflightDetail = string.Empty;
        private bool texturePreflightAlreadyPrepared;
        private bool visible = true;
        private bool returnToStartupWindowOnClose;
        private bool pausedByManager;
        private bool pendingContinue;
        private bool waitingForInputRelease;
        private bool jobWasActive;
        private bool pendingJobResult;
        private IUserInterfaceWindow startupWindow;
        private float nextNavigationTime;
        private Vector2 detailScroll;
        private string uiNotice = string.Empty;
        private bool followJournal = true, showJobDetails;
        private string displayedJournal = string.Empty;
        private int displayedVersion = -1, displayedDropped;
        private float journalHeight, journalMaximum;
        private GUIStyle journalStyle;
        private string[] journalRows = new string[0];
        private string cachedJobDetails;
        private double nextJobDetailsRefresh;
#if UNITY_EDITOR
        private static PortableRuntimeV2RuntimeCookerPoc.JobStatus? editorPreviewStatus;
        private static string editorPreviewJournal;
#endif

        // Bounded, timestamped activity log for the current run. It is the only
        // place where past events are described; the status strip holds exactly
        // one current fact.
        private readonly List<string> activity = new List<string>(MaximumActivityLines);
        private double activityEpoch;
        private string lastActivitySignature = string.Empty;

        // Rects of the interactive rows drawn by the last OnGUI pass. Navigation
        // resolves against what is actually on screen instead of page constants.
        private readonly List<Rect> interactiveRects = new List<Rect>();

        private static string displayedJobSource = "poc";
        private string cacheDetails = string.Empty;
        private ClimateBases farRangeClimate = ClimateBases.Temperate;
        private ClimateSeason farRangeSeason = ClimateSeason.Summer;
        private WindowStyle farRangeWindowStyle = WindowStyle.Day;
        private int farRangeStartIndex;
        private int farRangeBatchSize = 16;
        private int farRangeInventoryCount = -1;
        private string farRangeInventoryError;

        private GUIStyle titleStyle;
        private GUIStyle rowStyle;
        private GUIStyle selectedRowStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle detailStyle;
        private GUIStyle singleLineStyle;

        /// <summary>Style index for the measured text stacks.</summary>
        private const int StyleBody = 0;
        private const int StyleSmall = 1;
        private const int StyleSingleLine = 2;
        private const int StyleDetail = 3;

        private struct TextBlock
        {
            public string Text;
            public int Style;
            public float GapBefore;

            public static TextBlock Body(string text)
            {
                return new TextBlock { Text = text, Style = StyleBody, GapBefore = BlockGap };
            }

            public static TextBlock Small(string text)
            {
                return new TextBlock { Text = text, Style = StyleSmall, GapBefore = BlockGap };
            }

            public static TextBlock Single(string text)
            {
                return new TextBlock { Text = text, Style = StyleSingleLine, GapBefore = BlockGap };
            }

            public static TextBlock Wide(string text)
            {
                return new TextBlock { Text = text, Style = StyleDetail, GapBefore = BlockGap };
            }

            public TextBlock First()
            {
                return new TextBlock { Text = Text, Style = Style, GapBefore = 0f };
            }
        }

#if UNITY_EDITOR
        public static void ContinueForEditorValidation()
        {
            if (instance != null)
                instance.ContinueToOriginalStartScreen();
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Optimization Manager/Open from Setup Wizard")]
        private static void OpenEditorValidationMenu()
        {
            ShowForEditorValidation();
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Optimization Manager/Continue To Game")]
        private static void ContinueToGameValidationMenu()
        {
            ContinueForEditorValidation();
        }

        [UnityEditor.MenuItem("Daggerfall Tools/Portable Runtime V2/Optimization Manager/Log UI Ownership")]
        private static void LogEditorUiOwnership()
        {
            DaggerfallUI ui = DaggerfallUI.HasInstance ? DaggerfallUI.Instance : null;
            InputManager inputManager = UnityEngine.Object.FindObjectOfType<InputManager>();
            DaggerfallWorkshop.Game.UserInterface.IUserInterfaceWindow topWindow =
                ui != null ? ui.UserInterfaceManager.TopWindow : null;
            Debug.Log("[OptimizationManagerValidation] manager=" + (instance != null) +
                "; daggerfallUiEnabled=" + (ui != null && ui.enabled) +
                "; inputManagerEnabled=" + (inputManager != null && inputManager.enabled) +
                "; controllerEnabled=" + (inputManager != null && inputManager.EnableController) +
                "; topWindow=" + (topWindow != null ? topWindow.GetType().Name : "<none>"));
        }
#endif

#if UNITY_EDITOR
        /// <summary>Manual Editor-only entry point used to validate the overlay in Play Mode.</summary>
        public static void ShowForEditorValidation()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Enter Play Mode with the startup wizard open before opening the manager.");
            OpenFromStartupWizard();
        }
#endif

        public static void OpenFromStartupWizard()
        {
            if (instance == null)
                EnsureInstance();

            DaggerfallUI ui = DaggerfallUI.HasInstance ? DaggerfallUI.Instance : null;
            instance.startupWindow = ui != null && ui.UserInterfaceManager != null
                ? ui.UserInterfaceManager.TopWindow
                : null;

            instance.visible = true;
            instance.pendingContinue = false;
            instance.waitingForInputRelease = true;
            instance.returnToStartupWindowOnClose = true;
            instance.page = Page.Main;
            instance.selectedRow = 0;
            instance.detailScroll = Vector2.zero;
            instance.uiNotice = string.Empty;
            instance.ResetActivity("menu opened");
        }

        /// <summary>
        /// Opens the manager over normal gameplay. Returns false when the
        /// current state must keep the button as ordinary input: no game, a
        /// window already on top (pause menu, inventory, OSK owner), or no UI.
        /// Returns true when the menu is (or already was) visible, so the
        /// service chord is consumed instead of reaching gameplay.
        /// </summary>
        [Preserve]
        public static bool OpenFromGameplay()
        {
            if (!Application.isPlaying)
                return false;

            DaggerfallUI ui = DaggerfallUI.HasInstance ? DaggerfallUI.Instance : null;
            if (ui == null || ui.UserInterfaceManager == null)
                return false;
            if (instance != null && instance.visible)
            {
                /* Same chord closes it: the menu behaves like every other
                 * DFU window instead of swallowing the second press. */
                instance.ContinueToOriginalStartScreen();
                return true;
            }
            /* The HUD lives at the bottom of the window stack, so TopWindow is
             * never null during gameplay; only a real window on top must block
             * the menu. Mirrors UserInterfaceManager.RemoveWindow's own HUD
             * exemption. */
            IUserInterfaceWindow top = ui.UserInterfaceManager.TopWindow;
            if (top != null &&
                !(top is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                return false;

            EnsureInstance();
            instance.startupWindow = null;
            instance.visible = true;
            instance.pendingContinue = false;
            instance.waitingForInputRelease = true;
            instance.returnToStartupWindowOnClose = false;
            instance.page = Page.Main;
            instance.selectedRow = 0;
            instance.detailScroll = Vector2.zero;
            instance.uiNotice = string.Empty;
            instance.ResetActivity("menu opened from gameplay");

            /* Freeze the world while the menu owns input. The pause menu is a
             * DFU window and is already refused above, so this cannot fight an
             * owner pause; the previous value is restored on every close path. */
            GameManager gameManager = GameManager.Instance;
            if (gameManager != null && !GameManager.IsGamePaused)
            {
                instance.pausedByManager = true;
                gameManager.PauseGame(true);
            }

            PortableRuntimeV2FarAudit.Enable();
            return true;
        }

        private static void EnsureInstance()
        {
            if (instance != null)
                return;

            GameObject host = new GameObject("PortableRuntimeV2.OptimizationManagerDiagnostic");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2OptimizationManager>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            visible = false;
            page = Page.Main;
            selectedRow = 0;
            activityEpoch = Time.realtimeSinceStartupAsDouble;
        }

        private void Update()
        {
            PortableRuntimeV2FarAudit.Tick();

            if (!visible)
            {
                if (pausedByManager)
                {
                    pausedByManager = false;
                    GameManager gameManager = GameManager.Instance;
                    if (gameManager != null)
                        gameManager.PauseGame(false);
                }
                return;
            }

            SampleJobActivity();

            // A finished job keeps a "Current job" row until the owner opens it:
            // the result must not vanish while they are elsewhere.
            bool jobActive = IsJobActive(GetDisplayedJobStatus());
            if (jobActive)
                pendingJobResult = false;
            else if (jobWasActive && page != Page.JobStatus)
                pendingJobResult = true;
            else if (page == Page.JobStatus)
                pendingJobResult = false;
            jobWasActive = jobActive;

            if (pendingContinue)
            {
                if (!AnyMenuControlHeld())
                    ContinueToOriginalStartScreen();
                return;
            }

            if (waitingForInputRelease)
            {
                if (!AnyMenuControlHeld())
                    waitingForInputRelease = false;
                return;
            }

            if (page == Page.JobStatus && (ReadMenuKeyDown(KeyCode.Tab) || ReadMenuKeyDown(KeyCode.JoystickButton2)))
            { showJobDetails = !showJobDetails; displayedVersion = -1; }
            ReadNavigation();
            ReadLogScroll();
        }

        private void OnDestroy()
        {
            if (pausedByManager)
            {
                pausedByManager = false;
                GameManager gameManager = GameManager.Instance;
                if (gameManager != null)
                    gameManager.PauseGame(false);
            }
            if (instance == this)
                instance = null;
        }

        private void OnGUI()
        {
            if (!visible)
                return;

            if (Event.current.type == EventType.KeyDown || Event.current.type == EventType.KeyUp)
            { Event.current.Use(); return; }
            EnsureStyles();
            float scale = Mathf.Min(Screen.width / (float)BaseWidth, Screen.height / (float)BaseHeight);
            if (scale <= 0f)
                scale = 1f;
            float offsetX = (Screen.width - BaseWidth * scale) * 0.5f;
            float offsetY = (Screen.height - BaseHeight * scale) * 0.5f;
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(offsetX, offsetY, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
            // Lower IMGUI depth draws later and therefore above the stock
            // Daggerfall startup window if it is already queued for a repaint.
            GUI.depth = -10000;

            GUI.color = new Color(0.015f, 0.025f, 0.035f, 0.97f);
            GUI.DrawTexture(new Rect(0f, 0f, BaseWidth, BaseHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Box(new Rect(PanelLeft, PanelTop, PanelWidth, PanelHeight), GUIContent.none);

            interactiveRects.Clear();
            DrawHeader();
            switch (page)
            {
                case Page.Main:
                    DrawMainPage();
                    break;
                case Page.TextureActions:
                    DrawTexturePage();
                    break;
                case Page.TextureDetails:
                    DrawTextureDetailsPage();
                    break;
                case Page.TexturePrepareConfirm:
                    DrawTexturePrepareConfirmPage();
                    break;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                case Page.FpsDiagnostics: DrawFpsDiagnostics(); break;
#endif
                case Page.ArrayActions:
                    DrawActionsPage(false);
                    break;
                case Page.FarActions:
                    DrawActionsPage(true);
                    break;
                case Page.FarRangeActions:
                    DrawFarRangeActionsPage();
                    break;
                case Page.CacheDetails:
                    DrawCachePage();
                    break;
                case Page.OptimizationSettings:
                    DrawOptimizationSettingsPage();
                    break;
                case Page.ArrayFreshActions:
                case Page.ConfirmFreshArray:
                    DrawArrayFreshPage();
                    break;
                case Page.JobStatus:
                    DrawJobPage();
                    break;
            }

            if (page != Page.JobStatus)
                DrawStatusStrip();
            DrawFooterHint();
            if (pendingContinue)
                GUI.Label(new Rect(190f, 400f, 310f, 26f), "Release the controls to return to setup.", selectedRowStyle);

            ConsumeCompetingGuiInput();
            GUI.matrix = oldMatrix;
            GUI.depth = oldDepth;
            GUI.color = oldColor;
        }

        private static void ConsumeCompetingGuiInput()
        {
            Event current = Event.current;
            if (current == null)
                return;

            switch (current.type)
            {
                case EventType.MouseDown:
                case EventType.MouseUp:
                case EventType.MouseDrag:
                case EventType.MouseMove:
                case EventType.ContextClick:
                case EventType.KeyDown:
                case EventType.KeyUp:
                case EventType.ValidateCommand:
                case EventType.ExecuteCommand:
                    current.Use();
                    break;
            }
        }

        private void DrawHeader()
        {
            GUI.Label(new Rect(HeaderLeft, HeaderTop, HeaderWidth - 200f, HeaderHeight), GetPageHeading(), titleStyle);
            DrawHeaderIndicators(HeaderLeft + HeaderWidth - 196f);
        }

        /// <summary>
        /// Three persistent state lamps on the right of the heading: ASTC, ARRAY
        /// and FAR. Green means the subsystem is enabled, red means stock.
        /// The FAR lamp reports the measured result of the loaded location, not
        /// the stored preference, so it cannot stay green over stock geometry.
        /// </summary>
        private void DrawHeaderIndicators(float x)
        {
            DrawHeaderIndicator(ref x, "ASTC", PortableRuntimeV2DeviceOptimizationSettings.AstcTexturesEnabled);
            DrawHeaderIndicator(ref x, "ARRAY", PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled);
            DrawHeaderIndicator(ref x, "FAR", GetFarIndicatorColor());
        }

        private static Color GetFarIndicatorColor()
        {
            Color enabledGreen = new Color(0.18f, 0.80f, 0.33f, 1f);
            Color disabledRed = new Color(0.86f, 0.26f, 0.21f, 1f);
            if (!PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled)
                return disabledRed;
            switch (PortableRuntimeV2FarHealth.State)
            {
                case PortableRuntimeV2FarHealthState.Ok:
                    return enabledGreen;
                case PortableRuntimeV2FarHealthState.Building:
                    return new Color(0.90f, 0.72f, 0.18f, 1f);
                case PortableRuntimeV2FarHealthState.Degraded:
                    return new Color(0.94f, 0.52f, 0.14f, 1f);
                case PortableRuntimeV2FarHealthState.NoData:
                    return disabledRed;
                default:
                    return new Color(0.62f, 0.62f, 0.62f, 1f);
            }
        }

        private void DrawHeaderIndicator(ref float x, string label, bool enabled)
        {
            DrawHeaderIndicator(ref x, label, enabled
                ? new Color(0.18f, 0.80f, 0.33f, 1f)
                : new Color(0.86f, 0.26f, 0.21f, 1f));
        }

        private void DrawHeaderIndicator(ref float x, string label, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, HeaderTop + 10f, 9f, 9f), Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(x + 12f, HeaderTop + 1f, 54f, 24f), label, singleLineStyle);
            x += 62f;
        }

        private string GetPageHeading()
        {
            switch (page)
            {
                case Page.ArrayActions: return "Device Array preparation";
                case Page.TextureActions: return "ASTC texture preparation";
                case Page.TextureDetails: return "ASTC texture details";
                case Page.TexturePrepareConfirm: return "Confirm texture rebuild";
                case Page.FarActions: return "FAR shared-cache preparation";
                case Page.FarRangeActions: return "FAR condition range";
                case Page.CacheDetails: return "Persistent cache";
                case Page.OptimizationSettings:
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                    return "Exterior Array source selector";
#else
                    return "Optimization settings";
#endif
                case Page.ArrayFreshActions: return "Fresh Array generation";
                case Page.ConfirmFreshArray: return "Confirm fresh Array generation";
                case Page.JobStatus:
                    {
                        PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
                        if (status.IsPrepareAll)
                        {
                            PortableRuntimeV2TextureCookJob.PrepareAllStatus all =
                                PortableRuntimeV2TextureCookJob.GetPrepareAllStatus();
                            string stage = !string.IsNullOrEmpty(all.Stage) ? all.Stage : status.Kind;
                            return "Prepare all · " + PrepareAllStageLabel(stage);
                        }
                        string kind = string.IsNullOrEmpty(status.Kind) ? "job" : status.Kind;
                        return kind + " · " + (status.Operation ?? string.Empty);
                    }
                default: return "Optimization Manager";
            }
        }

        private void DrawFooterHint()        {
            string hint;
            if (page == Page.JobStatus || page == Page.CacheDetails)
                hint = "Left/Right: buttons   A: select   B: back   R-stick: scroll";
            else
                hint = "Up/Down: select   A: change/select   B: back";
            GUI.Label(new Rect(StatusLeft, FooterTop, StatusWidth, FooterHeight), hint, smallStyle);
        }

        // ---------------------------------------------------------------- status

        /// <summary>
        /// The single authoritative status line. A running job always wins;
        /// otherwise the most recent explicit action result is shown, and only
        /// then the last finished outcome. uiNotice never coexists with a job
        /// line because every start clears it.
        /// </summary>
        private void DrawStatusStrip()
        {
            string line = BuildStatusLine();
            Rect rect = new Rect(StatusLeft, StatusTop, StatusWidth, StatusHeight);
            GUI.color = new Color(0.10f, 0.14f, 0.17f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 6f, rect.y, rect.width - 12f, rect.height),
                ClipForStatusLine(line, 96), singleLineStyle);
        }

        private string BuildStatusLine()
        {
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
            if (IsJobActive(status))
                return DescribeJobState(status);
            if (!string.IsNullOrEmpty(uiNotice))
                return uiNotice;
            if (!string.IsNullOrEmpty(status.Outcome) && status.Outcome != "idle")
                return "Last " + status.Kind + " " + status.Operation + ": " + status.Outcome +
                    (string.IsNullOrEmpty(status.Details) ? string.Empty : " · " + status.Details);
            return "Idle · no job has run in this session";
        }

        private static bool IsJobActive(PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            return status.IsRunning || status.IsPaused;
        }

        private static string PrepareAllStageLabel(string stage)
        {
            switch (stage)
            {
                case "textures": return "ASTC";
                case "array": return "Array";
                case "far": return "FAR";
                case "complete": return "Complete";
                default: return string.IsNullOrEmpty(stage) ? "Prepare" : stage;
            }
        }

        private static string DescribeJobState(PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            string elapsed = status.ElapsedSeconds > 0d ? " · " + FormatDuration(status.ElapsedSeconds) : string.Empty;
            if (status.IsPrepareAll)
            {
                PortableRuntimeV2TextureCookJob.PrepareAllStatus all =
                    PortableRuntimeV2TextureCookJob.GetPrepareAllStatus();
                string stage = !string.IsNullOrEmpty(all.Stage) ? all.Stage : status.Kind;
                string label = PrepareAllStageLabel(stage);
                return "Prepare all · " + label + elapsed;
            }
            string what = (string.IsNullOrEmpty(status.Kind) ? "job" : status.Kind) + " " +
                (status.Operation ?? string.Empty);
            string state = status.CancelRequested ? "cancelling at safe checkpoint"
                : status.IsPaused ? "paused · resume available"
                : status.PauseRequested ? "pausing at safe checkpoint"
                : string.IsNullOrEmpty(status.CurrentStage) ? "running" : status.CurrentStage;
            if (status.Kind == "texture" && string.Equals(state, "textures", StringComparison.Ordinal))
                state = "encoding";
            return what + ": " + state + elapsed;
        }

        private void ResetActivity(string reason)
        {
            activity.Clear();
            activityEpoch = Time.realtimeSinceStartupAsDouble;
            lastActivitySignature = string.Empty;
            PushActivity(reason);
        }

        private void PushActivity(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            double elapsed = Time.realtimeSinceStartupAsDouble - activityEpoch;
            if (elapsed < 0d || double.IsNaN(elapsed) || double.IsInfinity(elapsed))
                elapsed = 0d;
            int seconds = (int)elapsed;
            string stamped = (seconds / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                (seconds % 60).ToString("00", CultureInfo.InvariantCulture) + " " + message;
            if (activity.Count > 0 && string.Equals(activity[activity.Count - 1], stamped, StringComparison.Ordinal))
                return;
            activity.Add(stamped);
            while (activity.Count > MaximumActivityLines)
                activity.RemoveAt(0);
        }

        /// <summary>
        /// Detects job lifecycle transitions and records them once. This is what
        /// makes the log readable: one line per state change, never a per-frame
        /// echo of the same fact.
        /// </summary>
        private void SampleJobActivity()
        {
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
            string signature = (status.IsRunning ? "run" : "idle") + "|" +
                (status.IsPaused ? "paused" : "") + "|" +
                (status.Outcome ?? string.Empty) + "|" +
                (status.CurrentStage ?? string.Empty) + "|" +
                (status.Verdict ?? string.Empty);
            if (string.Equals(signature, lastActivitySignature, StringComparison.Ordinal))
                return;
            bool firstSample = lastActivitySignature.Length == 0;
            lastActivitySignature = signature;
            if (firstSample)
                return;
            if (IsJobActive(status))
            {
                PushActivity((status.IsPaused ? "paused: " : "stage: ") + status.CurrentStage +
                    (string.IsNullOrEmpty(status.CurrentResource) ? string.Empty : " · " + status.CurrentResource));
                return;
            }
            if (!string.IsNullOrEmpty(status.Outcome) && status.Outcome != "idle" && status.Outcome != "running")
                PushActivity("finished " + status.Outcome +
                    (string.IsNullOrEmpty(status.Verdict) ? string.Empty : " [" + status.Verdict + "]") +
                    (string.IsNullOrEmpty(status.Details) ? string.Empty : " · " + status.Details));
        }

        private static PortableRuntimeV2RuntimeCookerPoc.JobStatus GetDisplayedJobStatus()
        {
#if UNITY_EDITOR
            if (editorPreviewStatus.HasValue) return editorPreviewStatus.Value;
#endif
            PortableRuntimeV2TextureCookJob.Status texture = PortableRuntimeV2TextureCookJob.GetStatus();
            if (texture.IsRunning || PortableRuntimeV2TextureCookJob.IsPreparingAll ||
                PortableRuntimeV2TextureCookJob.CanResume)
            {
                displayedJobSource = "texture";
                return PortableRuntimeV2TextureCookJob.GetUiJobStatus();
            }
            // Keep showing the texture job's final receipt instead of falling
            // back to the idle Array/FAR status (which reads 0/0).
            if (displayedJobSource == "texture" && !string.IsNullOrEmpty(texture.Outcome))
                return PortableRuntimeV2TextureCookJob.GetUiJobStatus();
            return PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
        }

        // --------------------------------------------------------------- layout

        private GUIStyle StyleOf(int index)
        {
            switch (index)
            {
                case StyleSmall: return smallStyle;
                case StyleSingleLine: return singleLineStyle;
                case StyleDetail: return detailStyle;
                default: return bodyStyle;
            }
        }

        private static float MeasureText(GUIStyle style, string text, float width)
        {
            if (style == null || string.IsNullOrEmpty(text))
                return 0f;
            float measured = style.CalcHeight(new GUIContent(text), width);
            // A label that exactly fits its measured height can still be clipped
            // by a pixel of rounding, so keep one text-size of headroom.
            return Mathf.Max(style.fontSize + 6f, measured);
        }

        /// <summary>
        /// Conservative stack height used by the 640x480 layout contract. Page
        /// blocks are stacked, so an over-estimate can only push content down;
        /// proving the estimated stack fits therefore proves the measured stack
        /// fits without clipping or scrolling.
        /// </summary>
        internal static float EstimateStackHeight(string text, float width, int fontSize)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            int charsPerLine = Mathf.Max(8, Mathf.FloorToInt(width / (fontSize * 0.60f)));
            string[] paragraphs = text.Split('\n');
            int lines = 0;
            for (int i = 0; i < paragraphs.Length; i++)
                lines += Mathf.Max(1, Mathf.CeilToInt(paragraphs[i].Length / (float)charsPerLine));
            return Mathf.Max(fontSize + 6f, lines * fontSize * 1.45f);
        }

        private static float EstimateStackHeight(TextBlock[] blocks, float width)
        {
            float total = 0f;
            for (int i = 0; i < blocks.Length; i++)
            {
                int fontSize = blocks[i].Style == StyleDetail ? 14 : blocks[i].Style == StyleSingleLine ? 14 : 15;
                total += EstimateStackHeight(blocks[i].Text, width, fontSize);
                if (i > 0)
                    total += blocks[i].GapBefore;
            }
            return total;
        }

        /// <summary>
        /// Draws a measured stack of text blocks. When the measured content does
        /// not fit the body area it becomes a scroll view, so a longer receipt
        /// can never be silently clipped.
        /// </summary>
        private void DrawTextStack(TextBlock[] blocks, float top, float bottom)
        {
            if (blocks == null || blocks.Length == 0)
                return;
            float available = Mathf.Max(0f, bottom - top);
            float[] heights = new float[blocks.Length];
            float total = 0f;
            for (int i = 0; i < blocks.Length; i++)
            {
                heights[i] = MeasureText(StyleOf(blocks[i].Style), blocks[i].Text, BodyWidth);
                total += heights[i] + (i == 0 ? 0f : blocks[i].GapBefore);
            }
            if (total <= available)
            {
                float y = top;
                for (int i = 0; i < blocks.Length; i++)
                {
                    if (i > 0)
                        y += blocks[i].GapBefore;
                    if (heights[i] > 0f)
                        GUI.Label(new Rect(BodyLeft, y, BodyWidth, heights[i]), blocks[i].Text, StyleOf(blocks[i].Style));
                    y += heights[i];
                }
                return;
            }
            Rect view = new Rect(BodyLeft, top, BodyWidth, available);
            Rect content = new Rect(0f, 0f, BodyWidth - 18f, total);
            detailScroll = GUI.BeginScrollView(view, detailScroll, content);
            float cursor = 0f;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (i > 0)
                    cursor += blocks[i].GapBefore;
                if (heights[i] > 0f)
                    GUI.Label(new Rect(0f, cursor, BodyWidth - 18f, heights[i]), blocks[i].Text, StyleOf(blocks[i].Style));
                cursor += heights[i];
            }
            GUI.EndScrollView();
        }

        /// <summary>Bottom edge of the measured body area shared by all pages.</summary>
        private const float BodyBottom = StatusTop - 4f;

        private static Rect GetPanelRect()
        {
            return new Rect(PanelLeft, PanelTop, PanelWidth, PanelHeight);
        }

        internal static bool IsInsideManagerPanel(Rect rect)
        {
            Rect panel = GetPanelRect();
            return rect.xMin >= panel.xMin && rect.yMin >= panel.yMin &&
                rect.xMax <= panel.xMax && rect.yMax <= panel.yMax;
        }

        private static bool RectsOverlap(Rect first, Rect second)
        {
            return first.Overlaps(second);
        }

        private static Rect GetRowsBounds(float x, float y, float width, float rowHeight, int count)
        {
            return new Rect(x, y, width, count <= 0 ? 0f : rowHeight * (count - 1) + rowHeight - 2f);
        }

        private void DrawRows(string[] rows, float x, float y, float width, float rowHeight)
        {
            if (rows == null || rows.Length == 0)
                return;
            selectedRow = Mathf.Clamp(selectedRow, 0, rows.Length - 1);
            for (int i = 0; i < rows.Length; i++)
            {
                Rect rect = new Rect(x, y + i * rowHeight, width, rowHeight - 2f);
                interactiveRects.Add(rect);
                if (i == selectedRow)
                {
                    GUI.color = new Color(0.08f, 0.28f, 0.30f, 0.95f);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(rect.x + 10f, rect.y, rect.width - 18f, rect.height), "> " + rows[i], selectedRowStyle);
                }
                else
                {
                    GUI.Label(new Rect(rect.x + 18f, rect.y, rect.width - 24f, rect.height), rows[i], rowStyle);
                }
            }
        }

        private int DisplayedDetailBlocks
        {
            get
            {
                return pendingDetailBlocks >= 0
                    ? pendingDetailBlocks
                    : PortableRuntimeV2DeviceOptimizationSettings.FarDetailBlockBudget;
            }
        }

        /// <summary>
        /// Track and knob for the FAR boundary, drawn inside the existing row so
        /// the page keeps the exact row count the layout contract asserts.
        /// </summary>
        private void DrawFarDistanceSlider()
        {
            const float trackLeft = 330f;
            float rowY = BodyTop + SettingsRowFarDistance * 30f;
            float trackX = BodyLeft + trackLeft;
            float trackWidth = BodyWidth - trackLeft - 12f;
            if (trackWidth < 60f)
                return;
            float span = PortableRuntimeV2DeviceOptimizationSettings.MaxFarDetailBlockBudget -
                         PortableRuntimeV2DeviceOptimizationSettings.MinFarDetailBlockBudget;
            float fraction = span <= 0f
                ? 0f
                : Mathf.Clamp01((DisplayedDetailBlocks -
                                 PortableRuntimeV2DeviceOptimizationSettings.MinFarDetailBlockBudget) / span);
            Rect track = new Rect(trackX, rowY + 10f, trackWidth, 8f);
            GUI.color = new Color(0.11f, 0.16f, 0.19f);
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            GUI.color = new Color(0.16f, 0.72f, 0.51f);
            GUI.DrawTexture(new Rect(track.x, track.y, track.width * fraction, track.height),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
            float knobX = Mathf.Clamp(track.x + track.width * fraction - 5f,
                track.x - 5f, track.xMax - 5f);
            GUI.DrawTexture(new Rect(knobX, rowY + 6f, 10f, 16f), Texture2D.whiteTexture);
        }

        private bool IsFarDistanceSliderRow()
        {
            return page == Page.OptimizationSettings && selectedRow == SettingsRowFarDistance;
        }

        private void StepPendingFarDistance(int direction)
        {
            int current = pendingDetailBlocks >= 0
                ? pendingDetailBlocks
                : PortableRuntimeV2DeviceOptimizationSettings.FarDetailBlockBudget;
            int next = PortableRuntimeV2DeviceOptimizationSettings.NextFarDetailBlockBudgetFrom(current, direction);
            if (next == current)
                return;
            pendingDetailBlocks = next;
            uiNotice = "FAR detail blocks " + next + "; release to apply.";
        }

        private void CommitPendingFarDistance()
        {
            if (pendingDetailBlocks < 0)
                return;
            int value = pendingDetailBlocks;
            pendingDetailBlocks = -1;
            string error;
            if (PortableRuntimeV2DeviceOptimizationSettings.TrySetFarDetailBlockBudget(value, out error))
                uiNotice = "FAR detail blocks saved: the nearest " + value +
                    " RMB blocks keep stock detail, farther ones use the proxy.";
            else
                uiNotice = "Setting rejected: " + error;
        }

        // ------------------------------------------------------------ navigation

        // Only interactive controls participate. The journal has no focus node.
        private Rect GetControlRect(int row, int count)
        {
            if (row >= 0 && row < interactiveRects.Count && interactiveRects.Count == count)
                return interactiveRects[row];
            // First frame after a page change: fall back to the standard row
            // grid so navigation is never disabled while the layout settles.
            float height = 30f;
            return new Rect(BodyLeft, BodyTop + row * height, BodyWidth, height - 2f);
        }

        private bool IsControlEnabled(int row, PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            if (row < 0 || row >= GetCurrentRowCount()) return false;
            if (page == Page.JobStatus && IsJobActive(status))
            {
                if (row == 0) return !status.CancelRequested && (!status.PauseRequested || status.IsPaused);
                if (row == 1) return !status.CancelRequested;
            }
            if (page == Page.FarRangeActions && row >= 6 && row <= 7) return farRangeInventoryCount > 0;
            return true;
        }

        // Require overlap on the perpendicular axis: a horizontal row cannot
        // be traversed vertically, and a vertical menu cannot be traversed sideways.
        private static int ResolveSpatialFocus(Rect[] controls, bool[] enabled, int selected, int direction)
        {
            if (controls.Length == 0 || selected < 0 || selected >= controls.Length || direction == 0) return selected;
            Rect from = controls[selected];
            bool horizontal = Mathf.Abs(direction) == 2;
            int best = selected; float distance = float.MaxValue;
            for (int i = 0; i < controls.Length; i++)
            {
                if (i == selected || !enabled[i]) continue;
                Rect to = controls[i];
                bool aligned = horizontal ? to.yMin < from.yMax && to.yMax > from.yMin :
                    to.xMin < from.xMax && to.xMax > from.xMin;
                float delta = horizontal ? to.center.x - from.center.x : to.center.y - from.center.y;
                if (!aligned || (direction < 0 ? delta >= 0f : delta <= 0f)) continue;
                float primary = Mathf.Abs(delta);
                if (primary < distance) { distance = primary; best = i; }
            }
            return best;
        }

        private void ApplyNavigationDirection(int direction)
        {
            int count = GetCurrentRowCount();
            // Preserve selection on unavailable commands. Navigation can leave
            // them, but a status update must never silently choose another action.
            selectedRow = Mathf.Clamp(selectedRow, 0, count - 1);
            var rects = new Rect[count]; var enabled = new bool[count];
            var status = GetDisplayedJobStatus();
            for (int i = 0; i < count; i++) { rects[i] = GetControlRect(i, count); enabled[i] = IsControlEnabled(i, status); }
            selectedRow = ResolveSpatialFocus(rects, enabled, selectedRow, direction);
        }

        private int heldNavigationDirection;
        private bool ShouldRepeatNavigation(int direction, float now)
        {
            if (direction == 0) { heldNavigationDirection = 0; nextNavigationTime = 0f; return false; }
            if (direction != heldNavigationDirection)
            { heldNavigationDirection = direction; nextNavigationTime = now + NavigationRepeatSeconds; return true; }
            if (now < nextNavigationTime) return false;
            nextNavigationTime = now + NavigationRepeatSeconds;
            return true;
        }

        // ----------------------------------------------------------------- pages

        private void DrawMainPage()
        {
            if (!mainTextureSelectionSynced)
            {
                mainTextureSelectionSynced = true;
                SyncTextureSelectionFromDependency();
            }
            string[] rows = GetMainRows();
            DrawRows(rows, BodyLeft, BodyTop, BodyWidth, 30f);
            float rowsBottom = BodyTop + rows.Length * 30f + 4f;
            DrawTextStack(GetMainBlocks(), rowsBottom, BodyBottom);
        }

        private TextBlock[] GetMainBlocks()
        {
            List<TextBlock> blocks = new List<TextBlock>(5);
            blocks.Add(TextBlock.Body(GetMainDescription()).First());
            blocks.Add(TextBlock.Small(DescribeCurrentJobLine()).First());
            // No console on the root page: the full journal belongs to the
            // Current job page, which the owner can open deliberately.
            return blocks.ToArray();
        }

        private string DescribeCurrentJobLine()
        {
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
            if (!IsJobActive(status))
            {
                if (pendingJobResult)
                    return "Last job: " + status.Kind + " " + status.Operation + " " + status.Outcome +
                        " · open Current job for the result";
                string last = string.IsNullOrEmpty(status.Outcome) || status.Outcome == "idle"
                    ? "no job has run in this session"
                    : "last " + status.Kind + " " + status.Operation + " " + status.Outcome;
                return "Current job: none · " + last;
            }
            if (status.IsPrepareAll)
            {
                return "Current job: Prepare all · " +
                    (status.IsPaused ? "paused · open Current job to resume" : "open Current job for progress");
            }
            return "Current job: " + status.Kind + " " + status.Operation +
                (status.IsPaused ? " · paused · A resumes" : " · open Current job for progress");
        }

        private void DrawTexturePage()
        {
            if (!textureSelectionLoaded)
            {
                textureSelectionLoaded = true;
                SyncTextureSelectionFromDependency();
            }
            string[] rows =
            {
                "Prepare all world textures (" + texturePreset + " " + textureBlock + ")",
                "Verify texture pack",
                "Reload texture cache",
                "Texture details",
                "Quality preset: " + texturePreset,
                "Block size: " + textureBlock,
                "Back",
            };
            DrawRows(rows, BodyLeft, BodyTop, BodyWidth, 26f);
            float rowsBottom = BodyTop + rows.Length * 26f + 4f;
            DrawTextStack(GetTextureBlocks(), rowsBottom, BodyBottom);
        }

        private TextBlock[] GetTextureBlocks()
        {
            PortableRuntimeV2TextureCookJob.Status status = PortableRuntimeV2TextureCookJob.GetStatus();
            List<TextBlock> blocks = new List<TextBlock>(6);
            // Selected-row description first, then the committed identity and the
            // last verdict. The live phase/progress lives in the status strip.
            blocks.Add(TextBlock.Body(GetTextureActionDescription(selectedRow)).First());
            blocks.Add(TextBlock.Body(DescribeTextureState(status)).First());
            blocks.Add(TextBlock.Single("Committed pack: " + textureCommittedSummary).First());
            string verdict = BuildTextureVerdict(status);
            if (!string.IsNullOrEmpty(verdict))
                blocks.Add(TextBlock.Small(verdict));
            return blocks.ToArray();
        }

        private static string GetTextureActionDescription(int row)
        {
            switch (row)
            {
                case 0: return "Cook the packed ASTC texture cache for the chosen preset and block. The preflight reports when the committed pack already matches.";
                case 1: return "Check every committed record and hash. Nothing is cooked; the verdict is PASS or FAIL.";
                case 2: return "Re-read the committed pack index and report its records, generation and bytes.";
                case 3: return "Show the full generation hashes and the exact dependency record.";
                case 4: return "fast takes about 17 minutes for the full world; medium is 4-5x slower; thorough is expert-only.";
                case 5: return "8x8 medium is the qualified default; 6x6 uses more memory; 12x12 is experimental.";
                default: return "Return to the manager menu.";
            }
        }

        private static string DescribeTextureState(PortableRuntimeV2TextureCookJob.Status status)
        {
            PortableRuntimeV2TextureCookJob.PrepareAllStatus all =
                PortableRuntimeV2TextureCookJob.GetPrepareAllStatus();
            if (all.IsRunning)
                return "Prepare all running · stage " + all.Stage +
                    (string.IsNullOrEmpty(all.Details) ? string.Empty : " · " + all.Details);
            if (status.IsRunning)
                return "Running " + status.Operation + " · " + status.Stage + " · " +
                    status.Completed.ToString(CultureInfo.InvariantCulture) + "/" +
                    status.Total.ToString(CultureInfo.InvariantCulture) +
                    " · succeeded " + status.Succeeded + " skipped " + status.Skipped +
                    " failed " + status.Failed + " · " + status.Bytes + " B";
            if (status.Outcome == "paused")
                return "Paused at " + status.Completed + "/" + status.Total +
                    " · open Current job to resume from the staged records";
            if (string.IsNullOrEmpty(status.Outcome) || status.Outcome == "idle")
                return "No texture job has run in this session";
            return "Last " + status.Operation + " " + status.Outcome +
                (string.IsNullOrEmpty(status.Details) ? string.Empty : " · " + status.Details);
        }

        private static string BuildTextureVerdict(PortableRuntimeV2TextureCookJob.Status status)
        {
            if (string.IsNullOrEmpty(status.Verdict))
                return string.Empty;
            if (status.Operation == "verify")
                return "Verify: " + status.Verdict + " · " + status.Receipt;
            if (status.Operation == "reload")
                return "Reload: " + status.Verdict + " · " + status.Receipt;
            return status.Operation + ": " + status.Verdict + " · " + status.Receipt;
        }

        private void DrawTextureDetailsPage()
        {
            DrawRows(new[] { "Back" }, BodyLeft, 384f, BodyWidth, 24f);
            DrawTextStack(GetTextureDetailsBlocks(), BodyTop, 378f);
        }

        private TextBlock[] GetTextureDetailsBlocks()
        {
            PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                PortableRuntimeV2PreparationDependency.Load(PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
            List<TextBlock> blocks = new List<TextBlock>(10);
            blocks.Add(TextBlock.Body("Full generations and dependency record. The short hash on the preparation page is the first 12 characters of these values.").First());
            blocks.Add(TextBlock.Wide("Texture generation: " + (snapshot.TextureGeneration ?? "none")));
            blocks.Add(TextBlock.Wide("Array generation: " + (snapshot.ArrayGeneration ?? "none")));
            blocks.Add(TextBlock.Wide("Array source texture: " + (snapshot.ArraySourceTextureGeneration ?? "none")));
            blocks.Add(TextBlock.Wide("FAR generation: " + (snapshot.FarGeneration ?? "none")));
            blocks.Add(TextBlock.Wide("FAR source Array: " + (snapshot.FarSourceArrayGeneration ?? "none")));
            blocks.Add(TextBlock.Small("Plan: " + snapshot.TextureCount + " records · " +
                (snapshot.TexturePreset ?? "none") + " " + (snapshot.TextureBlock ?? "none") +
                " · scope " + (snapshot.TextureScope ?? "unrecorded") +
                " · variant " + (snapshot.TextureVariant ?? "unrecorded") +
                " · schema " + snapshot.Schema));
            blocks.Add(TextBlock.Small("State file: " + PortableRuntimeV2PreparationDependency.StateFileName +
                (string.IsNullOrEmpty(snapshot.Error) ? string.Empty : " · unreadable: " + snapshot.Error)));
            return blocks.ToArray();
        }

        private void DrawTexturePrepareConfirmPage()
        {
            DrawRows(new[] { "Start rebuild", "Cancel" }, BodyLeft, 360f, BodyWidth, 30f);
            List<TextBlock> blocks = new List<TextBlock>(4);
            blocks.Add(TextBlock.Body("A full texture cook rebuilds every selected record and replaces the committed generation only after the pack verifies.").First());
            blocks.Add(TextBlock.Small(texturePreflightAlreadyPrepared
                ? "This plan is already committed; nothing will be cooked."
                : texturePreflightDetail));
            blocks.Add(TextBlock.Small("The existing committed pack stays readable until the new one commits. Array and FAR then become stale and must be rebuilt for FAR to match."));
            DrawTextStack(blocks.ToArray(), BodyTop, 352f);
        }

        private void DrawActionsPage(bool far)
        {
            string[] rows = GetActionRows(far);
            DrawRows(rows, BodyLeft, BodyTop, BodyWidth, far ? 32f : 34f);
            float rowsBottom = BodyTop + rows.Length * (far ? 32f : 34f) + 4f;
            List<TextBlock> blocks = new List<TextBlock>(5);
            blocks.Add(TextBlock.Body(GetActionDescription(far)).First());
            blocks.Add(TextBlock.Small(DescribeJobStateShort()));
            if (!string.IsNullOrEmpty(uiNotice))
                blocks.Add(TextBlock.Small(uiNotice));
            DrawTextStack(blocks.ToArray(), rowsBottom, BodyBottom);
        }

        private static string DescribeJobStateShort()
        {
            PortableRuntimeV2TextureCookJob.Status texture = PortableRuntimeV2TextureCookJob.GetStatus();
            if (texture.IsRunning)
                return "Texture job active · " + texture.Completed + " / " + texture.Total;
            if (PortableRuntimeV2TextureCookJob.CanResume)
                return "Texture job paused at " + texture.Completed + " / " + texture.Total +
                    " · resume before starting another job";
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = PortableRuntimeV2RuntimeCookerPoc.GetJobStatus();
            if (IsJobActive(status))
                return "Cooker active · open Current job for progress";
            return "No job is active. A running job survives Back; use Pause or Cancel explicitly.";
        }

        private void DrawFarRangeActionsPage()
        {
            int previousStart = GetPreviousFarRangeStartIndex();
            int nextStart = GetNextFarRangeStartIndex();
            string[] rows =
            {
                "Climate: " + farRangeClimate,
                "Season: " + farRangeSeason,
                "Window style: " + farRangeWindowStyle,
                "Batch size: " + farRangeBatchSize,
                "Previous range [" + previousStart + "," + GetFarRangeEndIndex(previousStart) + ")",
                "Next range [" + nextStart + "," + GetFarRangeEndIndex(nextStart) + ")",
                "Prepare selected range",
                "Verify selected range",
                "Back to FAR cooker",
            };
            DrawRows(rows, 42f, 62f, 552f, 26f);
            float rowsBottom = 62f + rows.Length * 26f + 4f;
            List<TextBlock> blocks = new List<TextBlock>(5);
            blocks.Add(TextBlock.Small(farRangeInventoryCount > 0
                ? "Stable Arena2 RMB inventory: " + farRangeInventoryCount + " identities · range limit: 16"
                : "Arena2 RMB inventory unavailable").First());
            blocks.Add(TextBlock.Small(farRangeInventoryCount > 0
                ? "Current range [" + farRangeStartIndex + "," + GetFarRangeEndIndex(farRangeStartIndex) + ") / " +
                    farRangeInventoryCount + " · A changes settings/range or starts a job."
                : farRangeInventoryError ?? "RMB inventory count is unavailable."));
            if (!string.IsNullOrEmpty(uiNotice))
                blocks.Add(TextBlock.Small(uiNotice));
            DrawTextStack(blocks.ToArray(), rowsBottom, BodyBottom);
        }

        private void DrawCachePage()
        {
            DrawRows(new[] { "Back" }, 42f, 388f, 552f, 24f);
            Rect view = new Rect(42f, BodyTop, 552f, 328f);
            Rect content = new Rect(0f, 0f, 530f, Mathf.Max(328f, detailStyle.CalcHeight(new GUIContent(cacheDetails), 530f)));
            detailScroll = GUI.BeginScrollView(view, detailScroll, content);
            GUI.Label(content, cacheDetails, detailStyle);
            GUI.EndScrollView();
        }

        // Slider draft: left/right moves this value while the row is held and
        // the durable save plus tier refresh happen once, on release. Each
        // accepted step otherwise restores and re-registers every tracked
        // target, which is far too expensive to run at repeat cadence.
        private int pendingDetailBlocks = -1;

        private const int SettingsRowArray = 0;
        private const int SettingsRowFar = 1;
        private const int SettingsRowAstc = 2;
        private const int SettingsRowFarDistance = 3;
        private const int SettingsRowSnowVolume = 4;
        private const int SettingsRowBillboardLamp = 5;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
        private const int SettingsRowFpsDiagnostics = 6;
#endif

        private void DrawOptimizationSettingsPage()
        {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            string[] diagnosticRows =
            {
                "Exterior Array source: " + GetEffectiveSourceRowLabel(),
                "Back",
            };
            DrawRows(diagnosticRows, BodyLeft, BodyTop, BodyWidth, 34f);
            List<TextBlock> diagnosticBlocks = new List<TextBlock>(4);
            diagnosticBlocks.Add(TextBlock.Body(
                "A cycles STOCK and DEVICE_CACHE. Missing or rejected device caches keep STOCK.").First());
            diagnosticBlocks.Add(TextBlock.Small(GetExteriorOwnerStatus()));
            if (!string.IsNullOrEmpty(uiNotice))
                diagnosticBlocks.Add(TextBlock.Small(uiNotice));
            DrawTextStack(diagnosticBlocks.ToArray(), BodyTop + 2 * 34f + 6f, BodyBottom);
#else
            List<string> rows = new List<string>(6);
            rows.Add("Persistent CombinedModels Array: " + (PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled ? "ON" : "OFF"));
            rows.Add("RMB FAR LOD: " + (PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled ? "ON" : "OFF") +
                     " · " + PortableRuntimeV2FarHealth.Summary);
            rows.Add("ASTC world textures: " + (PortableRuntimeV2DeviceOptimizationSettings.AstcTexturesEnabled ? "ON" : "OFF"));
            rows.Add("FAR detail blocks: " + DisplayedDetailBlocks);
            rows.Add("Optimized weather volume: " + (PortableRuntimeV2RuntimeToggles.SnowCameraVolume ? "ON" : "OFF"));
            rows.Add("Billboard lamp light: " + (PortableRuntimeV2BillboardLampLight.Enabled ? "ON" : "OFF"));
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            rows.Add("FAR FPS diagnostics...");
#endif
            rows.Add("Back");
            DrawRows(rows.ToArray(), BodyLeft, BodyTop, BodyWidth, 30f);
            DrawFarDistanceSlider();
            List<TextBlock> blocks = new List<TextBlock>(3);
            blocks.Add(TextBlock.Body(GetSettingDescription()).First());
            string warning = !string.IsNullOrEmpty(PortableRuntimeV2DeviceOptimizationSettings.PersistenceError)
                ? PortableRuntimeV2DeviceOptimizationSettings.PersistenceError
                : uiNotice;
            if (!string.IsNullOrEmpty(warning))
                blocks.Add(TextBlock.Small(warning));
            DrawTextStack(blocks.ToArray(), BodyTop + rows.Count * 30f + 4f, BodyBottom);
#endif
        }

        private string GetSettingDescription()
        {
            switch (selectedRow)
            {
                case SettingsRowArray: return "ON renders exterior models from the prepared Array cache. OFF keeps stock CombinedModels.";
                case SettingsRowFar: return "ON renders distant RMB models from the prepared FAR cache. OFF keeps stock FAR.";
                case SettingsRowAstc: return "ON applies the packed ASTC world textures. OFF reads stock textures.";
                case SettingsRowFarDistance:
                    return "FAR detail budget: Left/Right drags in steps of 4 blocks (4-32); release applies, A applies too. " +
                        "The nearest N RMB blocks keep full stock detail; every farther block renders the FAR proxy. " +
                        "One block is a whole ~102 m district, so this is a draw-call budget, not a metre threshold. " +
                        "Now " + DisplayedDetailBlocks + " blocks.";
                case SettingsRowSnowVolume:
                    return "ON keeps the camera-sized emitter for snow and rain: the same density where you can see it, " +
                        "a fraction of the particles. OFF restores the stock fields that cover the whole exterior cell. " +
                        "Applies immediately to the weather already falling.";
                case SettingsRowBillboardLamp:
                    return "ON lets street lamps light grass and trees. OFF removes that per-vertex loop from the nature " +
                        "batch and is the default: measured about 7 ms per frame cheaper. Applies to locations rebuilt " +
                        "after the change; a door transition or save load applies it immediately.";
                default:
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                    if (selectedRow == SettingsRowFpsDiagnostics)
                        return "Open the FAR FPS diagnostics page.";
#endif
                    return "Return to the manager menu.";
            }
        }

        private static string GetEffectiveSourceRowLabel()
        {
            string mode = PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(
                PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource);
            return mode + (PortableRuntimeV2CombinedModelsArraySourceSelector.IsDiagnosticOverrideActive
                ? " (SESSION OVERRIDE)"
                : " (PERSISTENT DEFAULT)");
        }

        private static string GetExteriorOwnerStatus()
        {
            if (!Application.isPlaying)
                return "Actual owner activation is available after gameplay starts.";

            int resident;
            int eligible;
            int pcCooked;
            int deviceCache;
            int stockOrFallback;
            PortableRuntimeV2CombinedModelsAtlasTarget.GetCurrentPresentationCountsBySource(
                out resident,
                out eligible,
                out pcCooked,
                out deviceCache,
                out stockOrFallback);
            return "Verified renderer owners in " + SceneManager.GetActiveScene().name +
                ": resident=" + resident + " eligible=" + eligible +
                " PC_COOKED=" + pcCooked + " DEVICE_CACHE=" + deviceCache +
                " STOCK/fallback=" + stockOrFallback;
        }

        // ------------------------------------------------------------ job page

        // Fixed skeleton so the journal always keeps at least eight readable
        // rows. Progress lines are single-line labels with their exact line
        // height, so they cannot be clipped vertically.
        private const float JobJournalTop = 202f;
        private const float JobJournalTopWithVerdict = 192f;
        private const float JobJournalBottom = 372f;
        private const float JobActionsTop = 380f;

        private void DrawJobPage()
        {
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
            bool active = IsJobActive(status);
            bool twoBars = status.IsPrepareAll && status.TotalRmbs > 0;
            bool hasVerdict = !string.IsNullOrEmpty(status.Verdict);
            float y = BodyTop;

            GUI.Label(new Rect(26f, y, 588f, 20f),
                ClipForStatusLine("Now: " + DescribeJobActivity(status), 92), singleLineStyle);
            y += 22f;

            // One counter, one bar (two for the RMB-major prepare-all pass).
            // Completed can never exceed Total: the counter is incremented once
            // per texture when it is appended, and once per RMB/condition.
            if (twoBars)
            {
                GUI.Label(new Rect(26f, y, 588f, 20f),
                    "Models " + status.CompletedRmbs + " / " + status.TotalRmbs, rowStyle);
                y += 20f;
                DrawProgressBar(new Rect(26f, y, 588f, 10f), status.CompletedRmbs, status.TotalRmbs);
                y += 12f;
                GUI.Label(new Rect(26f, y, 588f, 20f),
                    ClipForStatusLine((string.IsNullOrEmpty(status.CurrentResource)
                            ? "Model: none"
                            : "Model: " + status.CurrentResource) +
                        " · conditions " + status.CurrentRmbConditions + " / " + status.ConditionsPerRmb +
                        (string.IsNullOrEmpty(status.GeometryStatus) ? string.Empty : " · " + status.GeometryStatus), 86),
                    singleLineStyle);
                y += 20f;
                DrawProgressBar(new Rect(26f, y, 588f, 10f), status.CurrentRmbConditions, status.ConditionsPerRmb);
                y += 12f;
            }
            else
            {
                string label;
                if (status.IsInitializing)
                    label = status.StageTotal > 0
                        ? "Checking saved progress · source files " + status.StageCompleted + " / " + status.StageTotal
                        : "Enumerating source dependencies";
                else if (status.Kind == "texture")
                    label = status.Total > 0
                        ? "Textures " + status.Completed + " / " + status.Total
                        : "No counted work yet";
                else
                    label = "Identities " + status.Completed + " / " + status.Total;
                GUI.Label(new Rect(26f, y, 588f, 20f), ClipForStatusLine(label, 88), rowStyle);
                y += 20f;
                int barCompleted = status.IsInitializing ? status.StageCompleted : status.Completed;
                int barTotal = status.IsInitializing ? status.StageTotal : status.Total;
                DrawProgressBar(new Rect(26f, y, 588f, 10f), barCompleted, barTotal);
                y += 12f;
            }

            GUI.Label(new Rect(26f, y, 588f, 20f),
                "Succeeded " + status.Succeeded + "   Skipped " + status.Skipped +
                "   Failed " + status.Failed, rowStyle);
            y += 20f;
            string rate = string.Empty;
            if (active && !status.IsPaused && status.ElapsedSeconds > 0d && status.Completed > 0 &&
                status.Kind != "far" && !status.IsPrepareAll && status.Total > status.Completed)
                rate = "   |   " + (status.Completed / status.ElapsedSeconds * 60d).ToString("F1", CultureInfo.InvariantCulture) +
                    " /min   |   ETA " + FormatRemaining(status);
            // A finished or paused job never advertises a targets/min figure.
            GUI.Label(new Rect(26f, y, 588f, 20f),
                "Elapsed " + FormatDuration(status.ElapsedSeconds) + rate +
                "   |   X / Tab: " + (showJobDetails ? "Journal" : "Details"), singleLineStyle);
            y += 20f;

            if (hasVerdict)
            {
                GUI.Label(new Rect(26f, y, 588f, 20f),
                    ClipForStatusLine(status.Verdict + " · " + (status.Receipt ?? string.Empty), 92), singleLineStyle);
            }

            float journalTop = hasVerdict ? JobJournalTopWithVerdict : JobJournalTop;
            Rect detailView = new Rect(26f, journalTop, 588f, JobJournalBottom - journalTop);
            DrawJournal(status, detailView);
            DrawJobButtons(active
                ? new[]
                {
                    status.IsPaused ? "Resume" : status.PauseRequested ? "Pause pending" : "Pause",
                    status.CancelRequested ? "Cancel pending" : "Cancel",
                    "Back",
                }
                : new[] { "Back to menu" }, status);
        }

        private void DrawJobButtons(string[] buttons, PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            selectedRow = Mathf.Clamp(selectedRow, 0, buttons.Length - 1);
            float width = buttons.Length == 1 ? 220f : 186f;
            float pitch = width + 8f;
            float totalWidth = buttons.Length * width + (buttons.Length - 1) * 8f;
            float left = 26f + Mathf.Max(0f, (588f - totalWidth) * 0.5f);
            for (int i = 0; i < buttons.Length; i++)
            {
                Rect rect = new Rect(left + i * pitch, JobActionsTop, width, 26f);
                interactiveRects.Add(rect);
                bool previousEnabled = GUI.enabled;
                GUI.enabled = previousEnabled && IsControlEnabled(i, status);
                bool selected = selectedRow == i;
                if (selected)
                {
                    GUI.color = new Color(0.08f, 0.28f, 0.30f, 0.95f);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                if (GUI.Button(rect, (selected ? "> " : "") + buttons[i],
                    selected ? selectedRowStyle : rowStyle))
                { selectedRow = i; ActivateSelected(); }
                GUI.enabled = previousEnabled;
            }
        }

        private void DrawJournal(PortableRuntimeV2RuntimeCookerPoc.JobStatus status, Rect view)
        {
            int version, dropped;
            string text;
            bool textureJournal;
            if (status.IsPrepareAll)
            {
                PortableRuntimeV2TextureCookJob.PrepareAllStatus all =
                    PortableRuntimeV2TextureCookJob.GetPrepareAllStatus();
                textureJournal = string.IsNullOrEmpty(all.Stage)
                    ? status.Kind == "texture"
                    : string.Equals(all.Stage, "textures", StringComparison.Ordinal);
            }
            else
            {
                textureJournal = status.Kind == "texture";
            }
            if (textureJournal)
            {
                text = PortableRuntimeV2TextureCookJob.GetJournal(out version, out dropped);
            }
            else
            {
                SelectJournalView(PortableRuntimeV2RuntimeCookerPoc.OperationJournalKey(status.Kind, status.Operation, status.CacheScope));
                text = PortableRuntimeV2RuntimeCookerPoc.GetPreparationJournal(status.Kind, status.Operation, status.CacheScope, out version, out dropped);
            }
#if UNITY_EDITOR
            if (editorPreviewJournal != null) { text = editorPreviewJournal; version = 1; dropped = 0; }
#endif
            if (showJobDetails)
            {
                if (cachedJobDetails == null || Time.realtimeSinceStartupAsDouble >= nextJobDetailsRefresh)
                {
                    cachedJobDetails = "Targets " + status.Completed + "/" + status.Total + "  RAM " +
                        FormatMebibytes(status.ManagedBytes) + "/" + FormatMebibytes(status.ManagedPeakBytes) +
                        " MiB\nNow: " + DescribeJobActivity(status) +
                        "\n" + status.CacheStatus + "\n" + status.Details +
                        (string.IsNullOrEmpty(status.WorkerStageDetails) ? string.Empty : "\n" + status.WorkerStageDetails);
                    nextJobDetailsRefresh = Time.realtimeSinceStartupAsDouble + 0.25;
                }
                text = cachedJobDetails;
            }
            if (string.IsNullOrEmpty(text)) text = status.Outcome ?? "Waiting for first outcome";
            if (displayedVersion != version || displayedJournal != text)
            {
                // Fixed-height journal rows keep visible entries anchored when
                // the bounded ring evicts its oldest entry. Details may wrap.
                if (!showJobDetails && !followJournal)
                    detailScroll.y = Mathf.Max(0, detailScroll.y - Mathf.Max(0, dropped - displayedDropped) * JournalRowHeight);
                displayedJournal = text;
                displayedVersion = version;
                displayedDropped = dropped;
                journalRows = text.Split('\n');
                journalHeight = showJobDetails ? detailStyle.CalcHeight(new GUIContent(text), view.width - 20f) :
                    (journalRows.Length * JournalRowHeight);
            }
            journalMaximum = Mathf.Max(0, journalHeight - view.height);
            if (followJournal && Event.current.type != EventType.ScrollWheel)
                detailScroll.y = journalMaximum;
            Vector2 beforeScroll = detailScroll;
            detailScroll = GUI.BeginScrollView(view, detailScroll,
                new Rect(0, 0, view.width - 18f, Mathf.Max(view.height, journalHeight)));
            if (showJobDetails) GUI.Label(new Rect(0, 0, view.width - 18f, journalHeight), displayedJournal, detailStyle);
            else
            {
                for (int row = 0; row < journalRows.Length; row++)
                    if (row * JournalRowHeight + JournalRowHeight >= detailScroll.y &&
                        row * JournalRowHeight <= detailScroll.y + view.height)
                    {
                        GUI.color = journalRows[row].Contains("FAIL") ? new Color(1f, 0.65f, 0.55f) :
                            journalRows[row].Contains("SKIP") ? new Color(1f, 0.86f, 0.55f) : Color.white;
                        GUI.Label(new Rect(0, row * JournalRowHeight, view.width - 18f, JournalRowHeight),
                            journalRows[row], journalStyle);
                    }
                GUI.color = Color.white;
            }
            GUI.EndScrollView();
            if (Mathf.Abs(beforeScroll.y - detailScroll.y) > 0.1f || Event.current.type == EventType.ScrollWheel)
                followJournal = IsJournalAtBottom(detailScroll.y, journalMaximum);

            SaveJournalView();
        }

        private static string DescribeJobActivity(PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            if (status.TargetFailed && !string.IsNullOrEmpty(status.TargetFailureReason))
                return "FAILED: " + status.TargetFailureReason;
            if (!string.IsNullOrEmpty(status.Activity))
                return status.Activity;
            string stage = string.IsNullOrEmpty(status.CurrentStage) ? "starting" : status.CurrentStage;
            return string.IsNullOrEmpty(status.CurrentResource)
                ? stage
                : stage + " · " + status.CurrentResource;
        }

        internal static bool IsJournalAtBottom(float y, float maximum)
        { return y >= Mathf.Max(0, maximum) - 2f; }

        private static void DrawProgressBar(Rect rect, int complete, int total)
        {
            GUI.color = new Color(0.11f, 0.16f, 0.19f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.16f, 0.72f, 0.51f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * (total > 0 ? Mathf.Clamp01(complete / (float)total) : 0), rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ---------------------------------------------------------- row content

        private int GetMainRowIndex(string label)
        {
            int index = Array.IndexOf(GetMainRows(), label);
            return index < 0 ? 0 : index;
        }

        private string[] GetMainRows()
        {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            return new[]
            {
                "Exterior Array source selector",
                "Continue to setup",
            };
#else
            if (IsJobActive(GetDisplayedJobStatus()))
            {
                return new[]
                {
                    "Current job",
                    "Cache details",
                    "Optimization settings",
                    "Back to setup",
                };
            }
            if (pendingJobResult)
            {
                return new[]
                {
                    "Current job",
                    "Prepare all (textures, Array, FAR)",
                    "ASTC texture preparation",
                    "Device Array preparation",
                    "FAR shared-cache preparation",
                    "Cache details",
                    "Optimization settings",
                    "Back to setup",
                };
            }
            return new[]
            {
                "Prepare all (textures, Array, FAR)",
                "ASTC texture preparation",
                "Device Array preparation",
                "FAR shared-cache preparation",
                "Cache details",
                "Optimization settings",
                "Back to setup",
            };
#endif
        }

        private string GetMainDescription()
        {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            return selectedRow == 0
                ? "Choose STOCK or DEVICE_CACHE for exterior CombinedModels in this session."
                : "Return to the normal setup screen.";
#else
            if (IsJobActive(GetDisplayedJobStatus()))
            {
                switch (selectedRow)
                {
                    case 0:
                        return "Open the active job: live progress, pause/resume, cancel. Back keeps the job running.";
                    case 1:
                        return "Inspect cache scope, saved records, and the last completed job details.";
                    case 2:
                        return "Choose persistent Array, FAR and ASTC texture preferences.";
                    default:
                        return "Return to the original setup wizard and its Play button. The job keeps running.";
                }
            }

            if (pendingJobResult)
            {
                switch (selectedRow)
                {
                    case 0:
                        return "Open the finished job for its full result. This entry disappears once you have looked at it.";
                    case 1:
                        return "Run textures, then Array, then FAR as one plan. Current texture selection: " + texturePreset + " " + textureBlock + ".";
                    case 2:
                        return "Cook world textures into the packed ASTC cache, verify it, reload it, or inspect generations.";
                    case 3:
                        return "Prepare, verify, reload, or regenerate the complete source Array inventory.";
                    case 4:
                        return "Prepare every RMB condition for FAR, verify, reload, or rebuild the shared cache.";
                    case 5:
                        return "Inspect cache scope, saved records, and the last completed job details.";
                    case 6:
                        return "Choose persistent texture, Array and FAR rendering preferences.";
                    default:
                        return "Return to the original setup wizard and its Play button.";
                }
            }
            switch (selectedRow)
            {
                case 0:
                    return "Run textures, then Array, then FAR as one plan. Current texture selection: " + texturePreset + " " + textureBlock + ".";
                case 1:
                    return "Cook world textures into the packed ASTC cache, verify it, reload it, or inspect generations.";
                case 2:
                    return "Prepare, verify, reload, or regenerate the complete source Array inventory.";
                case 3:
                    return "Prepare every RMB condition for FAR, verify, reload, or rebuild the shared cache.";
                case 4:
                    return "Inspect cache scope, saved records, and the last completed job details.";
                case 5:
                    return "Choose persistent texture, Array and FAR rendering preferences.";
                default:
                    return "Return to the original setup wizard and its Play button.";
            }
#endif
        }

        private static string[] GetActionRows(bool far)
        {
            if (!far)
                return ArrayActions136();
            return new[]
            {
                "Prepare All FAR / Resume",
                "Verify FAR",
                "Reload FAR",
                "Back",
            };
        }

        private string GetActionDescription(bool far)
        {
            if (far)
            {
                switch (selectedRow)
                {
                    case 0: return "Cook every RMB and all 60 exact conditions with durable per-condition resume. This is the only path that reaches the full FAR inventory.";
                    case 1: return "Check existing records only. A cache miss is reported, never cooked.";
                    case 2: return "Rebuild temporary Mesh objects and rerun strict FAR checks.";
                    default: return "Return to the manager menu.";
                }
            }

            switch (selectedRow)
            {
                case 0: return "Prepare or resume the complete validated source inventory into compact storage.";
                case 1: return "Check existing records only. A cache miss is reported, never cooked.";
                case 2: return "Rebuild a temporary Texture2DArray and verify its shader binding.";
                case 3: return "Generate a new compact Array cache from original source data, with confirmation.";
                default: return "Return to the manager menu.";
            }
        }

        private void ReadNavigation()
        {
            bool back = Pressed(KeyCode.JoystickButton1);
            bool accept = Pressed(KeyCode.JoystickButton0);
#if UNITY_EDITOR
            back |= Pressed(KeyCode.B, KeyCode.Escape);
            accept |= Pressed(KeyCode.A, KeyCode.Return, KeyCode.Space);
#endif
            HandleControllerNavigation(ReadNavigationDirection(), accept, back, ReadMenuTime());
        }

        private void HandleControllerNavigation(int direction, bool accept, bool back, float now)
        {
            if (back) { GoBack(); return; }
            if (direction == 0)
                CommitPendingFarDistance();
            if (ShouldRepeatNavigation(direction, now))
            {
                if (IsFarDistanceSliderRow() && Mathf.Abs(direction) == 2)
                {
                    StepPendingFarDistance(direction > 0 ? 1 : -1);
                    return; // The slider consumes horizontal input while selected.
                }
                ApplyNavigationDirection(direction);
                return; // Never activate on the same update as a navigation edge.
            }
            if (direction != 0) return;
            if (accept) ActivateSelected();
        }

        private int ReadNavigationDirection()
        {
            int keyDirection = ResolveDpadKeyDirection(
                ReadMenuKey(DpadUp) || ReadMenuKey(KeyCode.UpArrow),
                ReadMenuKey(DpadDown) || ReadMenuKey(KeyCode.DownArrow),
                ReadMenuKey(DpadLeft) || ReadMenuKey(KeyCode.LeftArrow),
                ReadMenuKey(DpadRight) || ReadMenuKey(KeyCode.RightArrow));
            if (keyDirection != 0)
                return keyDirection;

            // The loader sends the R36S D-pad as key events. Keep axis support
            // for other pads, and retain left-stick row navigation.
            // L2/R2 arrive as Axis7/Axis6 on this pad and must never navigate
            // the manager; the D-pad is delivered as key events. Keep the
            // left stick only.
            return ResolveAxisNavigationDirection(
                0f, 0f,
                ReadMenuAxis("Axis2"), ReadMenuAxis("Axis1"));
        }

        private static int ResolveDpadKeyDirection(bool up, bool down, bool left, bool right)
        {
            if (up) return -1;
            if (down) return 1;
            if (left) return -2;
            if (right) return 2;
            return 0;
        }

        private static int ResolveAxisNavigationDirection(
            float dpadVertical,
            float dpadHorizontal,
            float leftStickVertical,
            float leftStickHorizontal)
        {
            if (Mathf.Abs(dpadVertical) >= NavigationThreshold)
                return dpadVertical < 0f ? -1 : 1;
            if (Mathf.Abs(dpadHorizontal) >= NavigationThreshold)
                return dpadHorizontal < 0f ? -2 : 2;
            if (Mathf.Abs(leftStickVertical) >= NavigationThreshold)
                return leftStickVertical > 0f ? -1 : 1;
            if (Mathf.Abs(leftStickHorizontal) >= NavigationThreshold)
                return leftStickHorizontal < 0f ? -2 : 2;
            return 0;
        }

        private static float ResolveLogScroll(float currentY, float rightStickVertical, float deltaTime)
        {
            if (Mathf.Abs(rightStickVertical) < NavigationThreshold)
                return currentY;
            return Mathf.Max(0f,
                currentY - rightStickVertical * LogScrollPixelsPerSecond * Mathf.Max(0f, deltaTime));
        }

        private void AdjustSelectedValue(int direction)
        {
            if (page == Page.FarRangeActions)
            {
                if (selectedRow >= 0 && selectedRow <= 5)
                {
                    if (selectedRow <= 2)
                    {
                        int count = selectedRow == 0 ? 4 : selectedRow == 1 ? 3 : 5;
                        int value = selectedRow == 0 ? (int)farRangeClimate :
                            selectedRow == 1 ? (int)farRangeSeason : (int)farRangeWindowStyle;
                        value = (value + direction + count) % count;
                        if (selectedRow == 0) farRangeClimate = (ClimateBases)value;
                        else if (selectedRow == 1) farRangeSeason = (ClimateSeason)value;
                        else farRangeWindowStyle = (WindowStyle)value;
                    }
                    else if (selectedRow == 3)
                    {
                        int[] sizes = { 1, 2, 4, 8, 16 };
                        int index = Array.IndexOf(sizes, farRangeBatchSize);
                        if (index < 0) index = 0;
                        index = (index + direction + sizes.Length) % sizes.Length;
                        farRangeBatchSize = sizes[index];
                        farRangeStartIndex = (farRangeStartIndex / farRangeBatchSize) * farRangeBatchSize;
                        ClampFarRangeStartIndex();
                    }
                    else
                    {
                        farRangeStartIndex = direction < 0
                            ? GetPreviousFarRangeStartIndex()
                            : GetNextFarRangeStartIndex();
                    }
                    uiNotice = "Condition/range updated. A prepares or verifies the selected range.";
                    return;
                }
            }
            else if (page == Page.OptimizationSettings)
            {
#if !PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC || PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                if (selectedRow >= SettingsRowArray && selectedRow <= SettingsRowBillboardLamp &&
                    selectedRow != SettingsRowFarDistance)
                    ToggleSelectedOptimizationSetting();
                else if (selectedRow == SettingsRowFarDistance)
                    ChangeFarStartDistance(direction);
#endif
            }
            else if (page == Page.TextureActions)
            {
                if (selectedRow == 5)
                    texturePreset = NextTexturePreset(texturePreset);
                else if (selectedRow == 6)
                    textureBlock = NextTextureBlock(textureBlock);
            }
        }

        private static string FormatDuration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0d)
                seconds = 0d;
            long wholeSeconds = (long)Math.Floor(seconds);
            long hours = wholeSeconds / 3600L;
            long minutes = (wholeSeconds / 60L) % 60L;
            long remainder = wholeSeconds % 60L;
            return hours > 0L
                ? hours.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                  minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                  remainder.ToString("00", System.Globalization.CultureInfo.InvariantCulture)
                : (wholeSeconds / 60L).ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" +
                  remainder.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string FormatRemaining(PortableRuntimeV2RuntimeCookerPoc.JobStatus status)
        {
            if (!status.IsRunning || status.Completed >= status.Total)
                return "—";
            if (status.IsPrepareAll || string.Equals(status.Kind, "far", StringComparison.OrdinalIgnoreCase) ||
                status.Completed < 2 || status.ElapsedSeconds <= 0d || status.Total <= 0)
                return "Calculating";
            double estimate = status.ElapsedSeconds / status.Completed * (status.Total - status.Completed);
            if (double.IsNaN(estimate) || double.IsInfinity(estimate) || estimate < 0d || estimate > 86400d)
                return "Calculating";
            return FormatDuration(estimate);
        }

        private static string FormatMebibytes(long bytes)
        {
            return Math.Max(0L, bytes / (1024L * 1024L)).ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string ClipForStatusLine(string text, int maxCharacters)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxCharacters)
                return text ?? string.Empty;
            return text.Substring(0, Math.Max(0, maxCharacters - 1)) + "…";
        }

        private void ReadLogScroll()
        {
            if (page != Page.CacheDetails && page != Page.JobStatus)
                return;

            float vertical = ReadMenuAxis("Axis5");
            detailScroll.y = Mathf.Clamp(ResolveLogScroll(detailScroll.y, vertical, ReadMenuDelta()), 0f,
                page == Page.JobStatus ? journalMaximum : float.MaxValue);
            if (page == Page.JobStatus && Mathf.Abs(vertical) >= NavigationThreshold)
                followJournal = IsJournalAtBottom(detailScroll.y, journalMaximum);
            if (page == Page.JobStatus) SaveJournalView();
        }

        // -------------------------------------------------------- editor checks

#if UNITY_EDITOR
        public static bool RunControllerInputContractForEditor(out string detail)
        {
            List<string> passed = new List<string>();
            if (ResolveAxisNavigationDirection(-1f, 0f, 0f, 0f) != -1 ||
                ResolveAxisNavigationDirection(1f, 0f, 0f, 0f) != 1 ||
                ResolveAxisNavigationDirection(0f, -1f, 0f, 0f) != -2 ||
                ResolveAxisNavigationDirection(0f, 1f, 0f, 0f) != 2)
            {
                detail = "D-pad axis directions failed";
                return false;
            }
            passed.Add("D-pad vertical/horizontal directions");

            if (ResolveDpadKeyDirection(true, false, false, false) != -1 ||
                ResolveDpadKeyDirection(false, true, false, false) != 1 ||
                ResolveDpadKeyDirection(false, false, true, false) != -2 ||
                ResolveDpadKeyDirection(false, false, false, true) != 2)
            {
                detail = "D-pad key-event directions failed";
                return false;
            }
            passed.Add("GO-Super button / Android arrow-key D-pad directions");

            if (ResolveAxisNavigationDirection(0f, 0f, 1f, 0f) != -1 ||
                ResolveAxisNavigationDirection(0f, 0f, -1f, 0f) != 1 ||
                ResolveAxisNavigationDirection(0f, 0f, 0f, -1f) != -2 ||
                ResolveAxisNavigationDirection(0f, 0f, 0f, 1f) != 2)
            {
                detail = "left-stick navigation regressed";
                return false;
            }
            passed.Add("left-stick vertical/horizontal navigation");

            float up = ResolveLogScroll(100f, 1f, 0.1f);
            float down = ResolveLogScroll(100f, -1f, 0.1f);
            if (!(up < 100f && down > 100f) ||
                ResolveLogScroll(100f, 0f, 0.1f) != 100f ||
                ResolveLogScroll(0f, 1f, 0.1f) != 0f)
            {
                detail = "right-stick vertical log scrolling failed";
                return false;
            }
            passed.Add("right-stick vertical log scroll and clamp");

            if (FormatDuration(59d) != "00:59" || FormatDuration(3661d) != "01:01:01")
            {
                detail = "elapsed time formatting failed";
                return false;
            }
            PortableRuntimeV2RuntimeCookerPoc.JobStatus arrayStatus =
                new PortableRuntimeV2RuntimeCookerPoc.JobStatus
            {
                IsRunning = true,
                Kind = "array",
                Completed = 2,
                Total = 10,
                ElapsedSeconds = 100d,
            };
            PortableRuntimeV2RuntimeCookerPoc.JobStatus farStatus =
                new PortableRuntimeV2RuntimeCookerPoc.JobStatus
            {
                IsRunning = true,
                Kind = "far",
                Completed = 2,
                Total = 10,
                ElapsedSeconds = 100d,
            };
            if (FormatRemaining(arrayStatus) != "06:40" || FormatRemaining(farStatus) != "Calculating")
            {
                detail = "remaining-time confidence policy failed";
                return false;
            }
            passed.Add("elapsed and observed-progress ETA formatting");

            PortableRuntimeV2RuntimeCookerPoc.JobStatus running =
                new PortableRuntimeV2RuntimeCookerPoc.JobStatus
            {
                IsRunning = true,
                Kind = "texture",
                Operation = "prepare",
                CurrentStage = "encoding",
                ElapsedSeconds = 12d,
            };
            if (IsJobActive(new PortableRuntimeV2RuntimeCookerPoc.JobStatus()) ||
                !IsJobActive(running) ||
                !IsJobActive(new PortableRuntimeV2RuntimeCookerPoc.JobStatus { IsPaused = true }) ||
                !DescribeJobState(running).Contains("encoding"))
            {
                detail = "authoritative job status line contract failed";
                return false;
            }
            passed.Add("single authoritative status line for running and paused jobs");

            detail = string.Join(", ", passed.ToArray());
            return true;
        }

        /// <summary>
        /// 640x480 layout contract. Every page's interactive rows and measured
        /// text stack must fit inside the panel, below the header, above the
        /// status strip, and must never overlap each other. The stacks are
        /// measured with the conservative estimator: because blocks are stacked,
        /// an over-estimate can only push content down, so a passing estimate
        /// guarantees the measured layout also fits without clipping or a scroll.
        /// </summary>
        public static bool RunUiLayoutContractForEditor(out string detail)
        {
            Rect panel = GetPanelRect();
            if (panel.xMin < 0f || panel.yMin < 0f ||
                panel.xMax > BaseWidth || panel.yMax > BaseHeight)
            {
                detail = "the manager panel does not fit the 640x480 base canvas";
                return false;
            }
            if (!(panel.width < BaseWidth && panel.height < BaseHeight) ||
                StatusTop < BodyTop || StatusTop + StatusHeight > FooterTop ||
                FooterTop + FooterHeight > panel.yMax)
            {
                detail = "the page bands (header/body/status/footer) are not ordered inside the panel";
                return false;
            }

            if (!RunMainPageLayoutContract(out detail) ||
                !RunTexturePageLayoutContract(out detail) ||
                !RunJobPageLayoutContract(out detail) ||
                !RunActionsPageLayoutContract(out detail) ||
                !RunSettingsPageLayoutContract(out detail) ||
                !RunRangePageLayoutContract(out detail) ||
                !RunTextureDetailPageLayoutContract(out detail))
                return false;

            Rect status = new Rect(StatusLeft, StatusTop, StatusWidth, StatusHeight);
            Rect footer = new Rect(StatusLeft, FooterTop, StatusWidth, FooterHeight);
            if (RectsOverlap(status, footer) ||
                !IsInsideManagerPanel(status) || !IsInsideManagerPanel(footer))
            {
                detail = "the status strip or footer escapes the panel";
                return false;
            }

            detail = "every page keeps its rows and measured text stack inside 640x480, above the single status strip, with no overlap";
            return true;
        }

        private static bool RunMainPageLayoutContract(out string detail)
        {
            const int rows = 6;
            float rowsBottom = BodyTop + rows * 30f + 4f;
            Rect rowsRect = GetRowsBounds(BodyLeft, BodyTop, BodyWidth, 30f, rows);
            string worstDescription =
                "Prepare every RMB condition for FAR, verify, reload, or rebuild the shared cache.";
            TextBlock[] blocks =
            {
                TextBlock.Body(worstDescription).First(),
                TextBlock.Small("Current job: prepare all · textures · 11,211 of 11,211 · 99:59:59 [PASS] · paused · A resumes").First(),
                TextBlock.Wide("00:00 prepare-all complete ran stages: textures,array,far"),
                TextBlock.Wide("99:59 finished prepare [PASS] · verified records=11211 bytes=48501904"),
            };
            float height = EstimateStackHeight(blocks, BodyWidth);
            if (!IsInsideManagerPanel(rowsRect) ||
                !IsInsideManagerPanel(new Rect(BodyLeft, BodyTop, BodyWidth, rowsBottom - BodyTop)))
            {
                detail = "the main page rows escape the panel";
                return false;
            }
            if (rowsBottom + height > BodyBottom)
            {
                detail = "the main page measured text stack does not fit under its six rows";
                return false;
            }
            if (RectsOverlap(rowsRect, new Rect(BodyLeft, rowsBottom, BodyWidth, Mathf.Max(1f, height))))
            {
                detail = "the main page rows overlap their text stack";
                return false;
            }
            detail = string.Empty;
            return true;
        }

        private static bool RunTexturePageLayoutContract(out string detail)
        {
            const int rows = 8;
            const float pitch = 26f;
            float rowsBottom = BodyTop + rows * pitch + 4f;
            Rect rowsRect = GetRowsBounds(BodyLeft, BodyTop, BodyWidth, pitch, rows);
            TextBlock[] blocks =
            {
                TextBlock.Body("Running verify · verifying · checked 11211 of 11211 · succeeded 11211 skipped 0 failed 0 · 48501904 B").First(),
                TextBlock.Single("Committed pack: 11,211 records · fast 6x6 · source astch · gen 64a0ec03f1b5").First(),
                TextBlock.Small("Verify: PASS · checked 11211 of 11211 records · 48501904 bytes · generation 64a0ec03f1b5"),
            };
            float height = EstimateStackHeight(blocks, BodyWidth);
            if (!IsInsideManagerPanel(rowsRect))
            {
                detail = "the texture page rows escape the panel";
                return false;
            }
            if (rowsBottom + height > BodyBottom)
            {
                detail = "the texture page measured text stack does not fit under its eight rows";
                return false;
            }
            if (RectsOverlap(rowsRect, new Rect(BodyLeft, rowsBottom, BodyWidth, Mathf.Max(1f, height))))
            {
                detail = "the texture page rows overlap their text stack";
                return false;
            }
            detail = string.Empty;
            return true;
        }

        private static bool RunJobPageLayoutContract(out string detail)
        {
            // The job page reserves the journal above the fixed button strip.
            // The journal must keep at least eight readable rows in both
            // skeletons (with and without an explicit verdict line).
            Rect buttons = new Rect(26f, JobActionsTop, 588f, 26f);
            Rect journalOneBar = new Rect(26f, JobJournalTop, 588f, JobJournalBottom - JobJournalTop);
            Rect journalVerdict = new Rect(26f, JobJournalTopWithVerdict, 588f,
                JobJournalBottom - JobJournalTopWithVerdict);
            Rect status = new Rect(StatusLeft, StatusTop, StatusWidth, StatusHeight);
            if (!IsInsideManagerPanel(buttons) || !IsInsideManagerPanel(journalOneBar) ||
                !IsInsideManagerPanel(journalVerdict))
            {
                detail = "the job page buttons or journal escape the panel";
                return false;
            }
            if (RectsOverlap(buttons, status) || RectsOverlap(journalOneBar, buttons) ||
                RectsOverlap(journalVerdict, buttons) || RectsOverlap(journalVerdict, status))
            {
                detail = "the job page journal, buttons and status strip overlap";
                return false;
            }
            if (journalOneBar.height < 8f * JournalRowHeight ||
                journalVerdict.height < 8f * JournalRowHeight)
            {
                detail = "the job journal provides fewer than eight readable rows";
                return false;
            }
            detail = string.Empty;
            return true;
        }

        private static bool RunActionsPageLayoutContract(out string detail)
        {
            int farRows = GetActionRows(true).Length;
            int arrayRows = GetActionRows(false).Length;
            string farWorst =
                "Full 876-RMB / 60-condition rebuild in isolated storage, or resume that rebuild. Existing cache stays intact.";
            float farBottom = BodyTop + farRows * 32f + 4f;
            float farHeight = EstimateStackHeight(new[]
            {
                TextBlock.Body(farWorst).First(),
                TextBlock.Small("No job is active. A running job survives Back; use Pause or Cancel explicitly."),
                TextBlock.Small("Prepare All FAR rejected: The Array/FAR runtime cooker is running."),
            }, BodyWidth);
            if (farBottom + farHeight > BodyBottom ||
                !IsInsideManagerPanel(GetRowsBounds(BodyLeft, BodyTop, BodyWidth, 32f, farRows)))
            {
                detail = "the FAR page rows plus measured text stack do not fit";
                return false;
            }
            float arrayBottom = BodyTop + arrayRows * 34f + 4f;
            if (arrayBottom + farHeight > BodyBottom ||
                !IsInsideManagerPanel(GetRowsBounds(BodyLeft, BodyTop, BodyWidth, 34f, arrayRows)))
            {
                detail = "the Array page rows plus measured text stack do not fit";
                return false;
            }
            detail = string.Empty;
            return true;
        }

        /// <summary>
        /// Shared check for every remaining page: the row block is inside the
        /// panel, the measured text stack below it ends above the status strip,
        /// and the two do not overlap.
        /// </summary>
        private static bool CheckStackPage(out string detail, string name,
            int rowCount, float rowTop, float rowPitch, float stackTop, TextBlock[] blocks)
        {
            Rect rows = GetRowsBounds(BodyLeft, rowTop, BodyWidth, rowPitch, rowCount);
            Rect stack = new Rect(BodyLeft, stackTop, BodyWidth,
                Mathf.Max(1f, EstimateStackHeight(blocks, BodyWidth)));
            if (!IsInsideManagerPanel(rows))
            {
                detail = "the " + name + " page rows escape the panel";
                return false;
            }
            if (stack.yMax > BodyBottom)
            {
                detail = "the " + name + " page measured text stack reaches the status strip";
                return false;
            }
            if (RectsOverlap(rows, stack))
            {
                detail = "the " + name + " page rows overlap their text stack";
                return false;
            }
            detail = string.Empty;
            return true;
        }

        private static bool RunSettingsPageLayoutContract(out string detail)
        {
            TextBlock[] blocks =
            {
                TextBlock.Body("FAR boundary slider: Left/Right drags in 10 m steps (70-250 m); release applies, A applies too. The proxy enters 10 m beyond the boundary and leaves 10 m below it, so the edge does not flicker. Now 250 m.").First(),
                TextBlock.Small("Settings save failed: permission denied while writing the persistent settings file."),
            };
            return CheckStackPage(out detail, "optimization settings",
                OptimizationSettingsContractRowCount(), BodyTop, 30f,
                BodyTop + OptimizationSettingsContractRowCount() * 30f + 4f, blocks);
        }

        /* Keep the layout contract bound to the same row count the page
         * actually renders; a hard-coded 7 silently under-measured editor
         * builds, which have one extra diagnostic row. */
        private static int OptimizationSettingsContractRowCount()
        {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            return 2;
#elif UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            return 8;
#else
            return 7;
#endif
        }

        private static bool RunRangePageLayoutContract(out string detail)
        {
            TextBlock[] blocks =
            {
                TextBlock.Small("Stable Arena2 RMB inventory: 876 identities · range limit: 16").First(),
                TextBlock.Small("Current range [864,876) / 876 · A changes settings/range or starts a job."),
                TextBlock.Small("FAR inventory unavailable: Arena2 RMB inventory is unavailable."),
            };
            return CheckStackPage(out detail, "FAR condition range", 9, 62f, 26f, 62f + 9 * 26f + 4f, blocks);
        }

        private static bool RunTextureDetailPageLayoutContract(out string detail)
        {
            TextBlock[] blocks =
            {
                TextBlock.Body("Full generations and dependency record. The short hash on the preparation page is the first 12 characters of these values.").First(),
                TextBlock.Wide("Texture generation: " + new string('a', 64)),
                TextBlock.Wide("Array generation: " + new string('b', 64)),
                TextBlock.Wide("Array source texture: " + new string('c', 64)),
                TextBlock.Wide("FAR generation: " + new string('d', 64)),
                TextBlock.Wide("FAR source Array: " + new string('e', 64)),
                TextBlock.Small("Plan: 11211 records · fast 6x6 · scope all · variant astc · schema 2"),
                TextBlock.Small("State file: prepare-dependencies-v1.txt"),
            };
            // The detail page draws its Back row above the status strip and
            // stacks the generations between the header and that row.
            Rect back = new Rect(BodyLeft, 384f, BodyWidth, 22f);
            float height = EstimateStackHeight(blocks, BodyWidth);
            if (!IsInsideManagerPanel(back))
            {
                detail = "the texture details Back row escapes the panel";
                return false;
            }
            if (BodyTop + height > 378f)
            {
                detail = "the texture details stack reaches its Back row";
                return false;
            }
            detail = string.Empty;
            return true;
        }
#endif

        private int GetCurrentRowCount()
        {
            switch (page)
            {
                case Page.Main: return GetMainRows().Length;
                case Page.TextureActions: return 7;
                case Page.TextureDetails: return 1;
                case Page.TexturePrepareConfirm: return 2;
                case Page.ArrayActions:
                    return GetActionRows(false).Length;
                case Page.FarActions: return GetActionRows(true).Length;
                case Page.FarRangeActions: return 9;
                case Page.CacheDetails: return 1;
                case Page.OptimizationSettings:
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                    return 2;
#else
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                    return 8; /* seven settings rows plus Back */
#else
                    return 7; /* six settings rows plus Back */
#endif
#endif
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                case Page.FpsDiagnostics: return 6;
#endif
                case Page.ArrayFreshActions: return 3;
                case Page.ConfirmFreshArray: return 2;
                case Page.JobStatus: return IsJobActive(GetDisplayedJobStatus()) ? 3 : 1;
                default: return 1;
            }
        }

        private void ActivateSelected()
        {
            if (!IsControlEnabled(selectedRow, GetDisplayedJobStatus())) return;
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            if (ActivateFpsDiagnostics()) return;
#endif
            if (ActivateArrayFreshPage()) return;
            if (ActivateTextureConfirmPage()) return;
            if (page == Page.Main)
            {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                if (selectedRow == 0)
                    OpenOptimizationSettings();
                else
                    BeginContinue();
                return;
#else
                if (IsJobActive(GetDisplayedJobStatus()))
                {
                    if (selectedRow == 0)
                    {
                        jobReturnPage = Page.Main;
                        page = Page.JobStatus;
                        selectedRow = 0;
                    }
                    else if (selectedRow == 1) OpenCache();
                    else if (selectedRow == 2) OpenOptimizationSettings();
                    else BeginContinue();
                }
                else if (pendingJobResult)
                {
                    if (selectedRow == 0)
                    {
                        jobReturnPage = Page.Main;
                        page = Page.JobStatus;
                        selectedRow = 0;
                    }
                    else if (selectedRow == 1) StartPrepareAllFromMain();
                    else if (selectedRow == 2) { page = Page.TextureActions; selectedRow = 0; }
                    else if (selectedRow == 3) OpenActions(false);
                    else if (selectedRow == 4) OpenActions(true);
                    else if (selectedRow == 5) OpenCache();
                    else if (selectedRow == 6) OpenOptimizationSettings();
                    else BeginContinue();
                }
                else
                {
                    if (selectedRow == 0) StartPrepareAllFromMain();
                    else if (selectedRow == 1) { page = Page.TextureActions; selectedRow = 0; }
                    else if (selectedRow == 2) OpenActions(false);
                    else if (selectedRow == 3) OpenActions(true);
                    else if (selectedRow == 4) OpenCache();
                    else if (selectedRow == 5) OpenOptimizationSettings();
                    else BeginContinue();
                }
                return;
#endif
            }

            if (page == Page.TextureActions)
            {
                ActivateTextureRow();
                return;
            }

            if (page == Page.TextureDetails)
            {
                page = Page.TextureActions;
                selectedRow = 4;
                return;
            }

            if (page == Page.FarRangeActions)
            {
                ActivateFarRangeSelection();
                return;
            }

            if (page == Page.ArrayActions || page == Page.FarActions)
            {
                ActivateActionRow(page == Page.FarActions);
                return;
            }

            if (page == Page.CacheDetails)
            {
                page = Page.Main;
                selectedRow = GetMainRowIndex("Cache details");
                return;
            }

            if (page == Page.OptimizationSettings)
            {
#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
                if (selectedRow == 0)
                    ChangeDiagnosticArraySource(1);
                else
                {
                    page = Page.Main;
                    selectedRow = GetMainRowIndex("Optimization settings");
                }
#else
                if (selectedRow < 3 || selectedRow == SettingsRowSnowVolume ||
                    selectedRow == SettingsRowBillboardLamp)
                    ToggleSelectedOptimizationSetting();
                else if (selectedRow == SettingsRowFarDistance)
                    CommitPendingFarDistance();
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
                else if (selectedRow == SettingsRowFpsDiagnostics) { page = Page.FpsDiagnostics; selectedRow = 5; }
#endif
                else
                {
                    page = Page.Main;
                    selectedRow = GetMainRowIndex("Optimization settings");
                }
#endif
                return;
            }

            if (page == Page.JobStatus)
                ActivateJobPage();
        }

        private void ActivateTextureRow()
        {
            if (selectedRow == 6)
            {
                page = Page.Main;
                selectedRow = GetMainRowIndex("ASTC texture preparation");
                textureSelectionLoaded = false;
                uiNotice = string.Empty;
                return;
            }
            if (selectedRow == 4)
            {
                texturePreset = NextTexturePreset(texturePreset);
                uiNotice = "Quality preset set to " + texturePreset + "; it applies to the next cook.";
                return;
            }
            if (selectedRow == 5)
            {
                textureBlock = NextTextureBlock(textureBlock);
                uiNotice = "Block size set to " + textureBlock + "; a different block rebuilds the whole pack.";
                return;
            }
            if (selectedRow == 3)
            {
                page = Page.TextureDetails;
                selectedRow = 0;
                detailScroll = Vector2.zero;
                return;
            }
            if (selectedRow == 0)
            {
                // Preflight: a cook that would reproduce the committed pack must
                // not run, and a real rebuild has to be confirmed with the exact
                // consequences spelled out.
                bool ok = PortableRuntimeV2TextureCookJob.TryDescribePreparePlan(
                    texturePreset, textureBlock, "all", out texturePreflightAlreadyPrepared,
                    out texturePreflightDetail);
                if (!ok)
                {
                    uiNotice = texturePreflightDetail ?? "Preflight unavailable.";
                    return;
                }
                if (texturePreflightAlreadyPrepared)
                {
                    uiNotice = texturePreflightDetail + " · nothing to cook";
                    PushActivity(uiNotice);
                    return;
                }
                page = Page.TexturePrepareConfirm;
                selectedRow = 1;
                detailScroll = Vector2.zero;
                return;
            }
            if (selectedRow == 1 || selectedRow == 2)
            {
                string operation = selectedRow == 1 ? "verify" : "reload";
                string error;
                if (!PortableRuntimeV2TextureCookJob.TryStart(operation, texturePreset, textureBlock, "all", false, out error))
                {
                    uiNotice = "Texture job rejected: " + error;
                    return;
                }
                uiNotice = string.Empty;
                ResetActivity(operation + " started: " + texturePreset + " " + textureBlock);
                page = Page.JobStatus;
                jobReturnPage = Page.TextureActions;
                selectedRow = 0;
                detailScroll = Vector2.zero;
            }
        }

        private bool ActivateTextureConfirmPage()
        {
            if (page != Page.TexturePrepareConfirm)
                return false;
            if (selectedRow == 0)
            {
                string error;
                if (!PortableRuntimeV2TextureCookJob.TryStart(
                        "prepare", texturePreset, textureBlock, "all", false, out error))
                {
                    uiNotice = "Texture job rejected: " + error;
                    page = Page.TextureActions;
                    selectedRow = 0;
                    return true;
                }
                uiNotice = string.Empty;
                ResetActivity("texture cook started: " + texturePreset + " " + textureBlock);
                page = Page.JobStatus;
                jobReturnPage = Page.TextureActions;
                selectedRow = 0;
                detailScroll = Vector2.zero;
                return true;
            }
            page = Page.TextureActions;
            selectedRow = 0;
            return true;
        }

        private void ActivateActionRow(bool far)
        {
            if (!far)
            {
                if (selectedRow == 3) { page = Page.ArrayFreshActions; selectedRow = 2; return; }
                if (selectedRow >= 4)
                {
                    page = Page.Main;
                    selectedRow = GetMainRowIndex("Device Array preparation");
                    return;
                }
                StartJob(false, (PortableRuntimeV2RuntimeCookerPoc.JobOperation)selectedRow);
                return;
            }

            if (selectedRow == 0)
            {
                StartFarPrepareAll();
                return;
            }
            if (selectedRow == 1)
            {
                StartJob(true, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify);
                return;
            }
            if (selectedRow == 2)
            {
                StartJob(true, PortableRuntimeV2RuntimeCookerPoc.JobOperation.Reload);
                return;
            }
            page = Page.Main;
            selectedRow = GetMainRowIndex("FAR shared-cache preparation");
        }

        private void ActivateJobPage()
        {
            PortableRuntimeV2RuntimeCookerPoc.JobStatus status = GetDisplayedJobStatus();
            bool textureJob = status.Kind == "texture";
            if (!IsJobActive(status))
            {
                PortableRuntimeV2TextureCookJob.AcknowledgePrepareAllResult();
                page = jobReturnPage;
                selectedRow = 0;
                if (page == Page.TextureActions)
                    textureSelectionLoaded = false;
                return;
            }
            if (selectedRow == 0)
            {
                if (status.IsPaused)
                {
                    string error;
                    if (textureJob)
                    {
                        if (!PortableRuntimeV2TextureCookJob.TryResume(out error))
                            uiNotice = "Resume rejected: " + error;
                        else
                        {
                            uiNotice = string.Empty;
                            PushActivity("resumed paused cook");
                        }
                    }
                    else
                        PortableRuntimeV2RuntimeCookerPoc.Resume();
                }
                else if (!status.PauseRequested)
                {
                    if (textureJob)
                        PortableRuntimeV2TextureCookJob.RequestPause();
                    else
                        PortableRuntimeV2RuntimeCookerPoc.RequestPause();
                    PushActivity("pause requested");
                }
                return;
            }
            if (selectedRow == 1)
            {
                if (textureJob)
                    PortableRuntimeV2TextureCookJob.RequestCancel();
                else
                    PortableRuntimeV2RuntimeCookerPoc.RequestCancel();
                PushActivity("cancel requested");
                return;
            }
            // Back leaves the job running. Pausing is an explicit action now.
            page = jobReturnPage;
            selectedRow = 0;
            if (page == Page.TextureActions)
                textureSelectionLoaded = false;
        }

        private void ActivateFarRangeSelection()
        {
            if (selectedRow >= 0 && selectedRow <= 5)
            {
                AdjustSelectedValue(1);
                return;
            }

            switch (selectedRow)
            {
                case 6:
                    StartFarRangeJob(PortableRuntimeV2RuntimeCookerPoc.JobOperation.Prepare);
                    return;
                case 7:
                    StartFarRangeJob(PortableRuntimeV2RuntimeCookerPoc.JobOperation.Verify);
                    return;
                default:
                    GoBack();
                    return;
            }
        }

        private void ToggleSelectedOptimizationSetting()
        {
            string error;
            if (selectedRow == SettingsRowArray)
            {
                bool enabled = !PortableRuntimeV2DeviceOptimizationSettings.CombinedModelsArrayEnabled;
                if (PortableRuntimeV2DeviceOptimizationSettings.TrySetCombinedModelsArrayEnabled(enabled, out error))
                    uiNotice = "CombinedModels Array saved " + (enabled ? "ON." : "OFF; stock rendering selected.");
                else
                    uiNotice = "Setting rejected: " + error;
            }
            else if (selectedRow == SettingsRowFar)
            {
                bool enabled = !PortableRuntimeV2DeviceOptimizationSettings.RmbFarLodEnabled;
                if (PortableRuntimeV2DeviceOptimizationSettings.TrySetRmbFarLodEnabled(enabled, out error))
                    uiNotice = "RMB FAR LOD saved " + (enabled ? "ON." : "OFF; stock rendering selected.");
                else
                    uiNotice = "Setting rejected: " + error;
            }
            else if (selectedRow == SettingsRowAstc)
            {
                bool enabled = !PortableRuntimeV2DeviceOptimizationSettings.AstcTexturesEnabled;
                if (PortableRuntimeV2DeviceOptimizationSettings.TrySetAstcTexturesEnabled(enabled, out error))
                {
                    if (!enabled)
                    {
                        string downstreamError;
                        if (!PortableRuntimeV2DeviceOptimizationSettings.TrySetCombinedModelsArrayEnabled(false, out downstreamError) ||
                            !PortableRuntimeV2DeviceOptimizationSettings.TrySetRmbFarLodEnabled(false, out downstreamError))
                            uiNotice = "ASTC saved OFF; Array/FAR could not be disabled: " + downstreamError;
                        else
                            uiNotice = "ASTC world textures saved OFF; Array and FAR were switched off because their caches were built from ASTC pixels.";
                    }
                    else
                    {
                        uiNotice = "ASTC world textures saved ON; newly created world textures use the packed cache.";
                    }
                }
                else
                    uiNotice = "Setting rejected: " + error;
            }
            else if (selectedRow == SettingsRowFarDistance)
            {
                ChangeFarStartDistance(1);
            }
            else if (selectedRow == SettingsRowSnowVolume)
            {
                bool enabled = !PortableRuntimeV2RuntimeToggles.SnowCameraVolume;
                PortableRuntimeV2RuntimeToggles.SnowCameraVolume = enabled;
                uiNotice = enabled
                    ? "Optimized weather volume ON; applied to falling snow and rain."
                    : "Optimized weather volume OFF; the stock snow and rain fields are back.";
            }
            else if (selectedRow == SettingsRowBillboardLamp)
            {
                bool enabled = !PortableRuntimeV2BillboardLampLight.Enabled;
                PortableRuntimeV2BillboardLampLight.SetEnabled(enabled);
                uiNotice = enabled
                    ? "Billboard lamp light ON; street lamps light grass and trees again."
                    : "Billboard lamp light OFF; the nature batch skips the lamp loop (default).";
            }
        }

        private void ChangeFarStartDistance(int direction)
        {
            StepPendingFarDistance(direction);
        }

        private void ChangeDiagnosticArraySource(int direction)
        {
            PortableRuntimeV2CombinedModelsArraySource current =
                PortableRuntimeV2CombinedModelsArraySourceSelector.EffectiveExteriorSource;
            PortableRuntimeV2CombinedModelsArraySource next =
                PortableRuntimeV2CombinedModelsArraySourceSelector.Next(current, direction);
            if (PortableRuntimeV2CombinedModelsArraySourceSelector.TrySetDiagnosticSource(next, out string error))
            {
                uiNotice = "Selected " + PortableRuntimeV2CombinedModelsArraySourceSelector.GetSourceLabel(next) +
                    " for exterior owners in this session. Check the verified owner counts above.";
            }
            else
            {
                uiNotice = "Array source selection failed: " + error;
            }
        }

        private void StartFarRangeJob(PortableRuntimeV2RuntimeCookerPoc.JobOperation operation)
        {
            displayedJobSource = "poc";
            if (farRangeInventoryCount <= 0)
            {
                uiNotice = "FAR range rejected: " +
                    (farRangeInventoryError ?? "Arena2 RMB inventory is unavailable.");
                return;
            }

            ClampFarRangeStartIndex();
            string error;
            if (!PortableRuntimeV2RuntimeCookerPoc.TryStartFarConditionRangeJob(
                    operation,
                    farRangeClimate,
                    farRangeSeason,
                    farRangeWindowStyle,
                    farRangeStartIndex,
                    farRangeBatchSize,
                    out error))
            {
                uiNotice = "Range job rejected: " + error;
                selectedRow = 4;
                return;
            }

            uiNotice = string.Empty;
            ResetActivity("FAR range " + operation + " [" + farRangeStartIndex + "," +
                GetFarRangeEndIndex(farRangeStartIndex) + ")");
            jobReturnPage = Page.FarRangeActions;
            page = Page.JobStatus;
            selectedRow = 0;
            detailScroll = Vector2.zero;
        }

        private void StartFarPrepareAll()
        {
            displayedJobSource = "poc";
            string error;
            if (!PortableRuntimeV2RuntimeCookerPoc.TryStartFarPrepareAll(out error))
            {
                uiNotice = "Prepare All FAR rejected: " + error;
                page = Page.FarActions;
                selectedRow = 0;
                return;
            }

            uiNotice = string.Empty;
            ResetActivity("Prepare All FAR / Resume started");
            jobReturnPage = Page.FarActions;
            page = Page.JobStatus;
            selectedRow = 0;
            detailScroll = Vector2.zero;
        }

        private void OpenFarRangeActions()
        {
            page = Page.FarRangeActions;
            selectedRow = 0;
            farRangeInventoryCount = -1;
            farRangeInventoryError = null;

            int count;
            string error;
            if (!PortableRuntimeV2RuntimeCookerPoc.TryGetFarConditionInventoryCount(out count, out error))
            {
                farRangeInventoryCount = 0;
                farRangeInventoryError = error ?? "Arena2 RMB inventory is unavailable.";
                uiNotice = "FAR inventory unavailable: " + farRangeInventoryError;
                farRangeStartIndex = 0;
                return;
            }

            farRangeInventoryCount = count;
            ClampFarRangeStartIndex();
            uiNotice = string.Empty;
        }

        private int GetLastFarRangeStartIndex()
        {
            if (farRangeInventoryCount <= 0 || farRangeBatchSize <= 0)
                return 0;
            return ((farRangeInventoryCount - 1) / farRangeBatchSize) * farRangeBatchSize;
        }

        private int GetFarRangeEndIndex(int startIndex)
        {
            if (farRangeInventoryCount <= 0)
                return 0;
            return (int)Math.Min((long)farRangeInventoryCount, (long)startIndex + farRangeBatchSize);
        }

        private int GetPreviousFarRangeStartIndex()
        {
            return Math.Max(0, farRangeStartIndex - farRangeBatchSize);
        }

        private int GetNextFarRangeStartIndex()
        {
            int lastStartIndex = GetLastFarRangeStartIndex();
            long next = (long)farRangeStartIndex + farRangeBatchSize;
            return (int)Math.Min(lastStartIndex, next);
        }

        private void ClampFarRangeStartIndex()
        {
            farRangeStartIndex = Mathf.Clamp(farRangeStartIndex, 0, GetLastFarRangeStartIndex());
        }

        private void StartPrepareAllFromMain()
        {
            string error;
            if (!PortableRuntimeV2TextureCookJob.TryStartPrepareAll(texturePreset, textureBlock, "all", out error))
            {
                uiNotice = "Prepare all rejected: " + error;
                return;
            }
            uiNotice = string.Empty;
            ResetActivity("prepare all started: " + texturePreset + " " + textureBlock);
            page = Page.JobStatus;
            jobReturnPage = Page.Main;
            selectedRow = 0;
            detailScroll = Vector2.zero;
        }

        private void StartJob(bool far, PortableRuntimeV2RuntimeCookerPoc.JobOperation operation)
        {
            displayedJobSource = "poc";
            string error;
            bool started = far
                ? PortableRuntimeV2RuntimeCookerPoc.TryStartFarJob(operation, out error)
                : PortableRuntimeV2RuntimeCookerPoc.TryStartArrayJob(operation, out error);
            if (!started)
            {
                uiNotice = "Job start rejected: " + error;
                page = far ? Page.FarActions : Page.ArrayActions;
                selectedRow = 0;
                return;
            }

            uiNotice = string.Empty;
            ResetActivity((far ? "FAR " : "Array ") + operation + " started");
            jobReturnPage = far ? Page.FarActions : Page.ArrayActions;
            page = Page.JobStatus;
            selectedRow = 0;
        }

        private void OpenActions(bool far)
        {
            page = far ? Page.FarActions : Page.ArrayActions;
            selectedRow = 0;
        }

        private void OpenCache()
        {
            page = Page.CacheDetails;
            selectedRow = 0;
            detailScroll = Vector2.zero;
            cacheDetails = PortableRuntimeV2RuntimeCookerPoc.GetCacheDetails();
        }

        private void OpenOptimizationSettings()
        {
            page = Page.OptimizationSettings;
            selectedRow = 0;
        }

        private void GoBack()
        {
            if (page == Page.OptimizationSettings)
                CommitPendingFarDistance(); // A draft must not be lost behind Back.
#if UNITY_EDITOR || PORTABLE_RUNTIME_V2_FPS_BOTTLENECK_DIAGNOSTICS
            if (page == Page.FpsDiagnostics) { page = Page.OptimizationSettings; selectedRow = SettingsRowFpsDiagnostics; return; }
#endif
            if (page == Page.ArrayFreshActions) { page = Page.ArrayActions; selectedRow = 3; return; }
            if (page == Page.ConfirmFreshArray) { page = Page.ArrayFreshActions; selectedRow = 2; return; }

            if (page == Page.TexturePrepareConfirm) { page = Page.TextureActions; selectedRow = 0; return; }

            if (page == Page.JobStatus)
            {
                // Leaving the job page never pauses or cancels: the job keeps
                // running and stays visible as the persistent current-job line.
                PortableRuntimeV2TextureCookJob.AcknowledgePrepareAllResult();
                page = jobReturnPage;
                selectedRow = 0;
                if (page == Page.TextureActions)
                    textureSelectionLoaded = false;
                return;
            }

            if (page == Page.Main)
            {
                BeginContinue();
                return;
            }

            if (page == Page.FarRangeActions)
            {
                page = Page.FarActions;
                selectedRow = 1;
                uiNotice = string.Empty;
                return;
            }

            if (page == Page.TextureDetails) { page = Page.TextureActions; selectedRow = 3; return; }

#if PORTABLE_RUNTIME_V2_ARRAY_SOURCE_SELECTOR_DIAGNOSTIC && !PORTABLE_RUNTIME_V2_COMPACT_DEVICE_GENERATED_RELEASE
            page = Page.Main;
            selectedRow = 0;
#else
            if (page == Page.TextureActions) { page = Page.Main; selectedRow = GetMainRowIndex("ASTC texture preparation"); textureSelectionLoaded = false; return; }
            if (page == Page.ArrayActions) { page = Page.Main; selectedRow = GetMainRowIndex("Device Array preparation"); return; }
            if (page == Page.FarActions) { page = Page.Main; selectedRow = GetMainRowIndex("FAR shared-cache preparation"); return; }
            if (page == Page.CacheDetails) { page = Page.Main; selectedRow = GetMainRowIndex("Cache details"); return; }
            if (page == Page.OptimizationSettings) { page = Page.Main; selectedRow = GetMainRowIndex("Optimization settings"); return; }
            page = Page.Main;
            selectedRow = 0;
#endif
        }

        private void BeginContinue()
        {
            pendingContinue = true;
        }

        private void ContinueToOriginalStartScreen()
        {
            visible = false;
            /* An uncommitted slider draft must not survive leaving the page:
             * the next direction-0 frame after reopening would persist it
             * without the user confirming it. */
            pendingDetailBlocks = -1;

            if (returnToStartupWindowOnClose)
            {
                DaggerfallUI ui = DaggerfallUI.HasInstance ? DaggerfallUI.Instance : null;
                if (startupWindow != null && ui != null && ui.UserInterfaceManager != null &&
                    ui.UserInterfaceManager.TopWindow == null)
                    ui.UserInterfaceManager.PushWindow(startupWindow);
                returnToStartupWindowOnClose = false;
            }
        }

        private bool AnyMenuControlHeld()
        {
            if (ReadMenuKey(KeyCode.JoystickButton0) || ReadMenuKey(KeyCode.JoystickButton1) ||
                ReadMenuKey(KeyCode.JoystickButton6) || ReadMenuKey(KeyCode.JoystickButton7) ||
                ReadMenuKey(DpadUp) || ReadMenuKey(DpadDown) ||
                ReadMenuKey(DpadLeft) || ReadMenuKey(DpadRight) ||
                ReadMenuKey(KeyCode.UpArrow) || ReadMenuKey(KeyCode.DownArrow) ||
                ReadMenuKey(KeyCode.LeftArrow) || ReadMenuKey(KeyCode.RightArrow) ||
                ReadMenuKey(KeyCode.Return) || ReadMenuKey(KeyCode.Space) || ReadMenuKey(KeyCode.Escape) ||
                ReadMenuMouse(0) || ReadMenuMouse(1) || ReadMenuMouse(2))
                return true;
            return Mathf.Abs(ReadMenuAxis("Axis1")) >= NavigationThreshold ||
                   Mathf.Abs(ReadMenuAxis("Axis2")) >= NavigationThreshold ||
                   Mathf.Abs(ReadMenuAxis("Axis5")) >= NavigationThreshold;
        }

        private static bool Pressed(KeyCode key)
        {
            return ReadMenuKeyDown(key);
        }

        private static bool Pressed(KeyCode first, KeyCode second)
        {
            return ReadMenuKeyDown(first) || ReadMenuKeyDown(second);
        }

        private static bool Pressed(KeyCode first, KeyCode second, KeyCode third)
        {
            return ReadMenuKeyDown(first) || ReadMenuKeyDown(second) || ReadMenuKeyDown(third);
        }

        private static bool IsKnownTexturePreset(string value)
        {
            return value == "fast" || value == "medium" || value == "thorough";
        }

        private static bool IsKnownTextureBlock(string value)
        {
            return value == "6x6" || value == "8x8" || value == "12x12";
        }

        private static string NextTexturePreset(string value)
        {
            return value == "fast" ? "medium" : value == "medium" ? "thorough" : "fast";
        }

        private static string NextTextureBlock(string value)
        {
            return value == "6x6" ? "8x8" : value == "8x8" ? "12x12" : "6x6";
        }

        private string DescribeCommittedTexturePack()
        {
            try
            {
                PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                    PortableRuntimeV2PreparationDependency.Load(
                        PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                if (!string.IsNullOrEmpty(snapshot.Error))
                    return "unreadable dependency record (" + snapshot.Error + ")";
                if (string.IsNullOrEmpty(snapshot.TextureGeneration))
                    return "none";
                // 12 hash characters keep the row inside a 640x480 body line;
                // the full generation lives on the texture details page.
                return snapshot.TextureCount.ToString("N0", CultureInfo.InvariantCulture) + " records · " +
                    (snapshot.TexturePreset ?? "?") + " " + (snapshot.TextureBlock ?? "?") +
                    " · source " + (snapshot.TextureVariant ?? "unrecorded") +
                    " · gen " + PortableRuntimeV2PreparationDependency.ShortGeneration(snapshot.TextureGeneration);
            }
            catch (Exception exception)
            {
                return "unavailable (" + exception.GetType().Name + ")";
            }
        }

        private void SyncTextureSelectionFromDependency()
        {
            textureCommittedSummary = DescribeCommittedTexturePack();
            // Adopt the committed preset/block once per session. Afterwards the
            // owner's selection wins until a cook commits it.
            if (textureSelectionInitialized)
                return;
            try
            {
                PortableRuntimeV2PreparationDependency.Snapshot snapshot =
                    PortableRuntimeV2PreparationDependency.Load(
                        PortableRuntimeV2RuntimeCookerPoc.TexturePrepareRoot);
                if (!string.IsNullOrEmpty(snapshot.Error))
                    return;
                if (IsKnownTexturePreset(snapshot.TexturePreset) && snapshot.TexturePreset != texturePreset)
                    texturePreset = snapshot.TexturePreset;
                if (IsKnownTextureBlock(snapshot.TextureBlock) && snapshot.TextureBlock != textureBlock)
                    textureBlock = snapshot.TextureBlock;
                textureSelectionInitialized = true;
            }
            catch (Exception)
            {
                // The page keeps its current selection when the record is not readable.
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
                return;
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(0.91f, 0.96f, 0.92f) },
            };
            rowStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true,
                normal = { textColor = new Color(0.82f, 0.87f, 0.89f) },
            };
            selectedRowStyle = new GUIStyle(rowStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
            };
            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.74f, 0.80f, 0.83f) },
            };
            smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(0.70f, 0.78f, 0.82f) },
            };
            detailStyle = new GUIStyle(smallStyle)
            {
                fontSize = 14,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
            };
            journalStyle = new GUIStyle(detailStyle)
            {
                fontSize = 15,
                wordWrap = false,
                clipping = TextClipping.Clip,
                fixedHeight = 0f,
            };
            singleLineStyle = new GUIStyle(smallStyle)
            {
                wordWrap = false,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.MiddleLeft,
            };
        }
    }
}
#endif
