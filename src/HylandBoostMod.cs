using System;
using System.Runtime.CompilerServices;
using Il2CppScheduleOne.Persistence;
using System.Diagnostics;
using MelonLoader;
using HylandBoost;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Localization;
using HylandBoost.Modules;
using HylandBoost.Profiling;
using HylandBoost.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Contributors: Update HylandBoostMod.Version, the "ui.subtitle" / "mmp.changelog" texts and HylandBoost.csproj when cutting a release.
[assembly: MelonInfo(typeof(HylandBoostMod), "Hyland Boost", HylandBoostMod.Version, "J1gno", "https://github.com/J1gno/Hyland-Boost")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace HylandBoost
{
    public sealed class HylandBoostMod : MelonMod
    {
        public const string Version = "1.0.2";

        private static bool _initialized;
        private static bool _headlessDisabled;
        private static readonly Stopwatch _tickStopwatch = new();
        private float _nextSceneApplyTime;
        private bool _pendingSceneApply;
        private float _nextPostProcessSyncTime;
        private float _nextSaveLoadedCheck;
        private bool _saveWasLoaded;
        private static bool _preferencesSaved;

        private static string _cachedMenuKeyStr;
        private static Key _cachedMenuKey;
        private static KeyCode _cachedMenuKeyCode;
        private static string _cachedHudKeyStr;
        private static Key _cachedHudKey;
        private static KeyCode _cachedHudKeyCode;
        private static string _cachedPresetKeyStr;
        private static Key _cachedPresetKey;
        private static KeyCode _cachedPresetKeyCode;

        public override void OnInitializeMelon()
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                _headlessDisabled = true;
                LoggerInstance.Msg("Headless / Dedicated Server detected — Hyland Boost staying inactive.");
                return;
            }

            HylandBoostConfig.Initialize();
            HylandLocalization.Initialize();
            RefreshHotkeyCache();
            ModCompat.DetectHardware();
            CpuAndMemoryOptimizer.InstallPatches(HarmonyInstance);
            ModCompat.DetectInstalledMods();
            DebugProfilerLogger.Initialize();
            _initialized = true;
            // Before ModManagerPlus builds its settings list (late initialize), or it keeps the duplicates.
            ModManagerPlusIntegration.TryRegister();

            LoggerInstance.Msg("==================================================");
            LoggerInstance.Msg($" Hyland Boost v{Version} by J1gno ({ModCompat.GpuVendorName} / IL2CPP / URP / Locale: {HylandLocalization.CurrentCode})");
            LoggerInstance.Msg($" Hotkeys: {HylandBoostConfig.MenuHotkey.Value} Settings | {HylandBoostConfig.HudHotkey.Value} HUD | {HylandBoostConfig.CyclePresetHotkey.Value} Cycle Preset");
            LoggerInstance.Msg(" Client-side only & zero save-file data (safe to remove mid-save)");
            LoggerInstance.Msg("==================================================");
        }

        public override void OnLateInitializeMelon()
        {
            if (_headlessDisabled || !_initialized) return;
            HylandLocalization.SyncFromGame(silent: true);
            ModManagerPlusIntegration.RefreshTexts();
        }

        public override void OnPreferencesSaved()
        {
            if (_headlessDisabled || !_initialized || HylandBoostConfig.IsSavingInternally) return;
            _preferencesSaved = true;
        }

        // MelonLoader calls OnPreferencesSaved when any mod saves, so only react if our own values changed.
        private static void ApplyExternalPreferenceChanges()
        {
            if (!HylandBoostConfig.ChangedSinceApplied) return;
            RefreshHotkeyCache();
            HylandLocalization.OnConfigOverrideChanged();
            HylandBoostConfig.ApplyExternallyChosenPreset();
            string scene = SceneManager.GetActiveScene().name ?? string.Empty;
            if (scene.Length == 0 || scene.Equals("Bootstrap", StringComparison.OrdinalIgnoreCase)) return;
            ApplyAllOptimizations();
        }

        public override void OnDeinitializeMelon()
        {
            if (_headlessDisabled) return;
            try
            {
                HylandBoostUI.SetMenuOpen(false);
                HylandLocalization.Shutdown();
                UrpRendererOptimizer.RestoreVanilla();
                BatchingAndInstancingOptimizer.RestoreAll();
                SmartCullingOptimizer.RestoreAll();
                CpuAndMemoryOptimizer.RestoreVanilla();
                CpuAndMemoryOptimizer.UninstallPatches(HarmonyInstance);
                ModManagerPlusIntegration.Unregister();
                DebugProfilerLogger.Shutdown();
            }
            catch { }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (_headlessDisabled) return;
            HylandLocalization.SyncFromGame(silent: false);
            EngineStateBackup.ForgetDestroyed();
            BatchingAndInstancingOptimizer.OnSceneLoaded();
            SmartCullingOptimizer.OnSceneLoaded();
            DebugProfilerLogger.OnSceneLoaded(sceneName);

            _pendingSceneApply = true;
            _nextSceneApplyTime = Time.realtimeSinceStartup + 1.5f;
            _nextPostProcessSyncTime = Time.realtimeSinceStartup + 4.0f;
        }

        public override void OnUpdate()
        {
            if (_headlessDisabled) return;

            bool needMetrics = HylandBoostConfig.ShowPerformanceHud.Value ||
                               HylandBoostUI.IsMenuOpen ||
                               HylandBoostConfig.EnableDebugLog.Value;
            PerformanceMonitor.Tick(needMetrics);
            HandleHotkeys();
            HylandBoostUI.TickAutoSave();
            HylandLocalization.Tick();
            ModManagerPlusIntegration.Tick();

            if (_preferencesSaved)
            {
                _preferencesSaved = false;
                ApplyExternalPreferenceChanges();
            }

            float now = Time.realtimeSinceStartup;

            // Placed items and NPCs appear long after the scene loads, so apply again once the save is in.
            if (now >= _nextSaveLoadedCheck)
            {
                _nextSaveLoadedCheck = now + 1f;
                bool loaded = false;
                try { loaded = IsSaveLoaded(); } catch { }
                if (loaded && !_saveWasLoaded && ModCompat.IsModActive)
                {
                    _pendingSceneApply = true;
                    _nextSceneApplyTime = now + 1f;
                }
                _saveWasLoaded = loaded;
            }

            if (_pendingSceneApply && now >= _nextSceneApplyTime)
            {
                _pendingSceneApply = false;
                ApplyAllOptimizations();
            }

            if (ModCompat.IsModActive)
            {
                if (needMetrics) _tickStopwatch.Restart();
                BatchingAndInstancingOptimizer.Tick();
                SmartCullingOptimizer.Tick();
                if (needMetrics)
                {
                    _tickStopwatch.Stop();
                    PerformanceMonitor.ModTickMs = (float)_tickStopwatch.Elapsed.TotalMilliseconds;
                }

                if (now >= _nextPostProcessSyncTime)
                {
                    _nextPostProcessSyncTime = now + 4.0f;
                    UrpRendererOptimizer.ApplyPostProcessingAndFeatures();
                }
            }
            else if (needMetrics)
            {
                PerformanceMonitor.ModTickMs = 0f;
            }

            if (HylandBoostConfig.EnableDebugLog.Value)
                DebugProfilerLogger.Tick();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsSaveLoaded() => LoadManager.InstanceExists && LoadManager.Instance.IsGameLoaded;

        public override void OnGUI()
        {
            if (_headlessDisabled) return;
            HylandBoostUI.OnGUI();
        }

        public override void OnApplicationQuit()
        {
            if (_headlessDisabled) return;
            DebugProfilerLogger.Shutdown();
            HylandBoostConfig.Save();
        }

        public static void ApplyAllOptimizations()
        {
            if (_headlessDisabled) return;
            try
            {
                RefreshHotkeyCache();
                DebugProfilerLogger.SyncEnabledState();

                if (!ModCompat.IsModActive)
                {
                    HylandBoostConfig.MarkApplied();
                    UrpRendererOptimizer.RestoreVanilla();
                    BatchingAndInstancingOptimizer.RestoreAll();
                    SmartCullingOptimizer.RestoreAll();
                    CpuAndMemoryOptimizer.RestoreVanilla();
                    MelonLogger.Msg("Restored Vanilla settings.");
                    ModManagerPlusIntegration.UpdateStatus();
                    DebugProfilerLogger.OnPresetApplied("RESTORE_VANILLA");
                    return;
                }

                // Re-enabled by hand after Vanilla: the active settings are no longer the Vanilla preset.
                if (HylandBoostConfig.ActivePreset.Value == nameof(HylandPreset.Vanilla))
                    HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                HylandBoostConfig.MarkApplied();

                UrpRendererOptimizer.ApplyAll();
                CpuAndMemoryOptimizer.ApplyAll();
                SmartCullingOptimizer.ApplyAll();
                BatchingAndInstancingOptimizer.TriggerRescan();

                MelonLogger.Msg($"Applied preset '{HylandBoostConfig.ActivePreset.Value}' ({UrpRendererOptimizer.ActiveRendererSummary}).");
                ModManagerPlusIntegration.UpdateStatus();
                DebugProfilerLogger.OnPresetApplied("APPLY");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ApplyAllOptimizations failed: {ex}");
            }
        }

        public static void RefreshHotkeyCache()
        {
            ParseHotkey(HylandBoostConfig.MenuHotkey.Value, ref _cachedMenuKeyStr, ref _cachedMenuKey, ref _cachedMenuKeyCode);
            ParseHotkey(HylandBoostConfig.HudHotkey.Value, ref _cachedHudKeyStr, ref _cachedHudKey, ref _cachedHudKeyCode);
            ParseHotkey(HylandBoostConfig.CyclePresetHotkey.Value, ref _cachedPresetKeyStr, ref _cachedPresetKey, ref _cachedPresetKeyCode);
        }

        private static void ParseHotkey(string value, ref string cachedStr, ref Key cachedKey, ref KeyCode cachedKeyCode)
        {
            string normalized = value ?? string.Empty;
            if (string.Equals(cachedStr, normalized, StringComparison.Ordinal)) return;
            cachedStr = normalized;
            cachedKey = Key.None;
            cachedKeyCode = KeyCode.None;

            if (string.IsNullOrWhiteSpace(normalized) ||
                normalized.Equals("None", StringComparison.OrdinalIgnoreCase))
                return;

            Enum.TryParse(normalized, true, out cachedKey);
            Enum.TryParse(normalized, true, out cachedKeyCode);
        }

        private static void HandleHotkeys()
        {
            if (WasCachedKeyPressed(_cachedMenuKey, _cachedMenuKeyCode))
                HylandBoostUI.ToggleMenu();

            if (HylandBoostUI.IsMenuOpen && WasCachedKeyPressed(Key.Escape, KeyCode.Escape))
                HylandBoostUI.SetMenuOpen(false);

            if (WasCachedKeyPressed(_cachedHudKey, _cachedHudKeyCode))
            {
                if (IsShiftHeld())
                {
                    HylandBoostConfig.ShowPerformanceHud.Value = true;
                    HylandBoostConfig.ShowDetailedHud.Value = !HylandBoostConfig.ShowDetailedHud.Value;
                }
                else
                {
                    HylandBoostConfig.ShowPerformanceHud.Value = !HylandBoostConfig.ShowPerformanceHud.Value;
                }
                HylandBoostConfig.Save();
            }

            if (WasCachedKeyPressed(_cachedPresetKey, _cachedPresetKeyCode))
                CyclePreset();
        }

        private static bool WasCachedKeyPressed(Key key, KeyCode keyCode)
        {
            if (key == Key.None && keyCode == KeyCode.None) return false;
            try
            {
                var kb = Keyboard.current;
                if (kb != null && key != Key.None)
                {
                    var ctrl = kb[key];
                    return ctrl != null && ctrl.wasPressedThisFrame;
                }
            }
            catch { }

            // Also reached for names only the legacy input system knows (e.g. Alpha1, Mouse3).
            try
            {
                return keyCode != KeyCode.None && Input.GetKeyDown(keyCode);
            }
            catch { }
            return false;
        }

        private static bool IsShiftHeld()
        {
            try
            {
                var kb = Keyboard.current;
                if (kb != null)
                    return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            catch
            {
                try
                {
                    return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                }
                catch { }
            }
            return false;
        }

        private static void CyclePreset()
        {
            HylandPreset next = HylandBoostConfig.ActivePreset.Value switch
            {
                nameof(HylandPreset.Vanilla) => HylandPreset.QualityPlus,
                nameof(HylandPreset.QualityPlus) => HylandPreset.Balanced,
                nameof(HylandPreset.Balanced) => HylandPreset.MaxFps,
                nameof(HylandPreset.MaxFps) => HylandPreset.Potato,
                _ => HylandPreset.Vanilla
            };
            HylandBoostConfig.ApplyPreset(next);
            ApplyAllOptimizations();
        }
    }
}
