using System;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Localization;
using UnityEngine;
using UnityEngine.Scripting;

namespace HylandBoost.Modules
{
    // Contributors: Add new Harmony postfixes in HylandBoostHarmonyPatches with [HarmonyPriority(Priority.Last)].
    public static class CpuAndMemoryOptimizer
    {
        private static bool? _gameAutoSync;
        private static float? _gameFixedDelta;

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
                if (HylandBoostConfig.OptimizeIncrementalGc.Value && GarbageCollector.isIncremental)
                {
                    float ms = Mathf.Clamp(HylandBoostConfig.IncrementalGcTimeSliceMs.Value, 0.5f, 4.0f);
                    GarbageCollector.incrementalTimeSliceNanoseconds = (ulong)(ms * 1_000_000.0);
                }
                else if (GarbageCollector.isIncremental && EngineStateBackup.Quality.IncrementalGcNs > 0)
                {
                    GarbageCollector.incrementalTimeSliceNanoseconds = EngineStateBackup.Quality.IncrementalGcNs;
                }

                QualitySettings.asyncUploadTimeSlice = Mathf.Clamp(HylandBoostConfig.AsyncUploadTimeSliceMs.Value, 1, 12);
                int maxBuf = (ModCompat.GpuVramMb > 0 && ModCompat.GpuVramMb <= 4200) ? 8 : 64;
                QualitySettings.asyncUploadBufferSize = Mathf.Clamp(HylandBoostConfig.AsyncUploadBufferMb.Value, 4, maxBuf);
                QualitySettings.asyncUploadPersistentBuffer = true;

                if (HylandBoostConfig.DisableAutoSyncTransforms.Value)
                {
                    _gameAutoSync ??= Physics.autoSyncTransforms;
                    Physics.autoSyncTransforms = false;
                }
                else
                {
                    ReleaseAutoSync();
                }

                float hz = HylandBoostConfig.PhysicsTickRateHz.Value;
                if (hz >= 25f && hz <= 60f)
                {
                    _gameFixedDelta ??= Time.fixedDeltaTime;
                    Time.fixedDeltaTime = 1f / hz;
                }
                else
                {
                    ReleaseFixedDelta();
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
                ReleaseAutoSync();
                ReleaseFixedDelta();
            }
            catch { }
        }

        // Only hand back what we overrode: game-speed and slow-motion mods change fixedDeltaTime themselves.
        private static void ReleaseAutoSync()
        {
            if (_gameAutoSync is bool sync) Physics.autoSyncTransforms = sync;
            _gameAutoSync = null;
        }

        private static void ReleaseFixedDelta()
        {
            if (_gameFixedDelta is float delta) Time.fixedDeltaTime = delta;
            _gameFixedDelta = null;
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
            try { HylandLocalization.SyncFromGame(silent: false); } catch { }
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
