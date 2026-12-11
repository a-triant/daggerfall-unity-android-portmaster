using System;
using System.Collections;
using System.Globalization;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using UnityEngine;
using UnityEngine.UI;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Full-screen loading card for dungeon entry and save loading. The heavy
    /// dungeon build blocks the main thread, so the card is shown one frame
    /// before the work starts; it stays visible until the world is ready.
    /// It only renders UI and never changes game state.
    /// </summary>
    public sealed class PortableRuntimeV2LoadingOverlay : MonoBehaviour
    {
        private static PortableRuntimeV2LoadingOverlay instance;
        private static bool installed;

        private GameObject root;
        private Text label;
        private bool visible;
        private bool waitForDungeon;
        private bool saveLoadCompleted;
        private int shownFrame;
        private float shownAt;
        private float nextDot;
        private FPSCrosshair crosshair;
        private bool crosshairWasEnabled;
        private bool hold;
        private float loadCompletedAt;
        private float hideAfter;

        // Frame-settle gate for the save-load card. The world keeps building for
        // a while after a save load, so hiding on a timer showed the player a
        // frozen picture; the card now stays until the frames are actually
        // smooth, bounded by SettleGiveUpSeconds so a permanently slow frame can
        // never keep it up.
        private int settledFrames;
        private float lastFrameAt;
        // 80 ms / 45 frames never became true on the device: a dungeon load
        // produces 100-5000 ms frames, so the counter reset forever and the card
        // always fell through to its give-up timer. 250 ms over two frames does
        // happen once the world is built.
        private const float SettleFrameSeconds = 0.250f;
        // The card no longer waits a fixed eight seconds before it may lift.
        // Eight seconds was a floor, not a ceiling: a save that was ready in
        // three still cost eleven. The settle requirement below already proves
        // the world stopped hitching, so the floor is only a flicker guard.
        private const int SettleFrameCount = 2;
        private const float SettleGiveUpSeconds = 15f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (installed)
                return;
            installed = true;
            var host = new GameObject("PortableRuntimeV2LoadingOverlay");
            UnityEngine.Object.DontDestroyOnLoad(host);
            instance = host.AddComponent<PortableRuntimeV2LoadingOverlay>();
        }

        private void OnEnable()
        {
            SaveLoadManager.OnStartLoad += HandleStartLoad;
            SaveLoadManager.OnLoad += HandleLoadCompleted;
        }

        private void OnDisable()
        {
            SaveLoadManager.OnStartLoad -= HandleStartLoad;
            SaveLoadManager.OnLoad -= HandleLoadCompleted;
        }

        public static void ShowDungeon()
        {
            if (instance == null)
                Install();
            instance.Show(true);
        }

        public static void ShowSave()
        {
            if (instance == null)
                Install();
            instance.Show(false);
        }

        /// <summary>
        /// Keeps the card up while a covered drain is still running.
        /// </summary>
        public static void Hold()
        {
            if (instance != null)
                instance.hold = true;
        }

        public static void Release()
        {
            if (instance != null)
                instance.hold = false;
        }

        private void HandleStartLoad(SaveData_v1 saveData)
        {
            Show(false);
        }

        private void HandleLoadCompleted(SaveData_v1 saveData)
        {
            saveLoadCompleted = true;
            loadCompletedAt = Time.realtimeSinceStartup;
            // The world keeps streaming after OnLoad - on this device that runs
            // for tens of seconds and shows up as a freeze on the first picture.
            // The card holds a short flicker guard (DFU_LOAD_CARD_SECONDS, 2 s by
            // default) and then, on top of that, until the frames have actually
            // settled, so the streaming hitch happens behind the card instead of
            // on the player's screen. The guard used to be 8 s, which a ready
            // save still had to sit through.
            hideAfter = Time.realtimeSinceStartup + LoadCardSeconds;
        }

        private static float loadCardSeconds = -1f;

        private static float LoadCardSeconds
        {
            get
            {
                if (loadCardSeconds < 0f)
                {
                    float value;
                    string raw = System.Environment.GetEnvironmentVariable("DFU_LOAD_CARD_SECONDS");
                    if (!string.IsNullOrEmpty(raw) &&
                        float.TryParse(raw, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out value) &&
                        value >= 0f && value <= 60f)
                        loadCardSeconds = value;
                    else
                        loadCardSeconds = 2f;
                }
                return loadCardSeconds;
            }
        }

        private static readonly bool CardDisabled = true;

        private void Show(bool waitForWorld)
        {
            // Loading card disabled on request: a measured save load costs ~31 s
            // of engine work and no managed signal marks the moment the world is
            // really presented, so every card variant either dropped in the
            // middle of the load or covered live gameplay.  The class is kept
            // intact - including its reference to the Unity UI types - so the
            // engine module set, and therefore libunity, stay identical to the
            // qualified families.
            if (CardDisabled)
                return;
            EnsureBuilt();
            if (root == null)
                return;
            visible = true;
            waitForDungeon = waitForWorld;
            saveLoadCompleted = false;
            loadCompletedAt = 0f;
            hideAfter = 0f;
            shownFrame = Time.frameCount;
            shownAt = Time.realtimeSinceStartup;
            nextDot = 0f;
            if (label != null)
                label.text = "LOADING";
            root.SetActive(true);
            SuppressCrosshair();
        }

        private void Hide()
        {
            visible = false;
            if (root != null)
                root.SetActive(false);
            RestoreCrosshair();
        }

        /// <summary>
        /// The crosshair is drawn from OnGUI, which composites over every
        /// ScreenSpaceOverlay canvas, so the loading card cannot cover it. The
        /// only clean answer is to switch the component off while the card is
        /// up and put it back exactly as it was.
        /// </summary>
        private void SuppressCrosshair()
        {
            try
            {
                if (crosshair == null)
                {
                    GameManager gameManager = GameManager.Instance;
                    if (gameManager != null && gameManager.PlayerObject != null)
                        crosshair = gameManager.PlayerObject.GetComponentInChildren<FPSCrosshair>(true);
                    if (crosshair == null)
                        crosshair = UnityEngine.Object.FindObjectOfType<FPSCrosshair>();
                }
                if (crosshair == null)
                    return;
                crosshairWasEnabled = crosshair.enabled;
                crosshair.enabled = false;
            }
            catch (Exception) { }
        }

        /// <summary>
        /// True once the last SettleFrameCount frames all came in under
        /// SettleFrameSeconds, i.e. the world has stopped hitching behind the
        /// card. Evaluated once per frame from Update.
        /// </summary>
        private bool FramesSettled()
        {
            float now = Time.realtimeSinceStartup;
            float delta = lastFrameAt > 0f ? now - lastFrameAt : float.MaxValue;
            lastFrameAt = now;
            if (delta < SettleFrameSeconds)
                ++settledFrames;
            else
                settledFrames = 0;
            return settledFrames >= SettleFrameCount;
        }

        /// <summary>
        /// True when the streaming world has finished initialising for the
        /// loaded save. The card must not lift while the location is still
        /// being assembled, otherwise the player sees a few frames of a
        /// half-built world and then a stall.
        /// </summary>
        private static bool WorldInitialized()
        {
            try
            {
                GameManager gameManager = GameManager.Instance;
                return gameManager != null && gameManager.StreamingWorld != null &&
                    gameManager.StreamingWorld.IsInit;
            }
            catch (Exception)
            {
                return true;
            }
        }

        private void RestoreCrosshair()
        {
            try
            {
                if (crosshair != null)
                    crosshair.enabled = crosshairWasEnabled;
            }
            catch (Exception) { }
        }

        private void Update()
        {
            if (!visible)
                return;
            if (hold)
            {
                // A covered drain is still running; keep the card and its dots.
            }
            else if (Time.frameCount - shownFrame >= 3)
            {
                bool inside = false;
                bool playerReady = false;
                try
                {
                    GameManager gameManager = GameManager.Instance;
                    playerReady = gameManager != null && gameManager.PlayerObject != null;
                    inside = playerReady && gameManager.PlayerEnterExit != null &&
                        gameManager.PlayerEnterExit.IsPlayerInsideDungeon;
                }
                catch (Exception) { }

                if (waitForDungeon && inside)
                {
                    Hide();
                    return;
                }
                if (!waitForDungeon && saveLoadCompleted && playerReady &&
                    Time.realtimeSinceStartup >= hideAfter)
                {
                    // A save that was made inside a dungeon is followed by the
                    // dungeon transition, which shows the card again. Hiding in
                    // between produced a visible "appears, disappears, appears"
                    // that reads as a hang. Hold the card until the player is
                    // actually inside something, with a short fallback for
                    // outdoor saves.
                    bool insideWorld = inside;
                    try
                    {
                        GameManager gameManager = GameManager.Instance;
                        insideWorld = insideWorld ||
                            (gameManager != null && gameManager.PlayerEnterExit != null &&
                             gameManager.PlayerEnterExit.IsPlayerInside);
                    }
                    catch (Exception) { }
                    bool settled = FramesSettled();
                    bool worldReady = WorldInitialized();
                    // Either signal alone is enough once the frames have calmed
                    // down: StreamingWorld.IsInit never became true during a
                    // measured dungeon load, and requiring both kept the card up
                    // until the give-up timer fired.
                    if (settled && (insideWorld || worldReady))
                    {
                        Debug.Log("[PRV2 CARD] hide settled=1 world=" + (worldReady ? 1 : 0) +
                            " inside=" + (insideWorld ? 1 : 0) +
                            " age=" + (Time.realtimeSinceStartup - shownAt).ToString("F1") +
                            " waitForDungeon=0");
                        Hide();
                        return;
                    }
                    if (Time.realtimeSinceStartup - shownAt > SettleGiveUpSeconds)
                    {
                        Debug.Log("[PRV2 CARD] hide give-up settled=" + (settled ? 1 : 0) +
                            " world=" + (worldReady ? 1 : 0) + " inside=" +
                            (insideWorld ? 1 : 0) + " age=" +
                            (Time.realtimeSinceStartup - shownAt).ToString("F1"));
                        Hide();
                        return;
                    }
                }
                if (Time.realtimeSinceStartup - shownAt > 180f)
                {
                    Hide();
                    return;
                }
            }

            if (label != null && Time.realtimeSinceStartup >= nextDot)
            {
                nextDot = Time.realtimeSinceStartup + 0.35f;
                int dots = (int)((Time.realtimeSinceStartup - shownAt) / 0.35f) % 4;
                label.text = "LOADING" + new string('.', dots);
            }
        }

        private void EnsureBuilt()
        {
            if (root != null)
                return;

            root = new GameObject("LoadingCard");
            root.transform.SetParent(transform, false);

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 480f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject backdrop = new GameObject("Backdrop");
            backdrop.transform.SetParent(root.transform, false);
            Image image = backdrop.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;

            label = CreateText(root.transform, "LOADING", 26, new Vector2(0f, 44f));
            root.SetActive(false);
        }

        private static Text CreateText(Transform parent, string value, int size, Vector2 offset)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.text = value;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.92f, 0.92f, 0.92f, 1f);
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.font = LoadFont();
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(560f, 40f);
            rect.anchoredPosition = offset;
            return text;
        }

        private static Font LoadFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                try { font = Font.CreateDynamicFontFromOSFont("Arial", 24); }
                catch (Exception) { font = null; }
            }
            return font;
        }
    }
}
