// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Script to play weather effects over player.
    /// Allows weather to be attached elsewhere than a child of player (such as exterior parent).
    /// In multiplayer do not sync weather particle effects to other players.
    /// </summary>
    [RequireComponent(typeof(PlayerGPS))]
    [RequireComponent(typeof(PlayerEnterExit))]
    public class PlayerWeather : MonoBehaviour
    {
        public GameObject RainParticles;
        public GameObject SnowParticles;
        public WeatherType WeatherType = WeatherType.Sunny;
        public PlayerGPS PlayerGps { get; private set; }
        public byte[] ClimateWeathers;

        PlayerEnterExit playerEnterExit;
        WeatherType _currentWeatherType = WeatherType.Sunny;
        DFLocation.ClimateBaseType currentClimateType = DFLocation.ClimateBaseType.None;
        bool isInside = false;
        private RK3326WeatherParticlePartition snowPartition;
        private bool snowPartitionAttempted;

        void Start()
        {
            PlayerGps = GetComponent<PlayerGPS>();
            playerEnterExit = GetComponent<PlayerEnterExit>();
            if (RainParticles) RainParticles.SetActive(false);
            if (SnowParticles) SnowParticles.SetActive(false);
            ClimateWeathers = new byte[6];
            UpdateRkWeatherPartition();
        }

        void Update()
        {
            ForceWeatherIfRequested();

            if (PortableRuntimeV2RK3326Profile.IsActive || snowPartition != null || snowPartitionAttempted)
                UpdateRkWeatherPartition();
            // Update weather if context changes
            if (WeatherType != _currentWeatherType ||
                playerEnterExit.IsPlayerInside != isInside ||
                PlayerGps.ClimateSettings.ClimateType != currentClimateType)
            {
                isInside = playerEnterExit.IsPlayerInside;
                currentClimateType = PlayerGps.ClimateSettings.ClimateType;
                _currentWeatherType = WeatherType;
                SetWeather();
            }
        }

        static string forcedWeather;
        static float nextWeatherForce;
        static bool forcedWeatherApplied;
        static bool rainBudgetApplied;

        /// <summary>
        /// Lab switch for weather performance work. DFU_FORCE_WEATHER=snow|rain
        /// keeps that weather active so comparison runs do not depend on the
        /// random weather roll; DFU_FORCE_SNOW=1 remains an alias.
        /// </summary>
        void ForceWeatherIfRequested()
        {
            if (forcedWeather == null)
            {
                forcedWeather = string.Empty;
                try
                {
                    string value = System.Environment.GetEnvironmentVariable("DFU_FORCE_WEATHER");
                    if (string.IsNullOrEmpty(value) &&
                        System.Environment.GetEnvironmentVariable("DFU_FORCE_SNOW") == "1")
                        value = "snow";
                    forcedWeather = string.IsNullOrEmpty(value)
                        ? string.Empty
                        : value.Trim().ToLowerInvariant();
                }
                catch (System.Exception)
                {
                }

                // A save load restores its own weather right after the world
                // comes up, so wait for that to finish before forcing ours.
                if (forcedWeather.Length > 0)
                    nextWeatherForce = Time.realtimeSinceStartup + 8f;
            }
            if (forcedWeather.Length == 0 || forcedWeatherApplied ||
                Time.realtimeSinceStartup < nextWeatherForce)
                return;

            nextWeatherForce = Time.realtimeSinceStartup + 5f;
            WeatherManager manager = GameManager.Instance != null ? GameManager.Instance.WeatherManager : null;
            if (manager == null)
                return;

            // Apply once. SetWeather clears and re-applies every weather effect,
            // and calling it repeatedly made the sky flip between its day and
            // night states every few seconds.
            forcedWeatherApplied = true;
            if (forcedWeather == "rain")
                manager.SetWeather(WeatherType.Rain);
            else
                manager.SetWeather(WeatherType.Snow);
        }

        /// <summary>
        /// Rain has no world collision, so the snow partition does not apply to
        /// it. Its cost is particle count and overdraw, which the same quality
        /// ladder scales down.
        /// </summary>
        void ApplyRainBudget()
        {
            if (rainBudgetApplied || RainParticles == null)
                return;
            rainBudgetApplied = true;

            int mode = RK3326WeatherParticlePartition.QualityMode;
            float scale = mode == 1 ? 0.7f : mode >= 2 ? 0.5f : 1f;
            if (scale >= 1f)
                return;

            foreach (ParticleSystem system in RainParticles.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission = system.emission;
                emission.rateOverTimeMultiplier *= scale;
                var main = system.main;
                main.maxParticles = Mathf.Max(1, (int)(main.maxParticles * scale));
            }
            Debug.Log("[RK3326 RAIN] budgetScale=" + scale.ToString("F1"));
        }

        void UpdateRkWeatherPartition()        {
            bool enabled = ShouldUseOptimizedSnow(PortableRuntimeV2RK3326Profile.IsActive);
            UpdatePartition(SnowParticles, enabled, ref snowPartition, ref snowPartitionAttempted);
        }

        internal static bool ShouldUseOptimizedSnow(bool rk3326ProfileActive)
        {
            return rk3326ProfileActive;
        }

        static void UpdatePartition(GameObject root, bool enabled,
            ref RK3326WeatherParticlePartition partition, ref bool attempted)
        {
            if (!enabled)
            {
                if (partition != null)
                {
                    partition.Dispose();
                    partition = null;
                }
                attempted = false;
                return;
            }

            if (!attempted)
            {
                attempted = true;
                try
                {
                    partition = RK3326WeatherParticlePartition.TryCreate(root);
                }
                catch (Exception exception)
                {
                    partition = null;
                    Debug.LogWarning("RK3326 weather partition kept legacy snow emitters: " + exception.Message);
                }
            }
        }

        void OnDestroy()
        {
            if (snowPartition != null)
                snowPartition.Dispose();
        }

        void SetWeather()
        {
            // Always disable weather inside
            if (isInside)
            {
                if (RainParticles) RainParticles.SetActive(false);
                if (SnowParticles) SnowParticles.SetActive(false);
                RK3326RainVolume.Restore();
                return;
            }

            switch (WeatherType)
            {
                case WeatherType.Rain:
                case WeatherType.Thunder:
                    if (RainParticles) RainParticles.SetActive(true);
                    ApplyRainBudget();
                    if (PortableRuntimeV2RuntimeToggles.SnowCameraVolume &&
                        RK3326WeatherParticlePartition.VolumeEnabled)
                        RK3326RainVolume.Apply(RainParticles);
                    else
                        RK3326RainVolume.Restore();
                    if (SnowParticles) SnowParticles.SetActive(false);
                    break;
                case WeatherType.Snow:
                    RK3326RainVolume.Restore();
                    if (RainParticles) RainParticles.SetActive(false);
                    if (SnowParticles) SnowParticles.SetActive(true);
                    break;
                default:
                    RK3326RainVolume.Restore();
                    if (RainParticles) RainParticles.SetActive(false);
                    if (SnowParticles) SnowParticles.SetActive(false);
                    break;
            }
        }
    }
}
