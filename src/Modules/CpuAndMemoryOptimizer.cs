using System;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Core;
using UnityEngine;
using UnityEngine.Scripting;

namespace HylandBoost.Modules
{
    /// <summary>
    /// Tunes CPU, Physics, Async Texture Upload, and Incremental Garbage Collection to eliminate
    /// micro-stutters, and installs Harmony postfixes so Schedule I's settings hooks cooperate with HylandBoost.
    /// </summary>
    public static class CpuAndMemoryOptimizer
    {
        public static bool HarmonyPatched { get; private set; }

        public static void InstallPatches(HarmonyLib.Harmony harmony)
        {
            if (HarmonyPatched || harmony == null) return;
            try
            {
                harmony.PatchAll(typeof(HylandBoostHarmonyPatches));
                HarmonyPatched = true;
                MelonLogger.Msg("[HylandBoost:Harmony] Installed Settings & PlayerCamera integration hooks.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:Harmony] Partial/failed patch install: {ex.Message}");
            }
        }

        public static void UninstallPatches(HarmonyLib.Harmony harmony)
        {
            if (!HarmonyPatched || harmony == null) return;
            try
            {
                harmony.UnpatchSelf();
                HarmonyPatched = false;
            }
            catch { }
        }

        public static void ApplyAll()
        {
            EngineStateBackup.CaptureQualityIfNeeded();

            if (!ModCompat.IsModActive)
            {
                RestoreVanilla();
                return;
            }

            try
            {
                // 1. Incremental GC time-slice tuning (eliminates 15-40ms GC pauses)
                if (HylandBoostConfig.OptimizeIncrementalGc.Value && GarbageCollector.isIncremental)
                {
                    float ms = Mathf.Clamp(HylandBoostConfig.IncrementalGcTimeSliceMs.Value, 0.5f, 4.0f);
                    GarbageCollector.incrementalTimeSliceNanoseconds = (ulong)(ms * 1_000_000.0);
                }

                // 2. Async asset/texture upload smoothing (VRAM-aware for 4GB-24GB NVIDIA/AMD/Intel GPUs)
                QualitySettings.asyncUploadTimeSlice = Mathf.Clamp(HylandBoostConfig.AsyncUploadTimeSliceMs.Value, 1, 12);
                int maxBuf = (ModCompat.GpuVramMb > 0 && ModCompat.GpuVramMb <= 4200) ? 8 : 64;
                QualitySettings.asyncUploadBufferSize = Mathf.Clamp(HylandBoostConfig.AsyncUploadBufferMb.Value, 4, maxBuf);
                QualitySettings.asyncUploadPersistentBuffer = true;

                // 3. Physics overhead tuning
                Physics.autoSyncTransforms = !HylandBoostConfig.DisableAutoSyncTransforms.Value;

                float hz = HylandBoostConfig.PhysicsTickRateHz.Value;
                if (hz >= 25f && hz <= 60f)
                {
                    Time.fixedDeltaTime = 1f / hz;
                }
                else if (EngineStateBackup.Quality.Captured && EngineStateBackup.Quality.FixedDeltaTime > 0.005f)
                {
                    Time.fixedDeltaTime = EngineStateBackup.Quality.FixedDeltaTime;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:CPU] Apply error: {ex.Message}");
            }
        }

        public static void RestoreVanilla()
        {
            if (!EngineStateBackup.Quality.Captured) return;
            try
            {
                var q = EngineStateBackup.Quality;
                if (GarbageCollector.isIncremental && q.IncrementalGcNs > 0)
                    GarbageCollector.incrementalTimeSliceNanoseconds = q.IncrementalGcNs;

                QualitySettings.asyncUploadTimeSlice = q.AsyncUploadTimeSlice;
                QualitySettings.asyncUploadBufferSize = q.AsyncUploadBufferSize;
                Physics.autoSyncTransforms = q.AutoSyncTransforms;
                if (q.FixedDeltaTime > 0.005f)
                    Time.fixedDeltaTime = q.FixedDeltaTime;
            }
            catch { }
        }
    }

    internal static class HylandBoostHarmonyPatches
    {
        private static bool _suppressReentrant;

        [HarmonyPatch(typeof(Settings), nameof(Settings.ApplyGraphicsSettings))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void OnApplyGraphicsSettingsPostfix()
        {
            if (_suppressReentrant || !ModCompat.IsModActive) return;
            try
            {
                _suppressReentrant = true;
                UrpRendererOptimizer.ApplyAll();
            }
            catch { }
            finally
            {
                _suppressReentrant = false;
            }
        }

        [HarmonyPatch(typeof(Settings), nameof(Settings.ApplyDisplaySettings))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void OnApplyDisplaySettingsPostfix()
        {
            if (_suppressReentrant || !ModCompat.IsModActive) return;
            try
            {
                _suppressReentrant = true;
                UrpRendererOptimizer.ApplyAll();
            }
            catch { }
            finally
            {
                _suppressReentrant = false;
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.ApplyLayerCullDistances))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void OnApplyLayerCullDistancesPostfix(PlayerCamera __instance)
        {
            if (_suppressReentrant || !ModCompat.IsModActive) return;
            try
            {
                _suppressReentrant = true;
                SmartCullingOptimizer.ApplyCameraCulling(__instance);
            }
            catch { }
            finally
            {
                _suppressReentrant = false;
            }
        }

        [HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.ApplyAASettings))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void OnApplyAASettingsPostfix()
        {
            if (_suppressReentrant || !ModCompat.IsModActive) return;
            try
            {
                _suppressReentrant = true;
                UrpRendererOptimizer.ApplyCameras();
            }
            catch { }
            finally
            {
                _suppressReentrant = false;
            }
        }
    }
}
