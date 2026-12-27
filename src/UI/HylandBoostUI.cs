using System;
using Il2CppScheduleOne.PlayerScripts;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Modules;
using HylandBoost.Profiling;
using UnityEngine;

namespace HylandBoost.UI
{
    // Contributors: Add new controls in the matching Draw*Tab() method to keep the F9 overlay synced with ModManagerPlus.
    public static class HylandBoostUI
    {
        public static bool IsMenuOpen { get; private set; }

        private static int _activeTab;
        private static readonly string[] Tabs = { "General", "Quality", "Shadows", "Culling", "CPU & Mem", "Profiler" };
        private static Vector2 _scrollPos;
        private static Rect _windowRect = new(80f, 60f, 700f, 540f);
        private static bool _stylesReady;
        private static bool _pendingAutoSave;
        private static float _autoSaveDueTime;
        private static float _savedFlashUntil;

        public static void TickAutoSave()
        {
            if (!_pendingAutoSave) return;
            if (Time.realtimeSinceStartup >= _autoSaveDueTime)
                FlushAutoSave();
        }

        private static void FlushAutoSave()
        {
            _pendingAutoSave = false;
            HylandBoostMod.ApplyAllOptimizations();
            HylandBoostConfig.Save();
            _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
        }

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
        private static GUIStyle _noteStyle;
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

                    if (_prevLockState == CursorLockMode.Locked &&
                        PlayerCamera.InstanceExists && UnitySafe.IsAlive(PlayerCamera.Instance))
                    {
                        PlayerCamera.Instance.FreeMouse(false);
                        _freedPlayerMouse = true;
                    }

                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;

                    float w = Mathf.Min(720f, Screen.width - 40f);
                    float h = Mathf.Min(560f, Screen.height - 40f);
                    _windowRect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
                }
                else
                {
                    if (_pendingAutoSave)
                        FlushAutoSave();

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

                _hudLine1 = $"<b><color=#4ade80>HYLAND BOOST</color></b> <color=#9EABB8>[{status}]</color>  <color={fpsColor}><b>{PerformanceMonitor.AverageFps:0} FPS</b></color>";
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

            GUILayout.BeginHorizontal();
            GUILayout.Label("<b><color=#4ade80>HYLAND BOOST</color></b> <color=#B0BEC5>v1.0.0 by J1gno</color>", _headerStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                $"<color=#69F0AE><b>{PerformanceMonitor.AverageFps:0} FPS</b></color> ({PerformanceMonitor.FrameTimeMs:0.0}ms) | {ModCompat.GpuVendorName}",
                _badgeStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
                SetMenuOpen(false);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            GUILayout.BeginHorizontal(_panelStyle);
            GUILayout.Label("<b>Presets:</b>", _labelStyle, GUILayout.Width(65f));
            DrawPresetButton("Vanilla", HylandPreset.Vanilla);
            DrawPresetButton("Quality+", HylandPreset.QualityPlus);
            DrawPresetButton("Balanced", HylandPreset.Balanced);
            DrawPresetButton("Max FPS", HylandPreset.MaxFps);
            DrawPresetButton("Potato", HylandPreset.Potato);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (GUILayout.Button(Tabs[i], i == _activeTab ? _tabActiveStyle : _tabStyle, GUILayout.Height(28f)))
                    _activeTab = i;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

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

            GUILayout.BeginHorizontal();
            string saveState = _pendingAutoSave
                ? "<color=#FFD740>Auto-saving...</color>"
                : (Time.realtimeSinceStartup < _savedFlashUntil
                    ? "<color=#4ade80>Saved!</color>"
                    : "<color=#90A4AE>Auto-save ON</color>");
            GUILayout.Label(saveState, _labelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Rescan", _buttonStyle, GUILayout.Width(76f), GUILayout.Height(28f)))
            {
                BatchingAndInstancingOptimizer.TriggerRescan();
                HylandBoostMod.ApplyAllOptimizations();
            }
            if (GUILayout.Button("Reset Defaults", _buttonStyle, GUILayout.Width(115f), GUILayout.Height(28f)))
            {
                _pendingAutoSave = false;
                HylandBoostConfig.ResetToDefaults();
                HylandBoostMod.ApplyAllOptimizations();
                _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
            }
            if (GUILayout.Button("Revert to Vanilla", _accentButtonStyle, GUILayout.Width(130f), GUILayout.Height(28f)))
            {
                _pendingAutoSave = false;
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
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
                _pendingAutoSave = false;
                HylandBoostConfig.ApplyPreset(preset);
                HylandBoostMod.ApplyAllOptimizations();
                _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
            }
        }

        private static void DrawGeneralTab()
        {
            Section("Master Controls");
            ToggleRow("Enable Hyland Boost Engine", HylandBoostConfig.ModEnabled,
                "Turns all Hyland Boost optimizations on or off. Turning OFF restores original Vanilla settings immediately. (Safe)");
            ToggleRow("Show Performance HUD (F8)", HylandBoostConfig.ShowPerformanceHud,
                "Shows a small FPS & frame-time counter in the top-left corner. Turning OFF uses zero HUD overhead. (Safe • No FPS gain)");
            ToggleRow("Show Detailed Telemetry in HUD (Shift+F8)", HylandBoostConfig.ShowDetailedHud,
                "Adds GPU name, memory, and culling counters to the corner HUD. (Safe • No FPS gain)");
            ToggleRow("Enable Troubleshooting Debug Log", HylandBoostConfig.EnableDebugLog,
                "Writes hardware & scene stats to UserData/HylandBoost/debug.log. Keep OFF unless troubleshooting a bug. (Safe)");

            Section("Frame Pacing & Display");
            CycleIntRow("VSync Mode", HylandBoostConfig.VSyncMode, new[] { -1, 0, 1 }, new[] { "Game Default", "Off", "On" },
                "Syncs FPS to monitor refresh rate to prevent screen tearing. Keep Game Default for G-Sync/RTSS; Off reduces input lag. (Safe)");
            CycleIntRow("FPS Limit", HylandBoostConfig.TargetFps, new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { "Default", "Unlimited", "60", "90", "120", "144", "165", "240" },
                "Caps maximum framerate to keep GPU temps & frame pacing steady. Default lets game settings or RTSS decide. (Safe)");

            Section("Spatial Upscaling (FSR 1.0 - Works on NVIDIA, AMD & Intel)");
            SliderRow("Render Scale", HylandBoostConfig.RenderScale, 0.50f, 1.00f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                "Renders 3D graphics at lower resolution then upscales cleanly. 80-90% gives a BIG GPU FPS boost with minimal blur. (Safe • High FPS gain)");
            ToggleRow("Use FSR 1.0 Spatial Upscaling (when Render Scale < 100%)", HylandBoostConfig.UseFsrUpscaling,
                "Uses sharper FSR 1.0 upscaling when Render Scale is below 100%. Works on NVIDIA, AMD & Intel GPUs. (Safe • Recommended ON)");
            SliderRow("FSR Sharpness", HylandBoostConfig.FsrSharpness, 0.0f, 1.0f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                "Controls edge crispness when FSR 1.0 is active. 75-85% looks sharpest without haloing. (Safe • Visual only)");
        }

        private static void DrawQualityTab()
        {
            Section("URP Pipeline & Batching");
            ToggleRow("Force URP SRP Batcher", HylandBoostConfig.ForceSrpBatcher,
                "Groups similar materials so your CPU sends work to your GPU much faster. Always keep ON. (Safe • High FPS gain)");
            ToggleRow("Enable URP Dynamic Batching", HylandBoostConfig.EnableDynamicBatching,
                "Combines small moving objects into fewer draw calls to reduce CPU load. (Safe • Small-Med FPS gain)");
            ToggleRow("Fast sRGB & Render Store Optimization", HylandBoostConfig.FastSrgbAndDiscardStore,
                "Uses faster color math and GPU-vendor-safe buffer handling (Auto on NVIDIA, Discard on AMD). (Safe • Small FPS gain)");
            CycleIntRow("MSAA Samples", HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 }, new[] { "Off", "2x", "4x" },
                "Hardware edge smoothing. Very heavy on GPU — keep Off and use FXAA/SMAA/TAA below for much better FPS. (Safe • High FPS gain when Off)");
            CycleIntRow("Camera Anti-Aliasing", HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2, 3 }, new[] { "Default", "Off", "FXAA", "SMAA", "TAA" },
                "Smooths jagged edges. FXAA is fastest; SMAA is sharper; TAA reduces shimmering; Off gives max FPS. (Safe • Small-Med FPS gain)");
            ToggleRow("HDR Rendering", HylandBoostConfig.AllowHdr,
                "Preserves rich stylized lighting and bright highlights. Keep ON — turning OFF can make colors look flat. (Safe • Small FPS gain if Off)");
            ToggleRow("Camera Depth Texture", HylandBoostConfig.AllowDepthTexture,
                "Needed by water, fog, and outlines. Keep ON — turning OFF breaks fog and water visuals! (Caution: keep ON)");
            ToggleRow("Camera Opaque Texture", HylandBoostConfig.AllowOpaqueTexture,
                "Needed by glass and transparent surfaces. Keep ON with 2x/4x downsampling below for clean glass. (Caution: keep ON)");
            CycleIntRow("Opaque Texture Downsampling", HylandBoostConfig.OpaqueDownsampling, new[] { 0, 1, 2, 3 }, new[] { "None", "2x Bilinear", "4x Box", "4x Bilinear" },
                "Lowers resolution of behind-glass refraction buffers. 2x or 4x saves GPU power with almost no visible difference. (Safe • Small FPS gain)");

            Section("Geometry, Textures & Animation");
            SliderRow("LOD Bias (lower = faster)", HylandBoostConfig.LodBias, 0.30f, 1.50f, v => $"{v:0.00}x",
                "Controls how early distant buildings/props switch to simpler 3D models. 0.65-0.85 boosts FPS with minor pop-in. (Safe • Med FPS gain)");
            CycleIntRow("Maximum LOD Level", HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 }, new[] { "0 (Full)", "1 (Skip LOD0)", "2 (Low)" },
                "Skips highest-detail models even up close. Keep 0 unless on a very slow GPU (1+ makes close objects look blocky). (Safe • Med FPS gain)");
            CycleIntRow("Texture Resolution (Mipmap Limit)", HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 }, new[] { "Full", "Half", "Quarter" },
                "Shrinks all world textures to save VRAM. Keep Full unless your GPU has <=3GB VRAM (Half looks blurry). (Safe • VRAM saver)");
            ToggleRow("Texture Mipmap Streaming", HylandBoostConfig.EnableMipmapStreaming,
                "Loads high-res textures only for objects near you, saving VRAM and reducing hitching. (Safe • Stutter & VRAM fix)");
            CycleIntRow("Skinned Mesh Bone Weights", HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 }, new[] { "1 Bone", "2 Bones", "4 Bones" },
                "Controls NPC animation smoothness. 2 Bones cuts ~40% animation cost with clean joints; 1 Bone can pinch elbows. (Safe • Med CPU/GPU gain)");
            CycleIntRow("Anisotropic Filtering", HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 }, new[] { "Off", "Per Texture", "Force On" },
                "Keeps roads and floors sharp at an angle. Per Texture costs almost zero FPS and prevents blurry ground. (Safe • Keep Per Texture)");
            ToggleRow("Realtime Reflection Probes", HylandBoostConfig.RealtimeReflectionProbes,
                "Updates live shiny reflections in real time. Keeping OFF saves significant GPU power with tiny visual impact. (Safe • Med FPS gain when Off)");

            Section("Post-Processing & Renderer Features");
            ToggleRow("Preserve Gameplay & Mod Post-FX (BlueSkyMod / Drug Effects)", HylandBoostConfig.RespectGameplayAndModPostFx,
                "Keeps active drug visuals and mods like Blue Sky Mod working even when Bloom/CA are turned off below. (Safe • Recommended ON)");
            ToggleRow("SSAO (Screen-Space Ambient Occlusion - Heavy)", HylandBoostConfig.EnableSsao,
                "Adds soft dark contact shadows in corners. Very heavy on GPU — turning OFF gives a BIG FPS jump! (Safe • High FPS gain when Off)");
            ToggleRow("God Rays", HylandBoostConfig.EnableGodRays,
                "Adds glowing sunbeams through the sky. Turning OFF gives a nice GPU boost outdoors. (Safe • Med FPS gain when Off)");
            ToggleRow("Beautify Full-Screen Filter (Heavy on iGPUs)", HylandBoostConfig.EnableBeautify,
                "Extra color-sharpening filter over the whole screen. Turning OFF saves 2-4ms on mid/low GPUs & laptops. (Safe • High FPS gain when Off)");
            ToggleRow("Bloom", HylandBoostConfig.EnableBloom,
                "Adds a soft glow around bright lights and signs. Low-medium GPU cost. (Safe • Small FPS gain when Off)");
            ToggleRow("Depth of Field", HylandBoostConfig.EnableDepthOfField,
                "Blurs distant backgrounds. OFF by default for sharper vision and free extra FPS. (Safe • Small-Med FPS gain when Off)");
            ToggleRow("Chromatic Aberration", HylandBoostConfig.EnableChromaticAberration,
                "Adds color fringing around screen edges. Turning OFF looks cleaner with a tiny FPS win. (Safe • Tiny FPS gain)");
            ToggleRow("Vignette", HylandBoostConfig.EnableVignette,
                "Subtly darkens screen corners. Very cheap effect — personal visual preference. (Safe • Tiny FPS gain)");
        }

        private static void DrawShadowsTab()
        {
            Section("Directional Sun Shadows");
            ToggleRow("Enable Main Shadows", HylandBoostConfig.EnableMainShadows,
                "Toggles outdoor sun shadows. Turning OFF gives a huge FPS boost, but makes the world look flat. (Safe • Very High FPS gain if Off)");
            CycleIntRow("Main Shadow Resolution", HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" },
                "Sharpness of sun shadows. 1024 is the best balance; 512 is great for low-end GPUs. (Safe • High FPS gain at 512-1024)");
            SliderRow("Shadow Draw Distance", HylandBoostConfig.ShadowDistance, 15f, 150f, v => $"{v:0}m",
                "How far away sun shadows appear. Lowering to 40-65m cuts heavy GPU & CPU shadow work. (Safe • High FPS gain)");
            CycleIntRow("Shadow Cascades", HylandBoostConfig.ShadowCascades, new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" },
                "Number of shadow quality zones. 2 cascades cuts shadow passes in half vs 4; 1 is fastest. (Safe • High FPS gain)");
            CycleIntRow("Soft Shadow Quality", HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { "Off (Hard)", "Low", "Medium", "High" },
                "Smooths jagged shadow edges. Low looks great and runs fast; Off gives hard shadows for max FPS. (Safe • Med FPS gain)");

            Section("Local / Point / Spot Lights");
            ToggleRow("Enable Additional Light Shadows", HylandBoostConfig.EnableAdditionalLightShadows,
                "Lets street lamps & indoor lights cast shadows. Turning OFF boosts night/indoor FPS significantly. (Safe • High FPS gain when Off)");
            CycleIntRow("Additional Shadow Atlas", HylandBoostConfig.AdditionalShadowResolution,
                new[] { 256, 512, 1024, 2048 }, new[] { "256", "512", "1024", "2048" },
                "Sharpness of lamp/indoor light shadows when enabled above. 512 is fast and clean. (Safe • Med FPS gain)");
            CycleIntRow("Max Additional Lights Per Object", HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 4, 6, 8 }, new[] { "0", "1", "2", "4", "6", "8" },
                "Limits how many nearby lamps can light up one surface at once. 2-4 saves heavy GPU shading at night. (Safe • Med-High FPS gain)");
            SliderRow("Schedule I World Light Distance Scale", HylandBoostConfig.OptimizedLightDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                "Turns off far-away town & building lights sooner. Huge night-time FPS boost at 50-75%. (Safe • High FPS gain)");
            SliderRow("Shadow LOD Distance Scale", HylandBoostConfig.ShadowLodDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                "Fades local light shadows out sooner at a distance. (Safe • Med FPS gain)");

            Section("Small Clutter Shadow Stripping");
            ToggleRow("Disable Shadow Casting on Tiny Props", HylandBoostConfig.StripSmallPropShadows,
                "Stops tiny bottles, trash, and small clutter from casting expensive shadows. Virtually invisible visually! (Safe • Med-High FPS gain)");
            SliderRow("Small Prop Cutoff Radius", HylandBoostConfig.SmallPropShadowRadius, 0.10f, 1.50f, v => $"{v:0.00}m",
                "Objects smaller than this radius won't cast shadows. 0.35-0.50m hides clutter shadows without touching furniture. (Safe)");
        }

        private static void DrawCullingTab()
        {
            Section("Draw-Call Instancing & Camera Culling");
            ToggleRow("Force GPU Instancing on Eligible Scene Materials", HylandBoostConfig.EnableGpuInstancingBoost,
                "Batches identical props & buildings together once per scene load for faster rendering. Keep ON! (Safe • High FPS gain)");
            ToggleRow("Mod-Safe Shader Allowlist (Protects Custom Mod Shaders)", HylandBoostConfig.StrictSafeShaderInstancing,
                "Only applies instancing to verified Unity/Schedule I shaders so custom modded items never glitch. Keep ON! (Safe • Mod-safe)");
            ToggleRow("Use Spherical Camera Layer Culling", HylandBoostConfig.EnableSphericalLayerCulling,
                "Hides distant objects smoothly by true distance instead of screen edge, preventing corner pop-in. (Safe • Small FPS gain)");
            SliderRow("Camera Far Clip Plane (0 = Vanilla)", HylandBoostConfig.FarClipDistance, 0f, 900f, v => v < 50f ? "Vanilla" : $"{v:0}m",
                "Maximum view distance before far-away terrain stops drawing. 300-450m is great for Hyland Point. (Safe • Med FPS gain)");
            SliderRow("Schedule I Layer Cull Scale (Trash/NPC/Items)", HylandBoostConfig.LayerCullScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                "Hides far-away trash, stored items, glass, and distant NPCs sooner. 65-80% boosts busy town FPS. (Safe • Med-High FPS gain)");
            ToggleRow("Optimize Built-In Burst ShadowCasterCuller", HylandBoostConfig.OptimizeShadowCasterCuller,
                "Ensures Schedule I's built-in off-screen shadow culler stays active and responsive. (Safe • Med FPS gain)");

            Section("Volumetric Light Beams (VLB) - Big GPU Win");
            ToggleRow("Disable All Volumetric Light Beams", HylandBoostConfig.DisableVolumetricBeams,
                "Removes glowing fog-cone beams from streetlamps & headlights. Huge night FPS boost on mid/low GPUs! (Safe • High GPU gain)");
            SliderRow("Volumetric Beam Cull Distance", HylandBoostConfig.VolumetricBeamCullDistance, 10f, 120f, v => $"{v:0}m",
                "Hides glowing light cones beyond this distance when beams are enabled. 30-45m looks great and runs fast. (Safe • Med FPS gain)");
            ToggleRow("Disable Volumetric Dust Particles", HylandBoostConfig.DisableVolumetricDust,
                "Removes tiny floating dust specks inside light beams that cause heavy GPU overdraw. Barely noticeable! (Safe • Med FPS gain)");

            Section("Entities, Particles & World-Space UI");
            SliderRow("NPC Avatar Cull Distance Scale", HylandBoostConfig.AvatarCullDistanceScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                "Hides very distant NPC body models sooner (NPCs still simulate normally!). 70-85% saves CPU/GPU. (Safe • Med FPS gain)");
            ToggleRow("Cull Off-Screen NPC Animators", HylandBoostConfig.CullOffscreenAnimators,
                "Stops calculating bone animations for NPCs behind you or off-screen. Free CPU win! (Safe • Med CPU gain)");
            SliderRow("Particle System Cull Distance", HylandBoostConfig.ParticleCullDistance, 15f, 150f, v => $"{v:0}m",
                "Hides smoke, sparks, and effects beyond this distance (never hides your own player effects). (Safe • Small-Med FPS gain)");
            SliderRow("World-Space Canvas Cull Distance", HylandBoostConfig.WorldCanvasCullDistance, 10f, 80f, v => $"{v:0}m",
                "Hides far-away floating world labels (automatically skips shops, stations, phones & mod UIs). (Safe • Small FPS gain)");
        }

        private static void DrawCpuTab()
        {
            Section("Stutter Elimination (Incremental Garbage Collector)");
            ToggleRow("Optimize Incremental GC Time Slice", HylandBoostConfig.OptimizeIncrementalGc,
                "Spreads memory cleanup across tiny slices so you get fewer sudden 20-40ms freeze spikes. (Safe • Cuts stutters)");
            SliderRow("Incremental GC Slice Budget", HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5f, 4.0f, v => $"{v:0.0} ms",
                "Max milliseconds per frame spent cleaning memory. 1.0-1.5ms keeps frames smooth without backlog. (Safe • Stutter fix)");

            Section("Asset Streaming & Upload");
            CycleIntRow("Async Upload Time Slice", HylandBoostConfig.AsyncUploadTimeSliceMs, new[] { 2, 4, 6, 8 }, new[] { "2 ms", "4 ms", "6 ms", "8 ms" },
                "Time per frame spent uploading new textures to GPU. 2-4ms reduces stutters when entering new areas. (Safe • Stutter fix)");
            CycleIntRow("Async Upload Buffer Size", HylandBoostConfig.AsyncUploadBufferMb, new[] { 4, 8, 16, 32 }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" },
                "Memory buffer for texture streaming (auto-capped to 8MB on <=4GB GPUs). 16MB is ideal for 6GB+ GPUs. (Safe)");

            Section("Physics Engine (Advanced)");
            ToggleRow("Disable Physics.autoSyncTransforms (Advanced)", HylandBoostConfig.DisableAutoSyncTransforms,
                "Saves a little CPU by skipping instant collider syncs. CAUTION: Keep OFF if using mods that teleport items/NPCs!");
            CycleFloatRow("Physics Tick Rate (Advanced)", HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f }, new[] { "Vanilla", "50 Hz", "40 Hz", "30 Hz" },
                "Lowers how often physics calculates per second. CAUTION: Keep Vanilla (50Hz) — lower values can change car/skateboard feel!");
        }

        private static void DrawProfilerTab()
        {
            Section("Live Performance Status (Zero Background Telemetry)");
            InfoRow("GPU Hardware", $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            InfoRow("Renderer Pipeline", UrpRendererOptimizer.ActiveRendererSummary);
            InfoRow("Average / 1% Low FPS", $"{PerformanceMonitor.AverageFps:0.0} FPS / {PerformanceMonitor.OnePercentLowFps:0.0} FPS ({PerformanceMonitor.FrameTimeMs:0.00} ms)");
            InfoRow("Hyland Boost Per-Frame Overhead", $"{PerformanceMonitor.ModTickMs:0.000} ms");
            InfoRow("Managed Heap & GC", $"{PerformanceMonitor.ManagedHeapMb:0.0} MB (GC Gen 0/1/2: {PerformanceMonitor.GcGen0Count}/{PerformanceMonitor.GcGen1Count}/{PerformanceMonitor.GcGen2Count})");

            Section("Active Hyland Boost Optimization Impact");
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

        private static void Section(string title)
        {
            GUILayout.Space(6f);
            GUILayout.Label($"<b><color=#4ade80>{title}</color></b>", _subHeaderStyle);
        }

        private static void InfoRow(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle, GUILayout.Width(250f));
            GUILayout.Label($"<b>{value}</b>", _valueStyle);
            GUILayout.EndHorizontal();
        }

        private static void ToggleRow(string label, MelonLoader.MelonPreferences_Entry<bool> entry, string note = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            bool cur = entry.Value;
            if (GUILayout.Button(cur ? "ON" : "OFF", cur ? _accentButtonStyle : _buttonStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
            {
                entry.Value = !cur;
                bool keepPreset = entry == HylandBoostConfig.ModEnabled ||
                                  entry == HylandBoostConfig.ShowPerformanceHud ||
                                  entry == HylandBoostConfig.ShowDetailedHud ||
                                  entry == HylandBoostConfig.EnableDebugLog;
                ApplyAndAutoSaveImmediate(!keepPreset);
            }
            GUILayout.EndHorizontal();
            DrawNote(note);
        }

        private static void SliderRow(string label, MelonLoader.MelonPreferences_Entry<float> entry, float min, float max, Func<float, string> fmt, string note = null)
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
                ScheduleDebouncedAutoSave();
            }
            DrawNote(note);
        }

        private static void CycleIntRow(string label, MelonLoader.MelonPreferences_Entry<int> entry, int[] values, string[] names, string note = null)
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
                bool keepPreset = entry == HylandBoostConfig.VSyncMode || entry == HylandBoostConfig.TargetFps;
                ApplyAndAutoSaveImmediate(!keepPreset);
            }
            GUILayout.EndHorizontal();
            DrawNote(note);
        }

        private static void CycleFloatRow(string label, MelonLoader.MelonPreferences_Entry<float> entry, float[] values, string[] names, string note = null)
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
                ApplyAndAutoSaveImmediate(true);
            }
            GUILayout.EndHorizontal();
            DrawNote(note);
        }

        private static void DrawNote(string note)
        {
            if (string.IsNullOrEmpty(note)) return;
            GUILayout.Label(note, _noteStyle);
            GUILayout.Space(4f);
        }

        private static void ApplyAndAutoSaveImmediate(bool markCustom)
        {
            if (markCustom)
                HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
            FlushAutoSave();
        }

        private static void ScheduleDebouncedAutoSave()
        {
            HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
            _pendingAutoSave = true;
            _autoSaveDueTime = Time.realtimeSinceStartup + 0.35f;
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

            _noteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = true,
                padding = new RectOffset(4, 12, 0, 2)
            };
            _noteStyle.normal.textColor = new Color(0.58f, 0.65f, 0.72f, 1f);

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
