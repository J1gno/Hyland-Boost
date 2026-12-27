using System;
using Il2CppScheduleOne.PlayerScripts;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Modules;
using HylandBoost.Profiling;
using UnityEngine;

namespace HylandBoost.UI
{
    /// <summary>
    /// Clean dark tabbed Video Settings overlay (F9) and compact live Performance HUD (F8).
    /// Zero allocations or IMGUI work when both HUD and Menu are closed.
    /// </summary>
    public static class HylandBoostUI
    {
        public static bool IsMenuOpen { get; private set; }

        private static int _activeTab;
        private static readonly string[] Tabs = { "General", "Quality", "Shadows", "Culling", "CPU & Mem", "Profiler" };
        private static Vector2 _scrollPos;
        private static Rect _windowRect = new(80f, 60f, 700f, 540f);
        private static bool _stylesReady;
        private static bool _dirty;

        // Cached HUD text lines (rebuilt at ~3Hz instead of 2x per frame in OnGUI)
        private static float _nextHudTextRefresh;
        private static string _hudLine1 = string.Empty;
        private static string _hudLine2 = string.Empty;
        private static string _hudLine3 = string.Empty;
        private static string _hudLine4 = string.Empty;
        private static string _hudLine5 = string.Empty;
        private static string _hudLine6 = string.Empty;
        private static string _hudLine7 = string.Empty;

        private static CursorLockMode _prevLockState;
        private static bool _prevCursorVisible;
        private static bool _freedPlayerMouse;

        // Cached textures & styles (zero per-frame allocations)
        private static Texture2D _bgDark;
        private static Texture2D _bgPanel;
        private static Texture2D _bgAccent;
        private static Texture2D _bgButton;
        private static Texture2D _bgButtonHover;
        private static Texture2D _bgHud;
        private static GUIStyle _windowStyle;
        private static GUIStyle _panelStyle;
        private static GUIStyle _headerStyle;
        private static GUIStyle _subHeaderStyle;
        private static GUIStyle _labelStyle;
        private static GUIStyle _valueStyle;
        private static GUIStyle _tabStyle;
        private static GUIStyle _tabActiveStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _accentButtonStyle;
        private static GUIStyle _hudBoxStyle;
        private static GUIStyle _hudTextStyle;
        private static GUIStyle _badgeStyle;

        public static void ToggleMenu()
        {
            SetMenuOpen(!IsMenuOpen);
        }

        public static void SetMenuOpen(bool open)
        {
            if (IsMenuOpen == open) return;
            IsMenuOpen = open;

            try
            {
                if (open)
                {
                    _prevLockState = Cursor.lockState;
                    _prevCursorVisible = Cursor.visible;
                    _freedPlayerMouse = false;

                    // Only ask PlayerCamera to free the mouse if the cursor was actually locked
                    // (avoids fighting ModManagerPlus, pause menu, phone, or other mod UIs).
                    if (_prevLockState == CursorLockMode.Locked &&
                        PlayerCamera.InstanceExists && UnitySafe.IsAlive(PlayerCamera.Instance))
                    {
                        PlayerCamera.Instance.FreeMouse(false);
                        _freedPlayerMouse = true;
                    }

                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;

                    // Center nicely on screen
                    float w = Mathf.Min(720f, Screen.width - 40f);
                    float h = Mathf.Min(560f, Screen.height - 40f);
                    _windowRect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                }
                else
                {
                    if (_dirty)
                    {
                        HylandBoostMod.ApplyAllOptimizations();
                        HylandBoostConfig.Save();
                        _dirty = false;
                    }

                    // Only re-lock the cursor if WE unlocked it and no game UI element is currently active
                    if (_freedPlayerMouse && PlayerCamera.InstanceExists && UnitySafe.IsAlive(PlayerCamera.Instance))
                    {
                        if (PlayerCamera.Instance.ActiveUIElementCount == 0)
                            PlayerCamera.Instance.LockMouse(true);
                    }
                    else if (_prevLockState == CursorLockMode.Locked)
                    {
                        Cursor.lockState = _prevLockState;
                        Cursor.visible = _prevCursorVisible;
                    }
                    _freedPlayerMouse = false;
                }
            }
            catch { }
        }

        public static void OnGUI()
        {
            bool showHud = HylandBoostConfig.ShowPerformanceHud.Value;
            if (!showHud && !IsMenuOpen) return;

            EnsureStyles();

            if (showHud)
                DrawPerformanceHud();

            if (IsMenuOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                GUI.color = Color.white;
                _windowRect = GUI.Window(0x48594C42, _windowRect, (GUI.WindowFunction)DrawSettingsWindow, "", _windowStyle);
            }
        }

        private static void DrawPerformanceHud()
        {
            bool detailed = HylandBoostConfig.ShowDetailedHud.Value;
            float now = Time.realtimeSinceStartup;
            if (now >= _nextHudTextRefresh || _hudLine1.Length == 0)
            {
                _nextHudTextRefresh = now + 0.35f;
                string fpsColor = PerformanceMonitor.AverageFps >= 60f ? "#69F0AE"
                                : PerformanceMonitor.AverageFps >= 35f ? "#FFD740"
                                : "#FF5252";
                string status = HylandBoostConfig.ModEnabled.Value ? HylandBoostConfig.ActivePreset.Value : "VANILLA";

                _hudLine1 = $"<b><color=#79E2B6>HYLANDBOOST</color></b> <color=#9EABB8>[{status}]</color>  <color={fpsColor}><b>{PerformanceMonitor.AverageFps:0} FPS</b></color>";
                _hudLine2 = $"Frame: <b>{PerformanceMonitor.FrameTimeMs:0.0}ms</b> | 1% Low: <b>{PerformanceMonitor.OnePercentLowFps:0}</b>";
                _hudLine3 = $"Heap: <b>{PerformanceMonitor.ManagedHeapMb:0}MB</b> | Mod: <b>{PerformanceMonitor.ModTickMs:0.00}ms</b> | {HylandBoostConfig.MenuHotkey.Value}: Menu";

                if (detailed)
                {
                    _hudLine4 = $"GPU: <b>{ModCompat.GpuVendorName}</b> ({ModCompat.GpuVramMb}MB) | GC0: <b>{PerformanceMonitor.GcGen0Count}</b>";
                    _hudLine5 = $"GPU Instanced: <b>+{BatchingAndInstancingOptimizer.InstancedMaterialsBoosted}</b> | Small Shad Off: <b>{BatchingAndInstancingOptimizer.SmallPropShadowsStripped}</b>";
                    _hudLine6 = $"Lights: <b>{SmartCullingOptimizer.OptimizedLightsTuned}</b> | VLB Culled: <b>{SmartCullingOptimizer.VolumetricBeamsCulled}</b> | Particles: <b>{SmartCullingOptimizer.ParticlesCulled}</b>";
                    _hudLine7 = $"<color=#7D8A97>{HylandBoostConfig.MenuHotkey.Value}: Settings | {HylandBoostConfig.HudHotkey.Value}: HUD | Shift+{HylandBoostConfig.HudHotkey.Value}: Compact</color>";
                }
            }

            float w = detailed ? 320f : 235f;
            float h = detailed ? 148f : 70f;
            Rect rect = new(14f, 14f, w, h);

            GUI.Box(rect, GUIContent.none, _hudBoxStyle);

            float y = rect.y + 6f;
            float x = rect.x + 10f;
            float cw = rect.width - 20f;

            GUI.Label(new Rect(x, y, cw, 20f), _hudLine1, _hudTextStyle); y += 19f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine2, _hudTextStyle); y += 18f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine3, _hudTextStyle);

            if (!detailed) return;

            y += 22f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine4, _hudTextStyle); y += 18f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine5, _hudTextStyle); y += 18f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine6, _hudTextStyle); y += 18f;
            GUI.Label(new Rect(x, y, cw, 16f), _hudLine7, _hudTextStyle);
        }

        private static void DrawSettingsWindow(int id)
        {
            GUILayout.BeginVertical();

            // Header bar
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b><color=#79E2B6>HYLANDBOOST</color></b> <color=#B0BEC5>for Schedule I</color>", _headerStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                $"<color=#69F0AE><b>{PerformanceMonitor.AverageFps:0} FPS</b></color> ({PerformanceMonitor.FrameTimeMs:0.0}ms) | {ModCompat.GpuVendorName}",
                _badgeStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
                SetMenuOpen(false);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            // Preset Strip
            GUILayout.BeginHorizontal(_panelStyle);
            GUILayout.Label("<b>Presets:</b>", _labelStyle, GUILayout.Width(65f));
            DrawPresetButton("Vanilla", HylandPreset.Vanilla);
            DrawPresetButton("Quality+", HylandPreset.QualityPlus);
            DrawPresetButton("Balanced", HylandPreset.Balanced);
            DrawPresetButton("Max FPS", HylandPreset.MaxFps);
            DrawPresetButton("Potato", HylandPreset.Potato);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Tabs
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (GUILayout.Button(Tabs[i], i == _activeTab ? _tabActiveStyle : _tabStyle, GUILayout.Height(28f)))
                    _activeTab = i;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // Scrollable tab content
            _scrollPos = GUILayout.BeginScrollView(_scrollPos, _panelStyle, GUILayout.ExpandHeight(true));
            switch (_activeTab)
            {
                case 0: DrawGeneralTab(); break;
                case 1: DrawQualityTab(); break;
                case 2: DrawShadowsTab(); break;
                case 3: DrawCullingTab(); break;
                case 4: DrawCpuTab(); break;
                case 5: DrawProfilerTab(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(6f);

            // Footer bar
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<color=#90A4AE>Hotkeys: {HylandBoostConfig.MenuHotkey.Value} Menu | {HylandBoostConfig.HudHotkey.Value} HUD | {HylandBoostConfig.CyclePresetHotkey.Value} Preset (editable in MelonPreferences)</color>", _labelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Rescan Scene", _buttonStyle, GUILayout.Width(105f), GUILayout.Height(28f)))
            {
                BatchingAndInstancingOptimizer.TriggerRescan();
                HylandBoostMod.ApplyAllOptimizations();
            }
            if (GUILayout.Button(_dirty ? "Apply & Save *" : "Apply & Save", _accentButtonStyle, GUILayout.Width(120f), GUILayout.Height(28f)))
            {
                HylandBoostMod.ApplyAllOptimizations();
                HylandBoostConfig.Save();
                _dirty = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0, 0, _windowRect.width - 36f, 28f));
        }

        private static void DrawPresetButton(string label, HylandPreset preset)
        {
            bool active = string.Equals(HylandBoostConfig.ActivePreset.Value, preset.ToString(), StringComparison.OrdinalIgnoreCase);
            if (GUILayout.Button(label, active ? _accentButtonStyle : _buttonStyle, GUILayout.Height(24f)))
            {
                HylandBoostConfig.ApplyPreset(preset);
                HylandBoostMod.ApplyAllOptimizations();
                _dirty = false;
            }
        }

        private static void DrawGeneralTab()
        {
            Section("Master Controls");
            ToggleRow("Enable HylandBoost Engine", HylandBoostConfig.ModEnabled);
            ToggleRow("Show Performance HUD (F8)", HylandBoostConfig.ShowPerformanceHud);
            ToggleRow("Show Detailed Telemetry in HUD (Shift+F8)", HylandBoostConfig.ShowDetailedHud);
            ToggleRow("Write Profile Telemetry to UserData/HylandBoost/debug.log", HylandBoostConfig.EnableDebugLog);

            Section("Frame Pacing & Display");
            CycleIntRow("VSync Mode", HylandBoostConfig.VSyncMode, new[] { -1, 0, 1 }, new[] { "Game Default", "Off", "On" });
            CycleIntRow("FPS Limit", HylandBoostConfig.TargetFps, new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { "Default", "Unlimited", "60", "90", "120", "144", "165", "240" });

            Section("Spatial Upscaling (FSR 1.0 - Works on NVIDIA, AMD & Intel)");
            SliderRow("Render Scale", HylandBoostConfig.RenderScale, 0.50f, 1.00f, v => $"{Mathf.RoundToInt(v * 100f)}%");
            ToggleRow("Use FSR 1.0 Spatial Upscaling (when Render Scale < 100%)", HylandBoostConfig.UseFsrUpscaling);
            SliderRow("FSR Sharpness", HylandBoostConfig.FsrSharpness, 0.0f, 1.0f, v => $"{Mathf.RoundToInt(v * 100f)}%");
        }

        private static void DrawQualityTab()
        {
            Section("URP Pipeline & Batching");
            ToggleRow("Force URP SRP Batcher", HylandBoostConfig.ForceSrpBatcher);
            ToggleRow("Enable URP Dynamic Batching", HylandBoostConfig.EnableDynamicBatching);
            ToggleRow("Fast sRGB & Discard Render Store Actions", HylandBoostConfig.FastSrgbAndDiscardStore);
            CycleIntRow("MSAA Samples", HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 }, new[] { "Off", "2x", "4x" });
            CycleIntRow("Camera Anti-Aliasing", HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2 }, new[] { "Default", "Off", "FXAA", "SMAA" });
            ToggleRow("HDR Rendering", HylandBoostConfig.AllowHdr);
            ToggleRow("Camera Depth Texture", HylandBoostConfig.AllowDepthTexture);
            ToggleRow("Camera Opaque Texture", HylandBoostConfig.AllowOpaqueTexture);
            CycleIntRow("Opaque Texture Downsampling", HylandBoostConfig.OpaqueDownsampling, new[] { 0, 1, 2, 3 }, new[] { "None", "2x Bilinear", "4x Box", "4x Bilinear" });

            Section("Geometry, Textures & Animation");
            SliderRow("LOD Bias (lower = faster)", HylandBoostConfig.LodBias, 0.30f, 1.50f, v => $"{v:0.00}x");
            CycleIntRow("Maximum LOD Level", HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 }, new[] { "0 (Full)", "1 (Skip LOD0)", "2 (Low)" });
            CycleIntRow("Texture Resolution (Mipmap Limit)", HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 }, new[] { "Full", "Half", "Quarter" });
            ToggleRow("Texture Mipmap Streaming", HylandBoostConfig.EnableMipmapStreaming);
            CycleIntRow("Skinned Mesh Bone Weights", HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 }, new[] { "1 Bone", "2 Bones", "4 Bones" });
            CycleIntRow("Anisotropic Filtering", HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 }, new[] { "Off", "Per Texture", "Force On" });
            ToggleRow("Realtime Reflection Probes", HylandBoostConfig.RealtimeReflectionProbes);

            Section("Post-Processing & Renderer Features");
            ToggleRow("Preserve Gameplay & Mod Post-FX (BlueSkyMod / Drug Effects)", HylandBoostConfig.RespectGameplayAndModPostFx);
            ToggleRow("SSAO (Screen-Space Ambient Occlusion - Heavy)", HylandBoostConfig.EnableSsao);
            ToggleRow("God Rays", HylandBoostConfig.EnableGodRays);
            ToggleRow("Beautify Full-Screen Filter (Heavy on iGPUs)", HylandBoostConfig.EnableBeautify);
            ToggleRow("Bloom", HylandBoostConfig.EnableBloom);
            ToggleRow("Depth of Field", HylandBoostConfig.EnableDepthOfField);
            ToggleRow("Chromatic Aberration", HylandBoostConfig.EnableChromaticAberration);
            ToggleRow("Vignette", HylandBoostConfig.EnableVignette);
        }

        private static void DrawShadowsTab()
        {
            Section("Directional Sun Shadows");
            ToggleRow("Enable Main Shadows", HylandBoostConfig.EnableMainShadows);
            CycleIntRow("Main Shadow Resolution", HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" });
            SliderRow("Shadow Draw Distance", HylandBoostConfig.ShadowDistance, 15f, 150f, v => $"{v:0}m");
            CycleIntRow("Shadow Cascades", HylandBoostConfig.ShadowCascades, new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" });
            CycleIntRow("Soft Shadow Quality", HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { "Off (Hard)", "Low", "Medium", "High" });

            Section("Local / Point / Spot Lights");
            ToggleRow("Enable Additional Light Shadows", HylandBoostConfig.EnableAdditionalLightShadows);
            CycleIntRow("Additional Shadow Atlas", HylandBoostConfig.AdditionalShadowResolution,
                new[] { 256, 512, 1024, 2048 }, new[] { "256", "512", "1024", "2048" });
            CycleIntRow("Max Additional Lights Per Object", HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 4, 6, 8 }, new[] { "0", "1", "2", "4", "6", "8" });
            SliderRow("Schedule I World Light Distance Scale", HylandBoostConfig.OptimizedLightDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%");
            SliderRow("Shadow LOD Distance Scale", HylandBoostConfig.ShadowLodDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%");

            Section("Small Clutter Shadow Stripping");
            ToggleRow("Disable Shadow Casting on Tiny Props", HylandBoostConfig.StripSmallPropShadows);
            SliderRow("Small Prop Cutoff Radius", HylandBoostConfig.SmallPropShadowRadius, 0.10f, 1.50f, v => $"{v:0.00}m");
        }

        private static void DrawCullingTab()
        {
            Section("Draw-Call Instancing & Camera Culling");
            ToggleRow("Force GPU Instancing on Eligible Scene Materials", HylandBoostConfig.EnableGpuInstancingBoost);
            ToggleRow("Mod-Safe Shader Allowlist (Protects Custom Mod Shaders)", HylandBoostConfig.StrictSafeShaderInstancing);
            ToggleRow("Use Spherical Camera Layer Culling", HylandBoostConfig.EnableSphericalLayerCulling);
            SliderRow("Camera Far Clip Plane (0 = Vanilla)", HylandBoostConfig.FarClipDistance, 0f, 900f, v => v < 50f ? "Vanilla" : $"{v:0}m");
            SliderRow("Schedule I Layer Cull Scale (Trash/NPC/Items)", HylandBoostConfig.LayerCullScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%");
            ToggleRow("Optimize Built-In Burst ShadowCasterCuller", HylandBoostConfig.OptimizeShadowCasterCuller);

            Section("Volumetric Light Beams (VLB) - Big GPU Win");
            ToggleRow("Disable All Volumetric Light Beams", HylandBoostConfig.DisableVolumetricBeams);
            SliderRow("Volumetric Beam Cull Distance", HylandBoostConfig.VolumetricBeamCullDistance, 10f, 120f, v => $"{v:0}m");
            ToggleRow("Disable Volumetric Dust Particles", HylandBoostConfig.DisableVolumetricDust);

            Section("Entities, Particles & World-Space UI");
            SliderRow("NPC Avatar Cull Distance Scale", HylandBoostConfig.AvatarCullDistanceScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%");
            ToggleRow("Cull Off-Screen NPC Animators", HylandBoostConfig.CullOffscreenAnimators);
            SliderRow("Particle System Cull Distance", HylandBoostConfig.ParticleCullDistance, 15f, 150f, v => $"{v:0}m");
            SliderRow("World-Space Canvas Cull Distance", HylandBoostConfig.WorldCanvasCullDistance, 10f, 80f, v => $"{v:0}m");
        }

        private static void DrawCpuTab()
        {
            Section("Stutter Elimination (Incremental Garbage Collector)");
            ToggleRow("Optimize Incremental GC Time Slice", HylandBoostConfig.OptimizeIncrementalGc);
            SliderRow("Incremental GC Slice Budget", HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5f, 4.0f, v => $"{v:0.0} ms");

            Section("Asset Streaming & Upload");
            CycleIntRow("Async Upload Time Slice", HylandBoostConfig.AsyncUploadTimeSliceMs, new[] { 2, 4, 6, 8 }, new[] { "2 ms", "4 ms", "6 ms", "8 ms" });
            CycleIntRow("Async Upload Buffer Size", HylandBoostConfig.AsyncUploadBufferMb, new[] { 4, 8, 16, 32 }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" });

            Section("Physics Engine");
            ToggleRow("Disable Physics.autoSyncTransforms (Saves CPU)", HylandBoostConfig.DisableAutoSyncTransforms);
            CycleFloatRow("Physics Tick Rate", HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f }, new[] { "Vanilla", "50 Hz", "40 Hz", "30 Hz" });
        }

        private static void DrawProfilerTab()
        {
            Section("Live Performance Status (Zero Background Telemetry)");
            InfoRow("GPU Hardware", $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            InfoRow("Renderer Pipeline", UrpRendererOptimizer.ActiveRendererSummary);
            InfoRow("Average / 1% Low FPS", $"{PerformanceMonitor.AverageFps:0.0} FPS / {PerformanceMonitor.OnePercentLowFps:0.0} FPS ({PerformanceMonitor.FrameTimeMs:0.00} ms)");
            InfoRow("HylandBoost Per-Frame Overhead", $"{PerformanceMonitor.ModTickMs:0.000} ms");
            InfoRow("Managed Heap & GC", $"{PerformanceMonitor.ManagedHeapMb:0.0} MB (GC Gen 0/1/2: {PerformanceMonitor.GcGen0Count}/{PerformanceMonitor.GcGen1Count}/{PerformanceMonitor.GcGen2Count})");

            Section("Active HylandBoost Optimization Impact");
            InfoRow("URP Pipeline Assets Tuned", $"{UrpRendererOptimizer.LastTunedUrpAssetCount}");
            InfoRow("Materials GPU-Instanced", $"+{BatchingAndInstancingOptimizer.InstancedMaterialsBoosted} (scanned {BatchingAndInstancingOptimizer.ScannedRendererCount} renderers)");
            InfoRow("Small Clutter Shadows Stripped", $"{BatchingAndInstancingOptimizer.SmallPropShadowsStripped}");
            InfoRow("Schedule I OptimizedLights Tuned", $"{SmartCullingOptimizer.OptimizedLightsTuned}");
            InfoRow("Burst ShadowCasterCuller", $"{SmartCullingOptimizer.StaticShadowCastersCulled} / {SmartCullingOptimizer.StaticShadowCastersTotal} culled");
            InfoRow("Volumetric Beams / Dust Culled", $"{SmartCullingOptimizer.VolumetricBeamsCulled} beams / {SmartCullingOptimizer.VolumetricDustCulled} dust");
            InfoRow("Avatars Tuned / Animators Culled", $"{SmartCullingOptimizer.AvatarsTuned} / {SmartCullingOptimizer.AnimatorsCulled}");
            InfoRow("Particles / World Canvases Culled", $"{SmartCullingOptimizer.ParticlesCulled} / {SmartCullingOptimizer.WorldCanvasesCulled}");
            InfoRow("Harmony Integration Hooks", CpuAndMemoryOptimizer.HarmonyPatched ? "Active (Priority.Last)" : "Inactive");
            InfoRow("Detected Mod Coexistence", ModCompat.DetectedModsSummary);
            InfoRow("Mid-Save Removal Safety", "100% Safe (Zero Save-File Writes)");

            Section("Troubleshooting Debug Log (Opt-In)");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Enable Troubleshooting Debug Log", _labelStyle);
            GUILayout.FlexibleSpace();
            bool dbgOn = HylandBoostConfig.EnableDebugLog.Value;
            if (GUILayout.Button(dbgOn ? "ON" : "OFF", dbgOn ? _accentButtonStyle : _buttonStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
            {
                HylandBoostConfig.EnableDebugLog.Value = !dbgOn;
                DebugProfilerLogger.SyncEnabledState();
                HylandBoostConfig.Save();
            }
            GUILayout.EndHorizontal();

            if (HylandBoostConfig.EnableDebugLog.Value)
            {
                InfoRow("Log Path", string.IsNullOrEmpty(DebugProfilerLogger.LogFilePath) ? "UserData/HylandBoost/debug.log" : DebugProfilerLogger.LogFilePath);
                InfoRow("Snapshots Written", $"{DebugProfilerLogger.SnapshotCount} (Last: {DebugProfilerLogger.LastSnapshotTime})");
                GUILayout.Space(4f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Dump Troubleshooting Profile Now", _accentButtonStyle, GUILayout.Width(240f), GUILayout.Height(26f)))
                    DebugProfilerLogger.DumpFullProfile("MANUAL_UI");
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("<color=#90A4AE>Disabled (zero disk I/O). Turn ON only when creating a debug.log for troubleshooting.</color>", _labelStyle);
            }
        }

        // --- Reusable UI Controls ---

        private static void Section(string title)
        {
            GUILayout.Space(6f);
            GUILayout.Label($"<b><color=#79E2B6>{title}</color></b>", _subHeaderStyle);
        }

        private static void InfoRow(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(250f));
            GUILayout.Label($"<b>{value}</b>", _valueStyle);
            GUILayout.EndHorizontal();
        }

        private static void ToggleRow(string label, MelonLoader.MelonPreferences_Entry<bool> entry)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            bool cur = entry.Value;
            if (GUILayout.Button(cur ? "ON" : "OFF", cur ? _accentButtonStyle : _buttonStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
            {
                entry.Value = !cur;
                MarkCustomDirty();
            }
            GUILayout.EndHorizontal();
        }

        private static void SliderRow(string label, MelonLoader.MelonPreferences_Entry<float> entry, float min, float max, Func<float, string> fmt)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(290f));
            float cur = entry.Value;
            float next = GUILayout.HorizontalSlider(cur, min, max, GUILayout.Width(210f));
            GUILayout.Label(fmt(next), _valueStyle, GUILayout.Width(75f));
            GUILayout.EndHorizontal();

            if (Mathf.Abs(next - cur) > 0.005f)
            {
                entry.Value = next;
                MarkCustomDirty();
            }
        }

        private static void CycleIntRow(string label, MelonLoader.MelonPreferences_Entry<int> entry, int[] values, string[] names)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            int idx = Array.IndexOf(values, entry.Value);
            string disp = idx >= 0 ? names[idx] : entry.Value.ToString();
            if (GUILayout.Button(disp, _buttonStyle, GUILayout.Width(130f), GUILayout.Height(22f)))
            {
                int nextIdx = (idx + 1) % values.Length;
                entry.Value = values[nextIdx];
                MarkCustomDirty();
            }
            GUILayout.EndHorizontal();
        }

        private static void CycleFloatRow(string label, MelonLoader.MelonPreferences_Entry<float> entry, float[] values, string[] names)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            int idx = 0;
            for (int i = 0; i < values.Length; i++)
                if (Mathf.Abs(values[i] - entry.Value) < 0.5f) { idx = i; break; }
            if (GUILayout.Button(names[idx], _buttonStyle, GUILayout.Width(130f), GUILayout.Height(22f)))
            {
                int nextIdx = (idx + 1) % values.Length;
                entry.Value = values[nextIdx];
                MarkCustomDirty();
            }
            GUILayout.EndHorizontal();
        }

        private static void MarkCustomDirty()
        {
            HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
            _dirty = true;
        }

        private static void EnsureStyles()
        {
            if (_stylesReady && UnitySafe.IsAlive(_bgDark)) return;

            _bgDark = MakeTex(new Color(0.08f, 0.10f, 0.12f, 0.96f));
            _bgPanel = MakeTex(new Color(0.11f, 0.14f, 0.17f, 0.95f));
            _bgAccent = MakeTex(new Color(0.16f, 0.56f, 0.43f, 1.0f));
            _bgButton = MakeTex(new Color(0.18f, 0.22f, 0.26f, 1.0f));
            _bgButtonHover = MakeTex(new Color(0.24f, 0.30f, 0.36f, 1.0f));
            _bgHud = MakeTex(new Color(0.06f, 0.08f, 0.10f, 0.80f));

            _windowStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 12, 12)
            };
            _windowStyle.normal.background = _bgDark;

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(10, 10, 8, 8)
            };
            _panelStyle.normal.background = _bgPanel;

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                richText = true
            };
            _headerStyle.normal.textColor = Color.white;

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                richText = true
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                richText = true,
                alignment = TextAnchor.MiddleLeft
            };
            _labelStyle.normal.textColor = new Color(0.88f, 0.91f, 0.94f, 1f);

            _valueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                richText = true,
                alignment = TextAnchor.MiddleRight
            };
            _valueStyle.normal.textColor = new Color(0.75f, 0.95f, 0.86f, 1f);

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                richText = true,
                alignment = TextAnchor.MiddleRight
            };
            _badgeStyle.normal.textColor = Color.white;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                richText = true
            };
            _buttonStyle.normal.background = _bgButton;
            _buttonStyle.hover.background = _bgButtonHover;
            _buttonStyle.active.background = _bgAccent;
            _buttonStyle.normal.textColor = Color.white;
            _buttonStyle.hover.textColor = Color.white;

            _accentButtonStyle = new GUIStyle(_buttonStyle);
            _accentButtonStyle.normal.background = _bgAccent;
            _accentButtonStyle.hover.background = _bgAccent;

            _tabStyle = new GUIStyle(_buttonStyle) { fontStyle = FontStyle.Normal };
            _tabActiveStyle = new GUIStyle(_accentButtonStyle) { fontStyle = FontStyle.Bold };

            _hudBoxStyle = new GUIStyle(GUI.skin.box);
            _hudBoxStyle.normal.background = _bgHud;

            _hudTextStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                richText = true
            };
            _hudTextStyle.normal.textColor = new Color(0.92f, 0.95f, 0.98f, 1f);

            _stylesReady = true;
        }

        private static Texture2D MakeTex(Color col)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    tex.SetPixel(x, y, col);
            tex.Apply();
            return tex;
        }
    }
}
