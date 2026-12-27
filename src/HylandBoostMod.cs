using System;
using System.Diagnostics;
using MelonLoader;
using HylandBoost;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Modules;
using HylandBoost.Profiling;
using HylandBoost.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[assembly: MelonInfo(typeof(HylandBoostMod), "HylandBoost", "1.0.0", "J1gno", "https://github.com/J1gno/Hyland-Boost")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace HylandBoost
{
    public sealed class HylandBoostMod : MelonMod
    {
        private static bool _initialized;
        private static readonly Stopwatch _tickStopwatch = new();
        private float _nextSceneApplyTime;
        private bool _pendingSceneApply;
        private float _nextPostProcessSyncTime;

        public override void OnInitializeMelon()
        {
            HylandBoostConfig.Initialize();
            ModCompat.DetectHardware();
            CpuAndMemoryOptimizer.InstallPatches(HarmonyInstance);
            ModCompat.DetectInstalledMods();
            DebugProfilerLogger.Initialize();
            ModManagerPlusIntegration.TryRegister();
            _initialized = true;

            LoggerInstance.Msg("==================================================");
            LoggerInstance.Msg($" HylandBoost v1.0.0 for Schedule I ({ModCompat.GpuVendorName} / IL2CPP / URP)");
            LoggerInstance.Msg($" Hotkeys: {HylandBoostConfig.MenuHotkey.Value} Settings | {HylandBoostConfig.HudHotkey.Value} HUD | {HylandBoostConfig.CyclePresetHotkey.Value} Cycle Preset");
            LoggerInstance.Msg(" Safe to remove mid-save (zero save-file data written)");
            LoggerInstance.Msg("==================================================");
        }

        public override void OnPreferencesSaved()
        {
            // Sync live when user edits HylandBoost settings in ModManagerPlus or external config tools.
            // Skip early startup saves before the game reaches Menu/Main.
            if (!_initialized || HylandBoostConfig.IsSavingInternally) return;
            string scene = SceneManager.GetActiveScene().name ?? string.Empty;
            if (scene.Length == 0 || scene.Equals("Bootstrap", StringComparison.OrdinalIgnoreCase)) return;
            ApplyAllOptimizations();
        }

        public override void OnDeinitializeMelon()
        {
            try
            {
                HylandBoostUI.SetMenuOpen(false);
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
            EngineStateBackup.ClearSceneCaches();
            BatchingAndInstancingOptimizer.OnSceneLoaded();
            SmartCullingOptimizer.OnSceneLoaded();
            DebugProfilerLogger.OnSceneLoaded(sceneName);

            // Wait briefly for Schedule I managers (Settings, PlayerCamera, PostProcessingManager) to finish Awake/Start
            _pendingSceneApply = true;
            _nextSceneApplyTime = Time.realtimeSinceStartup + 1.5f;
            _nextPostProcessSyncTime = Time.realtimeSinceStartup + 3.0f;
        }

        public override void OnUpdate()
        {
            bool needMetrics = HylandBoostConfig.ShowPerformanceHud.Value ||
                               HylandBoostUI.IsMenuOpen ||
                               HylandBoostConfig.EnableDebugLog.Value;
            PerformanceMonitor.Tick(needMetrics);
            HandleHotkeys();

            float now = Time.realtimeSinceStartup;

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

                // Lightweight periodic sync so dynamic game events don't re-enable disabled post-processing
                if (now >= _nextPostProcessSyncTime)
                {
                    _nextPostProcessSyncTime = now + 2.5f;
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

        public override void OnGUI()
        {
            HylandBoostUI.OnGUI();
        }

        public override void OnApplicationQuit()
        {
            DebugProfilerLogger.Shutdown();
            HylandBoostConfig.Save();
        }

        public static void ApplyAllOptimizations()
        {
            try
            {
                DebugProfilerLogger.SyncEnabledState();

                if (!ModCompat.IsModActive)
                {
                    UrpRendererOptimizer.RestoreVanilla();
                    BatchingAndInstancingOptimizer.RestoreAll();
                    SmartCullingOptimizer.RestoreAll();
                    CpuAndMemoryOptimizer.RestoreVanilla();
                    MelonLogger.Msg("Restored Vanilla settings.");
                    ModManagerPlusIntegration.UpdateStatus();
                    DebugProfilerLogger.OnPresetApplied("RESTORE_VANILLA");
                    return;
                }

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
                MelonLogger.Error($"[HylandBoost] ApplyAllOptimizations failed: {ex}");
            }
        }

        private static void HandleHotkeys()
        {
            bool menuPressed = WasHotkeyPressed(HylandBoostConfig.MenuHotkey.Value);
            bool hudPressed = WasHotkeyPressed(HylandBoostConfig.HudHotkey.Value);
            bool presetPressed = WasHotkeyPressed(HylandBoostConfig.CyclePresetHotkey.Value);
            bool escPressed = WasHotkeyPressed("Escape");
            bool shiftHeld = IsShiftHeld();

            if (menuPressed)
                HylandBoostUI.ToggleMenu();

            if (escPressed && HylandBoostUI.IsMenuOpen)
                HylandBoostUI.SetMenuOpen(false);

            if (hudPressed)
            {
                if (shiftHeld)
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

            if (presetPressed)
                CyclePreset();
        }

        private static bool WasHotkeyPressed(string keyName)
        {
            if (string.IsNullOrWhiteSpace(keyName) ||
                keyName.Equals("None", StringComparison.OrdinalIgnoreCase))
                return false;

            try
            {
                var kb = Keyboard.current;
                if (kb != null && Enum.TryParse<Key>(keyName, true, out var key) && key != Key.None)
                {
                    var ctrl = kb[key];
                    return ctrl != null && ctrl.wasPressedThisFrame;
                }
            }
            catch
            {
                try
                {
                    if (Enum.TryParse<KeyCode>(keyName, true, out var kc) && kc != KeyCode.None)
                        return Input.GetKeyDown(kc);
                }
                catch { }
            }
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
