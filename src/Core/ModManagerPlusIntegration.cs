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
    // Contributors: Expose new HylandBoostConfig settings in RegisterPages() so they appear live in ModManagerPlus.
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

                object info = Activator.CreateInstance(tInfo, "hyland_boost", "Hyland Boost");
                SetProp(info, "DisplayNameDe", "Hyland Boost");
                SetProp(info, "DescriptionEn",
                    "Performance & FPS booster for Schedule I by J1gno. Makes the game run smoother on NVIDIA, AMD, and Intel PCs without ruining visuals or touching your save files. Safe to remove anytime.");
                SetProp(info, "DescriptionDe",
                    "Leistungs- & FPS-Booster fuer Schedule I von J1gno. Laesst das Spiel auf NVIDIA-, AMD- und Intel-PCs fluessiger laufen, ohne die Optik zu zerstoeren oder Spielstaende zu veraendern. Jederzeit sicher entfernbar.");
                SetProp(info, "AccentColor", "#4ade80");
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
                MelonLogger.Msg("Registered native Hyland Boost pages & health checks with ModManagerPlus.");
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

            object resetDefAct = Invoke(_mmpMod, "AddAction", "reset_defaults", "Reset to Mod Defaults", "Mod-Standard wiederherstellen", (Action)(() =>
            {
                HylandBoostConfig.ResetToDefaults();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, "Reset all Hyland Boost settings to Balanced defaults.", "Alle Hyland Boost-Einstellungen auf Standard (Balanced) zurueckgesetzt.");
            }));
            Invoke(resetDefAct, "Confirm",
                "Reset all Hyland Boost settings and hotkeys back to default (Balanced)?",
                "Alle Hyland Boost-Einstellungen und Tastenkuerzel auf Standard (Balanced) zuruecksetzen?");

            object vanillaAct = Invoke(_mmpMod, "AddAction", "restore_vanilla", "Revert to Vanilla", "Auf Vanilla zuruecksetzen", (Action)(() =>
            {
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneWarn, "Reverted to pure Vanilla graphics settings.", "Auf Vanilla-Grafikeinstellungen zurueckgesetzt.");
            }));
            Invoke(vanillaAct, "Confirm",
                "Pause Hyland Boost and revert all graphics settings back to pure Vanilla?",
                "Hyland Boost pausieren und alle Grafikeinstellungen auf Vanilla zuruecksetzen?");
        }

        private static void RegisterPages()
        {
            object pOverview = Invoke(_mmpMod, "AddPage", "overview", "Overview", "Uebersicht");
            Invoke(pOverview, "Layout", _pageTabs);

            object sPreset = Invoke(pOverview, "AddSection", "presets", "Active Preset & Master Controls", "Aktives Profil & Steuerung");
            Invoke(sPreset, "Layout", _layoutTwoCol);
            object presetDrop = AddChoice(sPreset, "active_preset", "Active Preset", "Aktives Profil",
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
                        Notify(_toneOk, $"Switched preset to {PresetLabels[idx]}.", $"Profil geaendert: {PresetLabels[idx]}.");
                    }
                },
                PresetLabels, PresetLabels,
                "Switch between Vanilla, Quality+, Balanced, Max FPS, and Potato (Clean) live without restarting.");
            Invoke(presetDrop, "Wide");

            AddToggle(sPreset, "mod_enabled", "Enable Hyland Boost", "Hyland Boost aktivieren", HylandBoostConfig.ModEnabled,
                "Master switch: turns all optimizations on or off. Turning OFF restores original Vanilla settings immediately. (Safe)");
            AddToggle(sPreset, "show_hud", "Show Performance HUD", "Leistungs-HUD anzeigen", HylandBoostConfig.ShowPerformanceHud,
                "Shows a small FPS & frame-time counter in the corner. Keeping OFF uses zero HUD overhead. (Safe • No FPS gain)");
            AddToggle(sPreset, "detailed_hud", "Detailed HUD", "Detailliertes HUD", HylandBoostConfig.ShowDetailedHud,
                "Adds GPU name, memory, and active culling counts to the corner HUD. (Safe • No FPS gain)");

            object btnResetDef = Invoke(sPreset, "Button", "btn_reset_defaults", "Reset to Mod Defaults (Balanced)", "Auf Standard (Balanced) zuruecksetzen", (Action)(() =>
            {
                HylandBoostConfig.ResetToDefaults();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, "Reset to Hyland Boost defaults (Balanced) and saved.", "Auf Standard (Balanced) zurueckgesetzt und gespeichert.");
            }));
            Invoke(btnResetDef, "Hint",
                "Resets every Hyland Boost option and hotkey back to recommended Balanced defaults and auto-saves. (Safe)",
                "Setzt alle Hyland Boost-Optionen auf Standard (Balanced) zurueck und speichert automatisch.");

            object btnVanilla = Invoke(sPreset, "Button", "btn_revert_vanilla", "Revert to Vanilla", "Auf Vanilla zuruecksetzen", (Action)(() =>
            {
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneWarn, "Reverted to pure Vanilla graphics and saved.", "Auf Vanilla zurueckgesetzt und gespeichert.");
            }));
            Invoke(btnVanilla, "Hint",
                "Disables all Hyland Boost changes and restores your original unmodified game graphics immediately. (Safe)",
                "Deaktiviert Hyland Boost und stellt sofort die urspruenglichen Vanilla-Einstellungen wieder her.");

            object sStatus = Invoke(pOverview, "AddSection", "status", "Live Status", "Live-Status");
            Invoke(sStatus, "Layout", _layoutTiles);
            AddInfo(sStatus, "gpu_info", "GPU", "GPU", () => $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            AddInfo(sStatus, "fps_info", "FPS / 1% Low", "FPS / 1% Low", () =>
                PerformanceMonitor.AverageFps > 0.1f
                    ? $"{PerformanceMonitor.AverageFps:0} FPS / {PerformanceMonitor.OnePercentLowFps:0} (1% low)"
                    : "Open HUD to measure");
            AddInfo(sStatus, "renderer_info", "Pipeline", "Pipeline", () => UrpRendererOptimizer.ActiveRendererSummary);
            AddInfo(sStatus, "save_safety", "Save Safety", "Spielstand-Sicherheit", () => "Zero save writes (safe to remove mid-save)");

            object sUpscale = Invoke(pOverview, "AddSection", "upscaling", "Spatial Upscaling (FSR 1.0 - NVIDIA, AMD & Intel) & Display", "Skalierung (FSR 1.0) & Anzeige");
            Invoke(sUpscale, "Layout", _layoutTwoCol);
            AddSlider(sUpscale, "render_scale", "Render Scale", "Render-Skalierung", HylandBoostConfig.RenderScale, 0.50, 1.00, 0.05,
                "Renders 3D graphics at a lower resolution then upscales cleanly. 80-90% gives a BIG GPU FPS boost. (Safe • High FPS gain)");
            AddToggle(sUpscale, "use_fsr", "Use FSR 1.0 Upscaling", "FSR 1.0 verwenden", HylandBoostConfig.UseFsrUpscaling,
                "Uses sharper FSR 1.0 upscaling when Render Scale < 100%. Works on NVIDIA, AMD & Intel GPUs. (Safe • Recommended ON)");
            AddSlider(sUpscale, "fsr_sharpness", "FSR Sharpness", "FSR-Schaerfe", HylandBoostConfig.FsrSharpness, 0.0, 1.0, 0.05,
                "Controls edge crispness when FSR 1.0 is active. 75-85% looks cleanest without haloing. (Safe • Visual only)");
            AddIntChoice(sUpscale, "vsync_mode", "VSync Mode", "VSync-Modus", HylandBoostConfig.VSyncMode,
                new[] { -1, 0, 1 }, new[] { "Game / Driver Default", "Off", "On" },
                "Syncs FPS to monitor refresh rate to prevent tearing. Keep Default for G-Sync/RTSS; Off lowers input lag. (Safe)");
            AddIntChoice(sUpscale, "target_fps", "FPS Limit", "FPS-Limit", HylandBoostConfig.TargetFps,
                new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { "Game / RTSS Default", "Unlimited", "60", "90", "120", "144", "165", "240" },
                "Caps maximum FPS to steady temps & frame pacing. Default lets game settings or RTSS stay in control. (Safe)");

            object pQuality = Invoke(_mmpMod, "AddPage", "quality", "Quality & Post-FX", "Qualitaet & Effekte");
            Invoke(pQuality, "Layout", _pageTabs);

            object sUrp = Invoke(pQuality, "AddSection", "urp", "URP Pipeline & Geometry", "URP-Pipeline & Geometrie");
            Invoke(sUrp, "Layout", _layoutTwoCol);
            AddToggle(sUrp, "srp_batcher", "Force URP SRP Batcher", "URP SRP-Batcher erzwingen", HylandBoostConfig.ForceSrpBatcher,
                "Groups similar materials so your CPU sends work to your GPU faster. Always keep ON. (Safe • High FPS gain)");
            AddToggle(sUrp, "dyn_batching", "Dynamic Batching", "Dynamisches Batching", HylandBoostConfig.EnableDynamicBatching,
                "Combines small moving meshes into fewer draw calls to lower CPU work. (Safe • Small-Med FPS gain)");
            AddIntChoice(sUrp, "msaa", "MSAA Samples", "MSAA", HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 }, new[] { "Off", "2x", "4x" },
                "Hardware edge smoothing — very heavy on GPU. Keep Off and use FXAA/SMAA/TAA below for higher FPS. (Safe • High FPS gain when Off)");
            AddIntChoice(sUrp, "camera_aa", "Camera Anti-Aliasing", "Kamera-Kantenglaettung", HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2, 3 }, new[] { "Game Default", "Off", "FXAA", "SMAA", "TAA" },
                "Smooths jagged edges. FXAA is fastest; SMAA is sharper; TAA reduces shimmering; Off gives max FPS. (Safe • Small-Med FPS gain)");
            AddToggle(sUrp, "hdr", "HDR Rendering", "HDR-Rendering", HylandBoostConfig.AllowHdr,
                "Keeps rich stylized lighting & bright highlights. Keep ON — turning OFF can make colors look flat. (Safe • Small FPS gain if Off)");
            AddSlider(sUrp, "lod_bias", "LOD Bias", "LOD-Faktor", HylandBoostConfig.LodBias, 0.35, 1.50, 0.05,
                "Switches distant buildings & props to simpler 3D models sooner. 0.65-0.85 boosts FPS with minor pop-in. (Safe • Med FPS gain)");
            AddIntChoice(sUrp, "max_lod", "Maximum LOD Level", "Maximaler LOD", HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 }, new[] { "0 (Full)", "1 (Skip LOD0)", "2 (Low)" },
                "Skips highest-detail 3D models even up close. Keep 0 unless on a very weak GPU (1+ looks blocky). (Safe • Med FPS gain)");
            AddIntChoice(sUrp, "tex_mip", "Texture Resolution", "Texturaufloesung", HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 }, new[] { "Full", "Half", "Quarter" },
                "Shrinks world textures to save GPU VRAM. Keep Full unless GPU has <=3GB VRAM (Half looks blurry). (Safe • VRAM saver)");
            AddToggle(sUrp, "mip_stream", "Texture Mipmap Streaming", "Mipmap-Streaming", HylandBoostConfig.EnableMipmapStreaming,
                "Loads high-res textures only for nearby objects, saving VRAM and reducing hitching. (Safe • Stutter & VRAM fix)");
            AddIntChoice(sUrp, "skin_weights", "NPC Skin Bone Weights", "NPC-Knochengewichte", HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 }, new[] { "1 Bone", "2 Bones (Recommended)", "4 Bones" },
                "Controls NPC animation quality. 2 Bones cuts ~40% animation cost with clean joints; 1 Bone can pinch elbows. (Safe • Med FPS gain)");
            AddIntChoice(sUrp, "aniso", "Anisotropic Filtering", "Anisotrope Filterung", HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 }, new[] { "Off", "Per Texture", "Force On" },
                "Keeps roads and ground sharp at an angle. Per Texture costs almost zero FPS. (Safe • Keep Per Texture)");

            object sPost = Invoke(pQuality, "AddSection", "postfx", "Post-Processing & Renderer Features", "Post-Processing & Effekte");
            Invoke(sPost, "Layout", _layoutTwoCol);
            AddToggle(sPost, "respect_mod_fx", "Preserve Gameplay & Mod Post-FX", "Spiel- & Mod-Effekte schuetzen", HylandBoostConfig.RespectGameplayAndModPostFx,
                "Keeps active drug effects and mods like Blue Sky Mod working even when Bloom/CA are turned off. (Safe • Recommended ON)");
            AddToggle(sPost, "dof", "Depth of Field", "Tiefenschaerfe (DoF)", HylandBoostConfig.EnableDepthOfField,
                "Blurs distant backgrounds. OFF by default for sharper vision and free extra FPS. (Safe • Small-Med FPS gain when Off)");
            AddToggle(sPost, "ssao", "SSAO (Heavy GPU)", "SSAO (GPU-intensiv)", HylandBoostConfig.EnableSsao,
                "Adds dark contact shadows in corners. Very heavy on GPU — turning OFF gives a BIG FPS jump! (Safe • High FPS gain when Off)");
            AddToggle(sPost, "beautify", "Beautify Full-Screen Filter", "Beautify-Filter", HylandBoostConfig.EnableBeautify,
                "Full-screen color-sharpening filter. Turning OFF saves 2-4ms on mid/low GPUs & laptops. (Safe • High FPS gain when Off)");
            AddToggle(sPost, "godrays", "God Rays", "Lichtstrahlen", HylandBoostConfig.EnableGodRays,
                "Glowing sunbeams through the sky. Turning OFF gives a nice outdoor GPU boost. (Safe • Med FPS gain when Off)");
            AddToggle(sPost, "bloom", "Bloom", "Bloom", HylandBoostConfig.EnableBloom,
                "Soft glow around bright lights and signs. Low-medium GPU cost. (Safe • Small FPS gain when Off)");
            AddToggle(sPost, "ca", "Chromatic Aberration", "Chromatische Aberration", HylandBoostConfig.EnableChromaticAberration,
                "Color fringing near screen edges. Turning OFF looks cleaner with a tiny FPS win. (Safe • Tiny FPS gain)");
            AddToggle(sPost, "vignette", "Vignette", "Vignette", HylandBoostConfig.EnableVignette,
                "Subtle darkening at screen corners. Very cheap — personal preference. (Safe • Tiny FPS gain)");

            object pShadCull = Invoke(_mmpMod, "AddPage", "shadows_culling", "Shadows & Culling", "Schatten & Culling");
            Invoke(pShadCull, "Layout", _pageTabs);

            object sShad = Invoke(pShadCull, "AddSection", "shadows", "Shadows & Lighting", "Schatten & Beleuchtung");
            Invoke(sShad, "Layout", _layoutTwoCol);
            AddToggle(sShad, "main_shadows", "Main Sun Shadows", "Hauptschatten", HylandBoostConfig.EnableMainShadows,
                "Outdoor sunlight shadows. Turning OFF gives huge FPS but makes the world look flat. (Safe • Very High FPS gain if Off)");
            AddIntChoice(sShad, "main_shad_res", "Sun Shadow Resolution", "Schattenaufloesung", HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" },
                "Sharpness of sun shadows. 1024 is the sweet spot; 512 is great for low-end GPUs. (Safe • High FPS gain)");
            AddSlider(sShad, "shad_dist", "Shadow Distance (m)", "Schattendistanz (m)", HylandBoostConfig.ShadowDistance, 15, 150, 5,
                "How far away sun shadows appear. Lowering to 40-65m cuts heavy GPU & CPU work. (Safe • High FPS gain)");
            AddIntChoice(sShad, "shad_cascades", "Shadow Cascades", "Schattenkaskaden", HylandBoostConfig.ShadowCascades,
                new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" },
                "Shadow quality zones. 2 cuts shadow work in half vs 4; 1 is fastest. (Safe • High FPS gain)");
            AddIntChoice(sShad, "soft_shad", "Soft Shadow Quality", "Weiche Schatten", HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { "Off (Hard)", "Low", "Medium", "High" },
                "Smooths jagged shadow edges. Low looks clean and runs fast; Off gives max FPS. (Safe • Med FPS gain)");
            AddToggle(sShad, "add_light_shad", "Local Light Shadows", "Lokale Lichtschatten", HylandBoostConfig.EnableAdditionalLightShadows,
                "Lets street lamps & indoor lights cast shadows. Turning OFF boosts night & indoor FPS. (Safe • High FPS gain when Off)");
            AddIntChoice(sShad, "max_add_lights", "Max Local Lights / Object", "Max. Lichter / Objekt", HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 3, 4, 6, 8 }, new[] { "0", "1", "2", "3", "4", "6", "8" },
                "Limits how many lamps shade one surface at once. 2-4 saves heavy GPU load at night. (Safe • Med-High FPS gain)");
            AddSlider(sShad, "opt_light_scale", "World Light Distance Scale", "Lichtdistanz-Skala", HylandBoostConfig.OptimizedLightDistanceScale, 0.25, 1.0, 0.05,
                "Turns off distant street & building lights sooner. Big night-time FPS boost at 50-75%. (Safe • High FPS gain)");
            AddToggle(sShad, "strip_small_shad", "Strip Tiny Prop Shadows", "Kleinschatten entfernen", HylandBoostConfig.StripSmallPropShadows,
                "Stops tiny bottles, trash, and clutter from casting expensive shadows. Nearly invisible visually! (Safe • Med-High FPS gain)");
            AddSlider(sShad, "small_shad_rad", "Small Prop Cutoff (m)", "Kleinschatten-Radius (m)", HylandBoostConfig.SmallPropShadowRadius, 0.10, 1.50, 0.05,
                "Props smaller than this radius skip shadows. 0.35-0.50m hides clutter without touching furniture. (Safe)");

            object sCull = Invoke(pShadCull, "AddSection", "culling", "Instancing, Volumetrics & Spatial Culling", "Instanzierung, Volumetrik & Culling");
            Invoke(sCull, "Layout", _layoutTwoCol);
            AddToggle(sCull, "gpu_instancing", "Force GPU Instancing", "GPU-Instanzierung", HylandBoostConfig.EnableGpuInstancingBoost,
                "Groups identical buildings & props once per scene load for faster drawing. Keep ON! (Safe • High FPS gain)");
            AddToggle(sCull, "safe_shaders", "Mod-Safe Shader Allowlist", "Mod-sichere Shader-Liste", HylandBoostConfig.StrictSafeShaderInstancing,
                "Only touches verified Unity/Schedule I shaders so custom modded assets never glitch. Keep ON! (Safe • Mod-safe)");
            AddToggle(sCull, "spherical_cull", "Spherical Layer Culling", "Sphaerisches Layer-Culling", HylandBoostConfig.EnableSphericalLayerCulling,
                "Hides distant objects smoothly by true distance instead of screen edge, preventing pop-in. (Safe • Small FPS gain)");
            AddSlider(sCull, "far_clip", "Far Clip Plane (m, 0=Vanilla)", "Sichtweite (m, 0=Vanilla)", HylandBoostConfig.FarClipDistance, 0, 900, 25,
                "Max distance before far terrain stops drawing. 300-450m works great for Hyland Point. (Safe • Med FPS gain)");
            AddSlider(sCull, "layer_cull_scale", "Layer Cull Scale (Trash/NPC/Items)", "Layer-Culling-Skala", HylandBoostConfig.LayerCullScale, 0.35, 1.0, 0.05,
                "Hides far-away trash, stored items, glass & NPCs sooner. 65-80% boosts busy town FPS. (Safe • Med-High FPS gain)");
            AddToggle(sCull, "disable_vlb", "Disable Volumetric Light Beams", "Volumetrische Strahlen aus", HylandBoostConfig.DisableVolumetricBeams,
                "Removes glowing fog cones from lamps & headlights. Big night FPS boost on mid/low GPUs! (Safe • High GPU gain)");
            AddSlider(sCull, "vlb_dist", "Volumetric Beam Cull (m)", "Strahlen-Distanz (m)", HylandBoostConfig.VolumetricBeamCullDistance, 10, 120, 5,
                "Hides glowing light cones beyond this distance when beams are on. 30-45m is fast & clean. (Safe • Med FPS gain)");
            AddToggle(sCull, "disable_vlb_dust", "Disable Volumetric Dust", "Volumetrischen Staub aus", HylandBoostConfig.DisableVolumetricDust,
                "Removes tiny floating dust particles inside light beams that waste GPU power. Barely noticeable! (Safe • Med FPS gain)");
            AddSlider(sCull, "avatar_cull", "NPC Avatar Cull Scale", "NPC-Avatar-Distanz", HylandBoostConfig.AvatarCullDistanceScale, 0.35, 1.0, 0.05,
                "Hides distant NPC body models sooner (NPC AI still works normally!). 70-85% saves CPU/GPU. (Safe • Med FPS gain)");
            AddToggle(sCull, "cull_animators", "Cull Off-Screen Animators", "Unsichtbare Animatoren pausieren", HylandBoostConfig.CullOffscreenAnimators,
                "Stops animating NPCs behind you or off-screen. Free CPU win! (Safe • Med CPU gain)");
            AddSlider(sCull, "particle_cull", "Particle Cull Distance (m)", "Partikel-Distanz (m)", HylandBoostConfig.ParticleCullDistance, 15, 150, 5,
                "Hides smoke, sparks & distant effects beyond this distance (never hides your own effects). (Safe • Small-Med FPS gain)");
            AddSlider(sCull, "canvas_cull", "World UI Cull Distance (m)", "Welt-UI-Distanz (m)", HylandBoostConfig.WorldCanvasCullDistance, 10, 80, 5,
                "Hides far-away floating labels (automatically protects shops, stations, phones & mod UIs). (Safe • Small FPS gain)");

            object pCpu = Invoke(_mmpMod, "AddPage", "cpu_debug", "CPU & Debug", "CPU & Diagnose");
            Invoke(pCpu, "Layout", _pageTabs);

            object sCpu = Invoke(pCpu, "AddSection", "cpu", "Memory, Streaming & Physics", "Speicher, Streaming & Physik");
            Invoke(sCpu, "Layout", _layoutTwoCol);
            AddToggle(sCpu, "inc_gc", "Incremental GC Smoothing", "Inkrementelle GC-Glaettung", HylandBoostConfig.OptimizeIncrementalGc,
                "Spreads memory cleanup into tiny slices to reduce sudden 20-40ms freeze spikes. (Safe • Cuts stutters)");
            AddSlider(sCpu, "inc_gc_ms", "GC Slice Budget (ms)", "GC-Zeitbudget (ms)", HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5, 4.0, 0.5,
                "Max time per frame spent cleaning memory. 1.0-1.5ms keeps gameplay smooth. (Safe • Stutter fix)");
            AddIntChoice(sCpu, "upload_slice", "Async Upload Slice", "Upload-Zeitfenster", HylandBoostConfig.AsyncUploadTimeSliceMs,
                new[] { 2, 4, 6, 8 }, new[] { "2 ms", "4 ms", "6 ms", "8 ms" },
                "Time per frame spent loading new textures to GPU. 2-4ms reduces area-loading stutters. (Safe • Stutter fix)");
            AddIntChoice(sCpu, "upload_buf", "Async Upload Buffer", "Upload-Puffer", HylandBoostConfig.AsyncUploadBufferMb,
                new[] { 4, 8, 16, 32 }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" },
                "Buffer size for texture loading (auto-capped to 8MB on <=4GB GPUs). 16MB is ideal for 6GB+ GPUs. (Safe)");

            object advSync = AddToggle(sCpu, "disable_autosync", "Disable Physics.autoSyncTransforms", "Physics.autoSyncTransforms aus", HylandBoostConfig.DisableAutoSyncTransforms,
                "CAUTION (Advanced): Saves a little CPU, but keep OFF if using mods that teleport items, doors, or NPCs.");
            Invoke(advSync, "Advanced");

            object advHz = AddFloatChoice(sCpu, "physics_hz", "Physics Tick Rate", "Physik-Tickrate", HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f }, new[] { "Vanilla (Mod-Safe)", "50 Hz", "40 Hz", "30 Hz" },
                "CAUTION (Advanced): Lowers physics updates/sec for CPU savings. Keep Vanilla (50Hz) — lower values can change car/skateboard feel.");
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
