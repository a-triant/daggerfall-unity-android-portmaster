#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.PortableRuntimeV2
{
    /// <summary>
    /// Development-only observer for existing DFU lifecycle events. It owns no
    /// stock resources and contains no Update loop, renderer, or cleanup path.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    internal sealed class PortableRuntimeV2LifecycleObserver : MonoBehaviour
    {
        private static GameObject observerObject;

        private bool subscribed;
        private bool loadInProgress;
        private PortableRuntimeV2WorldGenerationReason pendingTransitionReason;

        private void Awake()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
            {
                enabled = false;
                return;
            }

            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled || subscribed)
                return;

            DaggerfallUnity.OnReady += DaggerfallUnity_OnReady;
            StreamingWorld.OnReady += StreamingWorld_OnReady;
            StreamingWorld.OnPreInitWorld += StreamingWorld_OnPreInitWorld;
            StreamingWorld.OnInitWorld += StreamingWorld_OnInitWorld;
            StreamingWorld.OnUpdateTerrainsStart += StreamingWorld_OnUpdateTerrainsStart;
            StreamingWorld.OnUpdateTerrainsEnd += StreamingWorld_OnUpdateTerrainsEnd;
            StreamingWorld.OnClearStreamingWorld += StreamingWorld_OnClearStreamingWorld;
            StreamingWorld.OnTeleportToCoordinates += StreamingWorld_OnTeleportToCoordinates;
            StreamingWorld.OnFloatingOriginChange += StreamingWorld_OnFloatingOriginChange;

            PlayerEnterExit.OnPreTransition += PlayerEnterExit_OnPreTransition;
            PlayerEnterExit.OnTransitionInterior += PlayerEnterExit_OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior += PlayerEnterExit_OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior += PlayerEnterExit_OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionDungeonExterior += PlayerEnterExit_OnTransitionDungeonExterior;
            PlayerEnterExit.OnFailedTransition += PlayerEnterExit_OnFailedTransition;

            StartGameBehaviour.OnNewGame += StartGameBehaviour_OnNewGame;
            SaveLoadManager.OnStartLoad += SaveLoadManager_OnStartLoad;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
            subscribed = true;
        }

        private void OnDisable()
        {
            if (!subscribed)
                return;

            DaggerfallUnity.OnReady -= DaggerfallUnity_OnReady;
            StreamingWorld.OnReady -= StreamingWorld_OnReady;
            StreamingWorld.OnPreInitWorld -= StreamingWorld_OnPreInitWorld;
            StreamingWorld.OnInitWorld -= StreamingWorld_OnInitWorld;
            StreamingWorld.OnUpdateTerrainsStart -= StreamingWorld_OnUpdateTerrainsStart;
            StreamingWorld.OnUpdateTerrainsEnd -= StreamingWorld_OnUpdateTerrainsEnd;
            StreamingWorld.OnClearStreamingWorld -= StreamingWorld_OnClearStreamingWorld;
            StreamingWorld.OnTeleportToCoordinates -= StreamingWorld_OnTeleportToCoordinates;
            StreamingWorld.OnFloatingOriginChange -= StreamingWorld_OnFloatingOriginChange;

            PlayerEnterExit.OnPreTransition -= PlayerEnterExit_OnPreTransition;
            PlayerEnterExit.OnTransitionInterior -= PlayerEnterExit_OnTransitionInterior;
            PlayerEnterExit.OnTransitionExterior -= PlayerEnterExit_OnTransitionExterior;
            PlayerEnterExit.OnTransitionDungeonInterior -= PlayerEnterExit_OnTransitionDungeonInterior;
            PlayerEnterExit.OnTransitionDungeonExterior -= PlayerEnterExit_OnTransitionDungeonExterior;
            PlayerEnterExit.OnFailedTransition -= PlayerEnterExit_OnFailedTransition;

            StartGameBehaviour.OnNewGame -= StartGameBehaviour_OnNewGame;
            SaveLoadManager.OnStartLoad -= SaveLoadManager_OnStartLoad;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
            subscribed = false;
        }

        private void OnDestroy()
        {
            if (observerObject == gameObject)
                observerObject = null;
        }

        private void DaggerfallUnity_OnReady()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.DaggerfallUnityReady);
                EnsureExteriorContentObserved();
            });
        }

        private void StreamingWorld_OnReady()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.StreamingWorldReady);
                PortableRuntimeV2Generation.EnsureInitialWorldGeneration(Now);
                EnsureExteriorContentObserved();
            });
        }

        private void StreamingWorld_OnPreInitWorld()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.StreamingWorldPreInit);
            });
        }

        private void StreamingWorld_OnInitWorld()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.StreamingWorldInit);
            });
        }

        private void StreamingWorld_OnUpdateTerrainsStart()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TerrainUpdateStarted);
                PortableRuntimeV2Generation.AdvanceVisibilityRevision(
                    PortableRuntimeV2VisibilityReason.TerrainWindowUpdate,
                    Now);
            });
        }

        private void StreamingWorld_OnUpdateTerrainsEnd()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TerrainUpdateCompleted);
            });
        }

        private void StreamingWorld_OnClearStreamingWorld()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.StreamingWorldCleared);
            });
        }

        private void StreamingWorld_OnTeleportToCoordinates(global::DaggerfallConnect.Utility.DFPosition worldPosition)
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TeleportObserved);

                // Save-load reconstruction owns the enclosing reset. The
                // nested respawn teleport must not create a second generation.
                if (!loadInProgress)
                {
                    PortableRuntimeV2Generation.AdvanceWorldGeneration(
                        PortableRuntimeV2WorldGenerationReason.ExteriorMapContextReplacement,
                        Now);
                }
            });
        }

        private void StreamingWorld_OnFloatingOriginChange()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.FloatingOriginChanged);
                PortableRuntimeV2Generation.AdvanceVisibilityRevision(
                    PortableRuntimeV2VisibilityReason.FloatingOriginChange,
                    Now);
            });
        }

        private void PlayerEnterExit_OnPreTransition(PlayerEnterExit.TransitionEventArgs args)
        {
            Observe(delegate
            {
                pendingTransitionReason = GetWorldGenerationReason(args == null
                    ? PlayerEnterExit.TransitionType.NotDefined
                    : args.TransitionType);
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TransitionStarted);
            });
        }

        private void PlayerEnterExit_OnTransitionInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            CompleteTransition(
                PortableRuntimeV2WorldGenerationReason.EnterBuildingInterior);
        }

        private void PlayerEnterExit_OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            CompleteTransition(
                PortableRuntimeV2WorldGenerationReason.LeaveBuildingInterior);
        }

        private void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            CompleteTransition(
                PortableRuntimeV2WorldGenerationReason.EnterDungeon);
        }

        private void PlayerEnterExit_OnTransitionDungeonExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            CompleteTransition(
                PortableRuntimeV2WorldGenerationReason.LeaveDungeon);
        }

        private void PlayerEnterExit_OnFailedTransition(PlayerEnterExit.TransitionEventArgs args)
        {
            Observe(delegate
            {
                pendingTransitionReason = PortableRuntimeV2WorldGenerationReason.Unknown;
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TransitionFailed);
            });
        }

        private void StartGameBehaviour_OnNewGame()
        {
            Observe(delegate
            {
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.NewGameStarted);
                PortableRuntimeV2Generation.AdvanceWorldGeneration(
                    PortableRuntimeV2WorldGenerationReason.NewGameReconstruction,
                    Now);
                EnsureExteriorContentObserved();
            });
        }

        private void SaveLoadManager_OnStartLoad(SaveData_v1 saveData)
        {
            Observe(delegate
            {
                loadInProgress = true;
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.SaveLoadStarted);
                PortableRuntimeV2Generation.AdvanceWorldGeneration(
                    PortableRuntimeV2WorldGenerationReason.SaveLoadReconstruction,
                    Now);
            });
        }

        private void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            Observe(delegate
            {
                loadInProgress = false;
                pendingTransitionReason = PortableRuntimeV2WorldGenerationReason.Unknown;
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.SaveLoadCompleted);
                EnsureExteriorContentObserved();
            });
        }

        private void EnsureExteriorContentObserved()
        {
            string error;
            if (!PortableRuntimeV2ExteriorVisualContentAuthority.EnsureCurrentExteriorContentObserved(out error))
                PortableRuntimeV2Diagnostics.RecordObserverError();
        }

        private void CompleteTransition(PortableRuntimeV2WorldGenerationReason reason)
        {
            Observe(delegate
            {
                if (pendingTransitionReason != PortableRuntimeV2WorldGenerationReason.Unknown &&
                    pendingTransitionReason != reason)
                {
                    PortableRuntimeV2Diagnostics.RecordObserverError();
                }
                pendingTransitionReason = PortableRuntimeV2WorldGenerationReason.Unknown;
                PortableRuntimeV2Diagnostics.RecordLifecycleBoundary(
                    PortableRuntimeV2LifecycleBoundary.TransitionCompleted);

                // A load already advanced the generation before reconstruction;
                // its nested interior/dungeon success event only closes the
                // observed lifecycle boundary.
                if (!loadInProgress)
                {
                    PortableRuntimeV2Generation.AdvanceWorldGeneration(reason, Now);
                }
            });
        }

        private void Observe(Action action)
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled)
                return;

            try
            {
                action();
            }
            catch (Exception)
            {
                // Never propagate instrumentation failures into stock DFU
                // transition, save, or streaming callbacks.
                PortableRuntimeV2Diagnostics.RecordObserverError();
            }
        }

        private static PortableRuntimeV2WorldGenerationReason GetWorldGenerationReason(
            PlayerEnterExit.TransitionType transitionType)
        {
            switch (transitionType)
            {
                case PlayerEnterExit.TransitionType.ToBuildingInterior:
                    return PortableRuntimeV2WorldGenerationReason.EnterBuildingInterior;
                case PlayerEnterExit.TransitionType.ToBuildingExterior:
                    return PortableRuntimeV2WorldGenerationReason.LeaveBuildingInterior;
                case PlayerEnterExit.TransitionType.ToDungeonInterior:
                    return PortableRuntimeV2WorldGenerationReason.EnterDungeon;
                case PlayerEnterExit.TransitionType.ToDungeonExterior:
                    return PortableRuntimeV2WorldGenerationReason.LeaveDungeon;
                default:
                    return PortableRuntimeV2WorldGenerationReason.Unknown;
            }
        }

        private static double Now
        {
            get { return Time.realtimeSinceStartup; }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (!PortableRuntimeV2Config.InstrumentationEnabled || observerObject != null)
                return;

            observerObject = new GameObject(PortableRuntimeV2Config.LifecycleObserverObjectName);
            observerObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(observerObject);
            observerObject.AddComponent<PortableRuntimeV2LifecycleObserver>();
        }
#endif
    }
}
#endif
