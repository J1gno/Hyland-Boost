using System;
using System.Linq;
using System.Reflection;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Modules;
using HylandBoost.Profiling;
using HylandBoost.UI;
using UnityEngine;

namespace HylandBoost.Core
{
    /// <summary>
    /// Optional, reflection-based native integration with ModManagerPlus (Nexus #3416).
    /// Zero hard DLL dependency: silently skips if ModManagerPlusCore is not installed.
    /// Exposes native pages, presets, live controls, keybinds, health checks, and quick actions
    /// directly inside the ModManagerPlus UI.
    /// </summary>
    public static class ModManagerPlusIntegration
    {
        public static bool IsRegistered { get; private set; }

        private static Assembly _coreAsm;
        private static object _mmpMod;
        private static object _featUrp;
        private static object _featCulling;
        private static object _featHarmony;
        private static object _featDebug;

        private static Type _tApplies;
        private static Type _tTone;
        private static Type _tHealth;
        private static Type _tLayout;
        private static Type _tPageLayout;

        private static object _appliesLive;
        private static object _toneInfo;
        private static object _toneOk;
        private static object _toneWarn;
        private static object _healthOk;
        private static object _healthDegraded;
        private static object _healthOff;
        private static object _layoutList;
        private static object _layoutTwoCol;
        private static object _layoutTiles;
        private static object _pageTabs;

        private static readonly string[] PresetOptions = { "Custom", "Vanilla", "QualityPlus", "Balanced", "MaxFps", "Potato" };
        private static readonly string[] PresetLabels = { "Custom", "Vanilla (Paused)", "Quality+", "Balanced", "Max FPS", "Potato (Clean)" };

        public static void TryRegister()
        {
            if (IsRegistered) return;

            try
            {
                _coreAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "ModManagerPlusCore", StringComparison.OrdinalIgnoreCase));

                if (_coreAsm == null)
                    return;

                var tMmp = _coreAsm.GetType("ModManagerPlus.Api.Mmp");
                var tInfo = _coreAsm.GetType("ModManagerPlus.Api.MmpModInfo");
                _tApplies = _coreAsm.GetType("ModManagerPlus.Api.MmpApplies");
                _tTone = _coreAsm.GetType("ModManagerPlus.Api.MmpTone");
                _tHealth = _coreAsm.GetType("ModManagerPlus.Api.MmpHealth");
                _tLayout = _coreAsm.GetType("ModManagerPlus.Api.MmpLayout");
                _tPageLayout = _coreAsm.GetType("ModManagerPlus.Api.MmpPageLayout");

                if (tMmp == null || tInfo == null)
                    return;

                _appliesLive = ParseEnum(_tApplies, "Live", 1);
                _toneInfo = ParseEnum(_tTone, "Info", 0);
                _toneOk = ParseEnum(_tTone, "Ok", 1);
                _toneWarn = ParseEnum(_tTone, "Warn", 2);
                _healthOk = ParseEnum(_tHealth, "Ok", 1);
                _healthDegraded = ParseEnum(_tHealth, "Degraded", 2);
                _healthOff = ParseEnum(_tHealth, "Off", 3);
                _layoutList = ParseEnum(_tLayout, "List", 0);
                _layoutTwoCol = ParseEnum(_tLayout, "TwoColumns", 1);
                _layoutTiles = ParseEnum(_tLayout, "Tiles", 3);
                _pageTabs = ParseEnum(_tPageLayout, "Tabs", 1);

                object info = Activator.CreateInstance(tInfo, "hyland_boost", "HylandBoost");
                SetProp(info, "DisplayNameDe", "HylandBoost");
                SetProp(info, "DescriptionEn",
                    "Performance & FPS booster for Schedule I by J1gno. Makes the game run smoother on NVIDIA, AMD, and Intel PCs without ruining visuals or touching your save files. Safe to remove anytime.");
                SetProp(info, "DescriptionDe",
                    "Leistungs- & FPS-Booster fuer Schedule I von J1gno. Laesst das Spiel auf NVIDIA-, AMD- und Intel-PCs fluessiger laufen, ohne die Optik zu zerstoeren oder Spielstaende zu veraendern. Jederzeit sicher entfernbar.");
                SetProp(info, "AccentColor", "#2fc4b2");
                SetProp(info, "Family", "Performance");
                SetProp(info, "PreferenceCategories", new[]
                {
                    "HylandBoost_General",
                    "HylandBoost_Renderer",
                    "HylandBoost_Shadows",
                    "HylandBoost_Culling",
                    "HylandBoost_CPU"
                });
                SetProp(info, "Changelog", (Func<string>)GetChangelogText);

                var registerMethod = tMmp.GetMethod("Register", BindingFlags.Public | BindingFlags.Static);
                _mmpMod = registerMethod?.Invoke(null, new[] { info });
                if (_mmpMod == null)
                    return;

                Invoke(_mmpMod, "SetVersionInfo", "1.0.0");

                RegisterFeatures();
                RegisterActions();
                RegisterPages();

                IsRegistered = true;
                UpdateStatus();
                MelonLogger.Msg("Registered native HylandBoost pages & health checks with ModManagerPlus.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"ModManagerPlus native integration skipped: {ex.Message}");
                _mmpMod = null;
                IsRegistered = false;
            }
        }

        public static void Unregister()
        {
            if (!IsRegistered || _mmpMod == null) return;
            try
            {
                Invoke(_mmpMod, "Unregister");
            }
            catch { }
            _mmpMod = null;
            IsRegistered = false;
        }

        public static void UpdateStatus()
        {
            if (!IsRegistered || _mmpMod == null) return;
            try
            {
                if (ModCompat.IsModActive)
                {
                    string preset = HylandBoostConfig.ActivePreset.Value;
                    Invoke(_mmpMod, "SetStatus", _toneOk,
                        $"Active ({preset}) | {ModCompat.GpuVendorName}",
                        $"Aktiv ({preset}) | {ModCompat.GpuVendorName}");

                    ReportFeature(_featUrp, _healthOk,
                        UrpRendererOptimizer.ActiveRendererSummary,
                        UrpRendererOptimizer.ActiveRendererSummary);

                    ReportFeature(_featCulling, _healthOk,
                        $"Instanced +{BatchingAndInstancingOptimizer.InstancedMaterialsBoosted} | Small Shadows -{BatchingAndInstancingOptimizer.SmallPropShadowsStripped} | Lights {SmartCullingOptimizer.OptimizedLightsTuned}",
                        $"Instanziert +{BatchingAndInstancingOptimizer.InstancedMaterialsBoosted} | Kleinschatten -{BatchingAndInstancingOptimizer.SmallPropShadowsStripped} | Lichter {SmartCullingOptimizer.OptimizedLightsTuned}");
                }
                else
                {
                    Invoke(_mmpMod, "SetStatus", _toneWarn,
                        "Paused (Vanilla settings restored)",
                        "Pausiert (Vanilla-Einstellungen wiederhergestellt)");

                    ReportFeature(_featUrp, _healthOff, "Vanilla URP settings active.", "Vanilla-URP aktiv.");
                    ReportFeature(_featCulling, _healthOff, "Culling & instancing paused.", "Culling & Instanzierung pausiert.");
                }

                ReportFeature(_featHarmony,
                    CpuAndMemoryOptimizer.HarmonyPatched ? _healthOk : _healthDegraded,
                    CpuAndMemoryOptimizer.HarmonyPatched ? "Settings & PlayerCamera postfixes active (Priority.Last)." : "Harmony hooks inactive.",
                    CpuAndMemoryOptimizer.HarmonyPatched ? "Settings- & PlayerCamera-Hooks aktiv (Priority.Last)." : "Harmony-Hooks inaktiv.");

                ReportFeature(_featDebug,
                    HylandBoostConfig.EnableDebugLog.Value ? _healthOk : _healthOff,
                    HylandBoostConfig.EnableDebugLog.Value
                        ? $"Writing UserData/HylandBoost/debug.log ({DebugProfilerLogger.SnapshotCount} snapshots)."
                        : "Off by default (zero disk I/O).",
                    HylandBoostConfig.EnableDebugLog.Value
                        ? $"Schreibt UserData/HylandBoost/debug.log ({DebugProfilerLogger.SnapshotCount} Snapshots)."
                        : "Standardmaessig aus (kein Disk-I/O).");
            }
            catch { }
        }

        private static void RegisterFeatures()
        {
            _featUrp = Invoke(_mmpMod, "AddFeature", "urp_pipeline", "URP Pipeline & Shadows", "URP-Pipeline & Schatten");
            _featCulling = Invoke(_mmpMod, "AddFeature", "batching_culling", "GPU Instancing & Culling", "GPU-Instanzierung & Culling");
            _featHarmony = Invoke(_mmpMod, "AddFeature", "harmony_hooks", "Settings & Camera Hooks", "Einstellungs- & Kamera-Hooks");
            _featDebug = Invoke(_mmpMod, "AddFeature", "debug_log", "Troubleshooting Debug Log", "Fehlerbehebungs-Protokoll");
        }

        private static void RegisterActions()
        {
            Invoke(_mmpMod, "AddAction", "open_overlay", "Open F9 Overlay", "F9-Overlay oeffnen", (Action)(() =>
            {
                HylandBoostUI.SetMenuOpen(true);
            }));

            Invoke(_mmpMod, "AddAction", "rescan_scene", "Rescan Scene", "Szene neu scannen", (Action)(() =>
            {
                BatchingAndInstancingOptimizer.TriggerRescan();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, "Scene rescan queued.", "Szenen-Scan gestartet.");
            }));

            object dumpAct = Invoke(_mmpMod, "AddAction", "dump_debug", "Dump Troubleshooting Profile", "Profil-Snapshot erstellen", (Action)(() =>
            {
                DebugProfilerLogger.DumpFullProfile("MMP_ACTION");
                UpdateStatus();
                Notify(_toneInfo, "Wrote snapshot to UserData/HylandBoost/debug.log.", "Snapshot in UserData/HylandBoost/debug.log gespeichert.");
            }));
            Invoke(dumpAct, "EnabledIf", (Func<bool>)(() => HylandBoostConfig.EnableDebugLog.Value));

            object vanillaAct = Invoke(_mmpMod, "AddAction", "restore_vanilla", "Restore Vanilla Settings", "Vanilla wiederherstellen", (Action)(() =>
            {
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneWarn, "Restored pure Vanilla settings.", "Vanilla-Einstellungen wiederhergestellt.");
            }));
            Invoke(vanillaAct, "Confirm",
                "Pause HylandBoost and restore all original Vanilla graphics settings?",
                "HylandBoost pausieren und alle urspruenglichen Vanilla-Grafikeinstellungen wiederherstellen?");
        }

        private static void RegisterPages()
        {
            // PAGE 1: Overview & Presets
            object pOverview = Invoke(_mmpMod, "AddPage", "overview", "Overview", "Uebersicht");
            Invoke(pOverview, "Layout", _pageTabs);

            object sStatus = Invoke(pOverview, "AddSection", "status", "Live Status", "Live-Status");
            Invoke(sStatus, "Layout", _layoutTiles);
            AddInfo(sStatus, "gpu_info", "GPU", "GPU", () => $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            AddInfo(sStatus, "fps_info", "FPS / 1% Low", "FPS / 1% Low", () =>
                PerformanceMonitor.AverageFps > 0.1f
                    ? $"{PerformanceMonitor.AverageFps:0} FPS / {PerformanceMonitor.OnePercentLowFps:0} (1% low)"
                    : "Open HUD to measure");
            AddInfo(sStatus, "renderer_info", "Pipeline", "Pipeline", () => UrpRendererOptimizer.ActiveRendererSummary);
            AddInfo(sStatus, "save_safety", "Save Safety", "Spielstand-Sicherheit", () => "Zero save writes (safe to remove mid-save)");

            object sPreset = Invoke(pOverview, "AddSection", "presets", "Presets & Master Controls", "Voreinstellungen & Steuerung");
            Invoke(sPreset, "Layout", _layoutTwoCol);
            AddChoice(sPreset, "active_preset", "Optimization Preset", "Optimierungsprofil",
                () =>
                {
                    int idx = Array.FindIndex(PresetOptions, p => string.Equals(p, HylandBoostConfig.ActivePreset.Value, StringComparison.OrdinalIgnoreCase));
                    return idx >= 0 ? idx : 0;
                },
                idx =>
                {
                    if (idx <= 0 || idx >= PresetOptions.Length) return;
                    if (Enum.TryParse<HylandPreset>(PresetOptions[idx], out var preset))
                    {
                        HylandBoostConfig.ApplyPreset(preset);
                        HylandBoostMod.ApplyAllOptimizations();
                    }
                },
                PresetLabels, PresetLabels,
                "Balanced is recommended for most GPUs. Potato keeps sharp textures, HDR, and lightweight shadows.");

            AddToggle(sPreset, "mod_enabled", "Enable HylandBoost", "HylandBoost aktivieren", HylandBoostConfig.ModEnabled,
                "Master switch. Turning off restores original Vanilla settings immediately.");
            AddToggle(sPreset, "show_hud", "Show Performance HUD", "Leistungs-HUD anzeigen", HylandBoostConfig.ShowPerformanceHud,
                "Compact corner FPS / frame-time overlay.");
            AddToggle(sPreset, "detailed_hud", "Detailed HUD", "Detailliertes HUD", HylandBoostConfig.ShowDetailedHud,
                "Shows GPU, instancing, and culling counts in the HUD.");

            object sUpscale = Invoke(pOverview, "AddSection", "upscaling", "Spatial Upscaling (FSR 1.0 - NVIDIA, AMD & Intel) & Display", "Skalierung (FSR 1.0) & Anzeige");
            Invoke(sUpscale, "Layout", _layoutTwoCol);
            AddSlider(sUpscale, "render_scale", "Render Scale", "Render-Skalierung", HylandBoostConfig.RenderScale, 0.50, 1.00, 0.05,
                "Lower render scale boosts GPU FPS. FSR 1.0 works on NVIDIA, AMD, and Intel GPUs.");
            AddToggle(sUpscale, "use_fsr", "Use FSR 1.0 Upscaling", "FSR 1.0 verwenden", HylandBoostConfig.UseFsrUpscaling,
                "Sharper spatial upscaling whenever Render Scale < 100%.");
            AddSlider(sUpscale, "fsr_sharpness", "FSR Sharpness", "FSR-Schaerfe", HylandBoostConfig.FsrSharpness, 0.0, 1.0, 0.05,
                "RCAS sharpening strength when FSR 1.0 is active.");
            AddIntChoice(sUpscale, "vsync_mode", "VSync Mode", "VSync-Modus", HylandBoostConfig.VSyncMode,
                new[] { -1, 0, 1 }, new[] { "Game / Driver Default", "Off", "On" },
                "Default (-1) lets game settings, G-Sync, or RTSS stay in control.");
            AddIntChoice(sUpscale, "target_fps", "FPS Limit", "FPS-Limit", HylandBoostConfig.TargetFps,
                new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { "Game / RTSS Default", "Unlimited", "60", "90", "120", "144", "165", "240" },
                "Default (-1) avoids conflicting with RTSS or driver frame limiters.");

            // PAGE 2: Quality & Post-FX
            object pQuality = Invoke(_mmpMod, "AddPage", "quality", "Quality & Post-FX", "Qualitaet & Effekte");
            Invoke(pQuality, "Layout", _pageTabs);

            object sUrp = Invoke(pQuality, "AddSection", "urp", "URP Pipeline & Geometry", "URP-Pipeline & Geometrie");
            Invoke(sUrp, "Layout", _layoutTwoCol);
            AddToggle(sUrp, "srp_batcher", "Force URP SRP Batcher", "URP SRP-Batcher erzwingen", HylandBoostConfig.ForceSrpBatcher, "Major CPU draw-call optimization.");
            AddToggle(sUrp, "dyn_batching", "Dynamic Batching", "Dynamisches Batching", HylandBoostConfig.EnableDynamicBatching, "Batches small dynamic meshes.");
            AddIntChoice(sUrp, "msaa", "MSAA Samples", "MSAA", HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 }, new[] { "Off", "2x", "4x" }, "Hardware MSAA (Off recommended with FXAA/SMAA).");
            AddIntChoice(sUrp, "camera_aa", "Camera Anti-Aliasing", "Kamera-Kantenglaettung", HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2 }, new[] { "Game Default", "Off", "FXAA", "SMAA" }, "FXAA is fast and clean.");
            AddToggle(sUrp, "hdr", "HDR Rendering", "HDR-Rendering", HylandBoostConfig.AllowHdr, "Keep ON to preserve stylized lighting & colors.");
            AddSlider(sUrp, "lod_bias", "LOD Bias", "LOD-Faktor", HylandBoostConfig.LodBias, 0.35, 1.50, 0.05, "Lower values switch distant models to simpler LODs sooner.");
            AddIntChoice(sUrp, "max_lod", "Maximum LOD Level", "Maximaler LOD", HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 }, new[] { "0 (Full)", "1 (Skip LOD0)", "2 (Low)" }, "Keep 0 for crisp close-up geometry.");
            AddIntChoice(sUrp, "tex_mip", "Texture Resolution", "Texturaufloesung", HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 }, new[] { "Full", "Half", "Quarter" }, "Lower only on <= 3GB VRAM GPUs.");
            AddToggle(sUrp, "mip_stream", "Texture Mipmap Streaming", "Mipmap-Streaming", HylandBoostConfig.EnableMipmapStreaming, "Reduces VRAM pressure.");
            AddIntChoice(sUrp, "skin_weights", "NPC Skin Bone Weights", "NPC-Knochengewichte", HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 }, new[] { "1 Bone", "2 Bones (Recommended)", "4 Bones" }, "2 Bones saves ~40% skinning cost with clean joints.");
            AddIntChoice(sUrp, "aniso", "Anisotropic Filtering", "Anisotrope Filterung", HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 }, new[] { "Off", "Per Texture", "Force On" }, "Keeps roads and ground sharp at oblique angles.");

            object sPost = Invoke(pQuality, "AddSection", "postfx", "Post-Processing & Renderer Features", "Post-Processing & Effekte");
            Invoke(sPost, "Layout", _layoutTwoCol);
            AddToggle(sPost, "respect_mod_fx", "Preserve Gameplay & Mod Post-FX", "Spiel- & Mod-Effekte schuetzen", HylandBoostConfig.RespectGameplayAndModPostFx,
                "Protects BlueSkyMod and drug visual overrides on Bloom / Chromatic Aberration.");
            AddToggle(sPost, "dof", "Depth of Field", "Tiefenschaerfe (DoF)", HylandBoostConfig.EnableDepthOfField, "Disabled by default for cleaner visuals and extra FPS.");
            AddToggle(sPost, "ssao", "SSAO (Heavy GPU)", "SSAO (GPU-intensiv)", HylandBoostConfig.EnableSsao, "Disabling SSAO gives a large GPU boost.");
            AddToggle(sPost, "beautify", "Beautify Full-Screen Filter", "Beautify-Filter", HylandBoostConfig.EnableBeautify, "Disabling saves 2-4ms on mid/low GPUs.");
            AddToggle(sPost, "godrays", "God Rays", "Lichtstrahlen", HylandBoostConfig.EnableGodRays, "Volumetric sun shafts.");
            AddToggle(sPost, "bloom", "Bloom", "Bloom", HylandBoostConfig.EnableBloom, "Soft glow on bright lights.");
            AddToggle(sPost, "ca", "Chromatic Aberration", "Chromatische Aberration", HylandBoostConfig.EnableChromaticAberration, "Lens edge color split.");
            AddToggle(sPost, "vignette", "Vignette", "Vignette", HylandBoostConfig.EnableVignette, "Subtle edge darkening.");

            // PAGE 3: Shadows & Culling
            object pShadCull = Invoke(_mmpMod, "AddPage", "shadows_culling", "Shadows & Culling", "Schatten & Culling");
            Invoke(pShadCull, "Layout", _pageTabs);

            object sShad = Invoke(pShadCull, "AddSection", "shadows", "Shadows & Lighting", "Schatten & Beleuchtung");
            Invoke(sShad, "Layout", _layoutTwoCol);
            AddToggle(sShad, "main_shadows", "Main Sun Shadows", "Hauptschatten", HylandBoostConfig.EnableMainShadows, "Directional sunlight shadows.");
            AddIntChoice(sShad, "main_shad_res", "Sun Shadow Resolution", "Schattenaufloesung", HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" }, "1024px is the sweet spot.");
            AddSlider(sShad, "shad_dist", "Shadow Distance (m)", "Schattendistanz (m)", HylandBoostConfig.ShadowDistance, 15, 150, 5, "Shorter shadow distance saves heavy GPU & CPU draw calls.");
            AddIntChoice(sShad, "shad_cascades", "Shadow Cascades", "Schattenkaskaden", HylandBoostConfig.ShadowCascades,
                new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" }, "2 cascades saves half the shadow passes vs 4.");
            AddIntChoice(sShad, "soft_shad", "Soft Shadow Quality", "Weiche Schatten", HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { "Off (Hard)", "Low", "Medium", "High" }, "PCF shadow filter quality.");
            AddToggle(sShad, "add_light_shad", "Local Light Shadows", "Lokale Lichtschatten", HylandBoostConfig.EnableAdditionalLightShadows, "Shadows from point/spot lamps.");
            AddIntChoice(sShad, "max_add_lights", "Max Local Lights / Object", "Max. Lichter / Objekt", HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 3, 4, 6, 8 }, new[] { "0", "1", "2", "3", "4", "6", "8" }, "Caps per-pixel lights shaded per mesh.");
            AddSlider(sShad, "opt_light_scale", "World Light Distance Scale", "Lichtdistanz-Skala", HylandBoostConfig.OptimizedLightDistanceScale, 0.25, 1.0, 0.05, "Scales Schedule I OptimizedLight cull range.");
            AddToggle(sShad, "strip_small_shad", "Strip Tiny Prop Shadows", "Kleinschatten entfernen", HylandBoostConfig.StripSmallPropShadows, "Disables shadow casting on tiny clutter.");
            AddSlider(sShad, "small_shad_rad", "Small Prop Cutoff (m)", "Kleinschatten-Radius (m)", HylandBoostConfig.SmallPropShadowRadius, 0.10, 1.50, 0.05, "Bounding radius cutoff for small clutter.");

            object sCull = Invoke(pShadCull, "AddSection", "culling", "Instancing, Volumetrics & Spatial Culling", "Instanzierung, Volumetrik & Culling");
            Invoke(sCull, "Layout", _layoutTwoCol);
            AddToggle(sCull, "gpu_instancing", "Force GPU Instancing", "GPU-Instanzierung", HylandBoostConfig.EnableGpuInstancingBoost, "One-time scene pass enabling instancing on safe URP shaders.");
            AddToggle(sCull, "safe_shaders", "Mod-Safe Shader Allowlist", "Mod-sichere Shader-Liste", HylandBoostConfig.StrictSafeShaderInstancing, "Prevents touching custom mod shaders.");
            AddToggle(sCull, "spherical_cull", "Spherical Layer Culling", "Sphaerisches Layer-Culling", HylandBoostConfig.EnableSphericalLayerCulling, "Better corner culling & less edge pop-in.");
            AddSlider(sCull, "far_clip", "Far Clip Plane (m, 0=Vanilla)", "Sichtweite (m, 0=Vanilla)", HylandBoostConfig.FarClipDistance, 0, 900, 25, "Maximum camera draw distance.");
            AddSlider(sCull, "layer_cull_scale", "Layer Cull Scale (Trash/NPC/Items)", "Layer-Culling-Skala", HylandBoostConfig.LayerCullScale, 0.35, 1.0, 0.05, "Scales Schedule I per-layer cull distances.");
            AddToggle(sCull, "disable_vlb", "Disable Volumetric Light Beams", "Volumetrische Strahlen aus", HylandBoostConfig.DisableVolumetricBeams, "Big GPU fillrate win in night scenes.");
            AddSlider(sCull, "vlb_dist", "Volumetric Beam Cull (m)", "Strahlen-Distanz (m)", HylandBoostConfig.VolumetricBeamCullDistance, 10, 120, 5, "Distance-culls VLB beams when enabled.");
            AddToggle(sCull, "disable_vlb_dust", "Disable Volumetric Dust", "Volumetrischen Staub aus", HylandBoostConfig.DisableVolumetricDust, "Removes transparent dust particle overdraw.");
            AddSlider(sCull, "avatar_cull", "NPC Avatar Cull Scale", "NPC-Avatar-Distanz", HylandBoostConfig.AvatarCullDistanceScale, 0.35, 1.0, 0.05, "Scales NPC avatar visibility range.");
            AddToggle(sCull, "cull_animators", "Cull Off-Screen Animators", "Unsichtbare Animatoren pausieren", HylandBoostConfig.CullOffscreenAnimators, "Stops animating off-screen NPCs.");
            AddSlider(sCull, "particle_cull", "Particle Cull Distance (m)", "Partikel-Distanz (m)", HylandBoostConfig.ParticleCullDistance, 15, 150, 5, "Hides distant particle renderers.");
            AddSlider(sCull, "canvas_cull", "World UI Cull Distance (m)", "Welt-UI-Distanz (m)", HylandBoostConfig.WorldCanvasCullDistance, 10, 80, 5, "Skips station, phone & mod canvases.");

            // PAGE 4: CPU, Hotkeys & Troubleshooting
            object pCpu = Invoke(_mmpMod, "AddPage", "cpu_debug", "CPU & Debug", "CPU & Diagnose");
            Invoke(pCpu, "Layout", _pageTabs);

            object sCpu = Invoke(pCpu, "AddSection", "cpu", "Memory, Streaming & Physics", "Speicher, Streaming & Physik");
            Invoke(sCpu, "Layout", _layoutTwoCol);
            AddToggle(sCpu, "inc_gc", "Incremental GC Smoothing", "Inkrementelle GC-Glaettung", HylandBoostConfig.OptimizeIncrementalGc, "Spreads GC work across frames to reduce hitches.");
            AddSlider(sCpu, "inc_gc_ms", "GC Slice Budget (ms)", "GC-Zeitbudget (ms)", HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5, 4.0, 0.5, "Target GC slice duration per frame.");
            AddIntChoice(sCpu, "upload_slice", "Async Upload Slice", "Upload-Zeitfenster", HylandBoostConfig.AsyncUploadTimeSliceMs,
                new[] { 2, 4, 6, 8 }, new[] { "2 ms", "4 ms", "6 ms", "8 ms" }, "Per-frame texture upload budget.");
            AddIntChoice(sCpu, "upload_buf", "Async Upload Buffer", "Upload-Puffer", HylandBoostConfig.AsyncUploadBufferMb,
                new[] { 4, 8, 16, 32 }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" }, "Auto-capped to 8 MB on <= 4GB VRAM GPUs.");

            object advSync = AddToggle(sCpu, "disable_autosync", "Disable Physics.autoSyncTransforms", "Physics.autoSyncTransforms aus", HylandBoostConfig.DisableAutoSyncTransforms,
                "Advanced: saves CPU, but may affect mods that teleport colliders.");
            Invoke(advSync, "Advanced");

            object advHz = AddFloatChoice(sCpu, "physics_hz", "Physics Tick Rate", "Physik-Tickrate", HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f }, new[] { "Vanilla (Mod-Safe)", "50 Hz", "40 Hz", "30 Hz" },
                "Advanced: lowering below 50 Hz may alter vehicle/skateboard feel.");
            Invoke(advHz, "Advanced");

            object sKeys = Invoke(pCpu, "AddSection", "hotkeys", "Hotkeys", "Tastenkuerzel");
            Invoke(sKeys, "Layout", _layoutTwoCol);
            AddKey(sKeys, "key_menu", "Overlay Menu Key", "Overlay-Taste", HylandBoostConfig.MenuHotkey, "Set to None to use ModManagerPlus exclusively.");
            AddKey(sKeys, "key_hud", "Performance HUD Key", "HUD-Taste", HylandBoostConfig.HudHotkey, "Toggles corner FPS HUD (Shift+Key toggles detailed view).");
            AddKey(sKeys, "key_preset", "Cycle Preset Key", "Profil-Wechsel-Taste", HylandBoostConfig.CyclePresetHotkey, "Quickly cycles through presets.");

            object sDbg = Invoke(pCpu, "AddSection", "troubleshooting", "Troubleshooting Debug Log (Opt-In)", "Fehlerbehebungs-Protokoll (Optional)");
            Invoke(sDbg, "Layout", _layoutList);
            Invoke(sDbg, "Note",
                "Off by default (zero background disk I/O). Enable only when collecting UserData/HylandBoost/debug.log for troubleshooting.",
                "Standardmaessig deaktiviert (kein Hintergrund-I/O). Nur fuer UserData/HylandBoost/debug.log zur Fehleranalyse aktivieren.");
            AddToggle(sDbg, "enable_debug_log", "Enable Troubleshooting Debug Log", "Fehlerbehebungs-Protokoll aktivieren", HylandBoostConfig.EnableDebugLog,
                "Writes hardware, URP, shader, and scene counts to UserData/HylandBoost/debug.log.");
            object btnDump = Invoke(sDbg, "Button", "dump_now", "Dump Troubleshooting Profile Now", "Profil-Snapshot jetzt erstellen", (Action)(() =>
            {
                DebugProfilerLogger.DumpFullProfile("MMP_BUTTON");
                UpdateStatus();
                Notify(_toneInfo, "Saved profile snapshot to UserData/HylandBoost/debug.log.", "Profil-Snapshot gespeichert.");
            }));
            Invoke(btnDump, "EnabledIf", (Func<bool>)(() => HylandBoostConfig.EnableDebugLog.Value));
        }

        // --- Reflection Helpers ---

        private static object AddToggle(object section, string id, string labelEn, string labelDe, MelonPreferences_Entry<bool> entry, string hint)
        {
            object el = Invoke(section, "Toggle", id, labelEn, labelDe,
                (Func<bool>)(() => entry.Value),
                (Action<bool>)(val =>
                {
                    if (entry.Value == val) return;
                    entry.Value = val;
                    if (entry != HylandBoostConfig.ModEnabled && entry != HylandBoostConfig.ShowPerformanceHud &&
                        entry != HylandBoostConfig.ShowDetailedHud && entry != HylandBoostConfig.EnableDebugLog)
                        HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostConfig.Save();
                    HylandBoostMod.ApplyAllOptimizations();
                }));
            Invoke(el, "Applies", _appliesLive);
            if (!string.IsNullOrEmpty(hint)) Invoke(el, "Hint", hint, hint);
            return el;
        }

        private static object AddSlider(object section, string id, string labelEn, string labelDe, MelonPreferences_Entry<float> entry, double min, double max, double step, string hint)
        {
            object el = Invoke(section, "Slider", id, labelEn, labelDe,
                (Func<double>)(() => entry.Value),
                (Action<double>)(val =>
                {
                    float f = (float)val;
                    if (Mathf.Abs(entry.Value - f) < 0.001f) return;
                    entry.Value = f;
                    HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostConfig.Save();
                    HylandBoostMod.ApplyAllOptimizations();
                }),
                min, max, step);
            Invoke(el, "Applies", _appliesLive);
            if (!string.IsNullOrEmpty(hint)) Invoke(el, "Hint", hint, hint);
            return el;
        }

        private static object AddChoice(object section, string id, string labelEn, string labelDe, Func<int> get, Action<int> set, string[] optsEn, string[] optsDe, string hint)
        {
            object el = Invoke(section, "Choice", id, labelEn, labelDe, get, set, optsEn, optsDe);
            Invoke(el, "Applies", _appliesLive);
            if (!string.IsNullOrEmpty(hint)) Invoke(el, "Hint", hint, hint);
            return el;
        }

        private static object AddIntChoice(object section, string id, string labelEn, string labelDe, MelonPreferences_Entry<int> entry, int[] values, string[] labels, string hint)
        {
            return AddChoice(section, id, labelEn, labelDe,
                () =>
                {
                    int idx = Array.IndexOf(values, entry.Value);
                    return idx >= 0 ? idx : 0;
                },
                idx =>
                {
                    if (idx < 0 || idx >= values.Length) return;
                    if (entry.Value == values[idx]) return;
                    entry.Value = values[idx];
                    if (entry != HylandBoostConfig.VSyncMode && entry != HylandBoostConfig.TargetFps)
                        HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostConfig.Save();
                    HylandBoostMod.ApplyAllOptimizations();
                },
                labels, labels, hint);
        }

        private static object AddFloatChoice(object section, string id, string labelEn, string labelDe, MelonPreferences_Entry<float> entry, float[] values, string[] labels, string hint)
        {
            return AddChoice(section, id, labelEn, labelDe,
                () =>
                {
                    for (int i = 0; i < values.Length; i++)
                        if (Mathf.Abs(values[i] - entry.Value) < 0.5f) return i;
                    return 0;
                },
                idx =>
                {
                    if (idx < 0 || idx >= values.Length) return;
                    if (Mathf.Abs(entry.Value - values[idx]) < 0.01f) return;
                    entry.Value = values[idx];
                    HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostConfig.Save();
                    HylandBoostMod.ApplyAllOptimizations();
                },
                labels, labels, hint);
        }

        private static object AddKey(object section, string id, string labelEn, string labelDe, MelonPreferences_Entry<string> entry, string hint)
        {
            object el = Invoke(section, "Key", id, labelEn, labelDe,
                (Func<string>)(() => entry.Value),
                (Action<string>)(val =>
                {
                    string clean = string.IsNullOrWhiteSpace(val) ? "None" : val.Trim();
                    if (string.Equals(entry.Value, clean, StringComparison.OrdinalIgnoreCase)) return;
                    entry.Value = clean;
                    HylandBoostConfig.Save();
                }));
            Invoke(el, "Applies", _appliesLive);
            if (!string.IsNullOrEmpty(hint)) Invoke(el, "Hint", hint, hint);
            return el;
        }

        private static void AddInfo(object section, string id, string labelEn, string labelDe, Func<string> getter)
        {
            Invoke(section, "Info", id, labelEn, labelDe, getter);
        }

        private static void ReportFeature(object feature, object health, string en, string de)
        {
            if (feature == null) return;
            Invoke(feature, "Report", health, en, de);
        }

        private static void Notify(object tone, string en, string de)
        {
            if (_mmpMod == null) return;
            Invoke(_mmpMod, "Notify", tone, en, de);
        }

        private static string GetChangelogText() =>
            "v1.0.0 (GPL-3.0)\n" +
            "- Cross-vendor GPU optimization (NVIDIA, AMD & Intel) with URP SRP Batcher & FSR 1.0.\n" +
            "- One-time GPU instancing & small-prop shadow stripping (zero rescan stutters).\n" +
            "- Schedule I-native light, shadow, VLB, avatar, animator, particle & canvas culling.\n" +
            "- Depth of Field disabled by default; zero unnecessary telemetry; opt-in troubleshooting log.\n" +
            "- Native ModManagerPlus pages, live health status, presets & quick actions.";

        private static object ParseEnum(Type enumType, string name, int fallback)
        {
            if (enumType == null) return fallback;
            try { return Enum.Parse(enumType, name, true); }
            catch { return Enum.ToObject(enumType, fallback); }
        }

        private static void SetProp(object target, string propName, object value)
        {
            target?.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance)?.SetValue(target, value);
        }

        private static object Invoke(object target, string methodName, params object[] args)
        {
            if (target == null) return null;
            var methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name == methodName && m.GetParameters().Length == args.Length)
                .ToArray();

            MethodInfo chosen = methods.Length == 1 ? methods[0] : methods.FirstOrDefault(m =>
            {
                var ps = m.GetParameters();
                for (int i = 0; i < ps.Length; i++)
                {
                    if (args[i] == null) continue;
                    if (!ps[i].ParameterType.IsInstanceOfType(args[i])) return false;
                }
                return true;
            });

            return chosen?.Invoke(target, args);
        }
    }
}
