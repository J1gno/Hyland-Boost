using System;
using System.Linq;
using System.Reflection;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Localization;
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

        private static Type _tMmp;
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
        private static object _healthUnknown;
        private static object _layoutList;
        private static object _layoutTwoCol;
        private static object _layoutTiles;
        private static object _pageTabs;

        private static bool _localeSubscribed;
        private static bool _mmpLangSubscribed;
        private static Action<string> _mmpLangHandler;
        private static bool _isRefreshing;
        private static bool _refreshPending;

        private static readonly string[] PresetOptions = { "Custom", "Vanilla", "QualityPlus", "Balanced", "MaxFps", "Potato" };

        private static string EffectiveLang()
        {
            // When user left Hyland Boost on Auto, honor ModManagerPlus's active language if it's a supported 0.4.8 locale,
            // otherwise follow HylandLocalization.CurrentCode (live Schedule I 0.4.8 language or explicit override).
            if (!HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value))
                return HylandLocalization.CurrentCode;

            try
            {
                if (_tMmp != null)
                {
                    var langProp = _tMmp.GetProperty("Language", BindingFlags.Public | BindingFlags.Static);
                    if (langProp?.GetValue(null) is string mmpLang && !string.IsNullOrWhiteSpace(mmpLang))
                        return HylandLocalization.NormalizeCode(mmpLang);
                }
            }
            catch { }

            return HylandLocalization.CurrentCode;
        }

        // ModManagerPlus's API takes (en, de) and renders 'de' when MMP is in German, otherwise 'en'.
        // Passing the active localized string as 'en' (and German when appropriate as 'de') ensures all 8 Schedule I 0.4.8 languages display natively.
        private static string L1(string key) => HylandLocalization.TIn(EffectiveLang(), key);
        private static string L2(string key) =>
            HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value)
                ? HylandLocalization.TIn("de", key)
                : HylandLocalization.TIn(HylandLocalization.CurrentCode, key);

        private static string F1(string key, params object[] args) => HylandLocalization.FIn(EffectiveLang(), key, args);
        private static string F2(string key, params object[] args) =>
            HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value)
                ? HylandLocalization.FIn("de", key, args)
                : HylandLocalization.FIn(HylandLocalization.CurrentCode, key, args);

        private static string[] L1Array(params string[] keys) => keys.Select(L1).ToArray();
        private static string[] L2Array(params string[] keys) => keys.Select(L2).ToArray();

        public static void TryRegister()
        {
            if (IsRegistered) return;

            try
            {
                _coreAsm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "ModManagerPlusCore", StringComparison.OrdinalIgnoreCase));

                if (_coreAsm == null)
                    return;

                _tMmp = _coreAsm.GetType("ModManagerPlus.Api.Mmp");
                var tInfo = _coreAsm.GetType("ModManagerPlus.Api.MmpModInfo");
                _tApplies = _coreAsm.GetType("ModManagerPlus.Api.MmpApplies");
                _tTone = _coreAsm.GetType("ModManagerPlus.Api.MmpTone");
                _tHealth = _coreAsm.GetType("ModManagerPlus.Api.MmpHealth");
                _tLayout = _coreAsm.GetType("ModManagerPlus.Api.MmpLayout");
                _tPageLayout = _coreAsm.GetType("ModManagerPlus.Api.MmpPageLayout");

                if (_tMmp == null || tInfo == null)
                    return;

                _appliesLive = ParseEnum(_tApplies, "Live", 1);
                _toneInfo = ParseEnum(_tTone, "Info", 0);
                _toneOk = ParseEnum(_tTone, "Ok", 1);
                _toneWarn = ParseEnum(_tTone, "Warn", 2);
                _healthOk = ParseEnum(_tHealth, "Ok", 1);
                _healthDegraded = ParseEnum(_tHealth, "Degraded", 2);
                _healthUnknown = ParseEnum(_tHealth, "Unknown", 0);
                _layoutList = ParseEnum(_tLayout, "List", 0);
                _layoutTwoCol = ParseEnum(_tLayout, "TwoColumns", 1);
                _layoutTiles = ParseEnum(_tLayout, "Tiles", 3);
                _pageTabs = ParseEnum(_tPageLayout, "Tabs", 1);

                // The id needs a dot and must never change: ModManagerPlus stores player data under it.
                object info = Activator.CreateInstance(tInfo, "j1gno.hylandboost", "Hyland Boost");
                SetProp(info, "DisplayNameDe", "Hyland Boost");
                SetProp(info, "DescriptionEn", L1("mmp.description"));
                SetProp(info, "DescriptionDe", L2("mmp.description"));
                SetProp(info, "AccentColor", "#4ade80");
                SetProp(info, "Family", L1("mmp.family"));
                SetProp(info, "PreferenceCategories", new[]
                {
                    "HylandBoost_General",
                    "HylandBoost_Renderer",
                    "HylandBoost_Shadows",
                    "HylandBoost_Culling",
                    "HylandBoost_CPU"
                });
                SetProp(info, "Changelog", (Func<string>)GetChangelogText);

                var registerMethod = _tMmp.GetMethod("Register", BindingFlags.Public | BindingFlags.Static);
                _mmpMod = registerMethod?.Invoke(null, new[] { info });
                if (_mmpMod == null)
                {
                    MelonLogger.Warning("ModManagerPlus refused the Hyland Boost page; its settings are still listed as plain preferences.");
                    return;
                }

                Invoke(_mmpMod, "SetVersionInfo", HylandBoostMod.Version);

                RegisterFeatures();
                RegisterActions();
                RegisterPages();

                IsRegistered = true;
                SubscribeLanguageEvents();
                UpdateStatus();
                if (!_isRefreshing)
                    MelonLogger.Msg("Registered native Hyland Boost pages & health checks with ModManagerPlus.");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"ModManagerPlus native integration skipped: {ex.Message}");
                _mmpMod = null;
                IsRegistered = false;
            }
        }

        private static void SubscribeLanguageEvents()
        {
            if (!_localeSubscribed)
            {
                _localeSubscribed = true;
                HylandLocalization.OnLanguageChanged += OnAnyLanguageChanged;
            }

            if (!_mmpLangSubscribed && _tMmp != null)
            {
                try
                {
                    var evt = _tMmp.GetEvent("LanguageChanged", BindingFlags.Public | BindingFlags.Static);
                    if (evt != null)
                    {
                        _mmpLangHandler ??= OnAnyLanguageChanged;
                        evt.AddEventHandler(null, _mmpLangHandler);
                        _mmpLangSubscribed = true;
                    }
                }
                catch { }
            }
        }

        // The page is registered before the game and ModManagerPlus know their language.
        public static void RefreshTexts() => OnAnyLanguageChanged(null);

        private static void OnAnyLanguageChanged(string _)
        {
            if (IsRegistered && !_isRefreshing) _refreshPending = true;
        }

        // Rebuilding waits a frame: the language can change from inside a setter of the page being replaced.
        public static void Tick()
        {
            if (!_refreshPending) return;
            _refreshPending = false;
            if (!IsRegistered) return;
            try
            {
                _isRefreshing = true;
                UnregisterInternal(detachEvents: false);
                TryRegister();
            }
            catch { }
            finally
            {
                _isRefreshing = false;
            }
        }

        public static void Unregister()
        {
            UnregisterInternal(detachEvents: true);
        }

        private static void UnregisterInternal(bool detachEvents)
        {
            if (detachEvents)
            {
                if (_localeSubscribed)
                {
                    HylandLocalization.OnLanguageChanged -= OnAnyLanguageChanged;
                    _localeSubscribed = false;
                }

                if (_mmpLangSubscribed && _tMmp != null && _mmpLangHandler != null)
                {
                    try
                    {
                        var evt = _tMmp.GetEvent("LanguageChanged", BindingFlags.Public | BindingFlags.Static);
                        evt?.RemoveEventHandler(null, _mmpLangHandler);
                    }
                    catch { }
                    _mmpLangSubscribed = false;
                }
            }

            if (!IsRegistered || _mmpMod == null) return;
            try
            {
                Invoke(_mmpMod, "Unregister");
            }
            catch { }
            _mmpMod = null;
            _featUrp = null;
            _featCulling = null;
            _featHarmony = null;
            _featDebug = null;
            IsRegistered = false;
        }

        public static void UpdateStatus()
        {
            if (!IsRegistered || _mmpMod == null) return;
            try
            {
                if (ModCompat.IsModActive)
                {
                    string presetId = HylandBoostConfig.ActivePreset.Value;
                    string preset1 = HylandLocalization.GetPresetName(presetId, EffectiveLang());
                    string preset2 = HylandLocalization.GetPresetName(presetId,
                        HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value) ? "de" : HylandLocalization.CurrentCode);

                    Invoke(_mmpMod, "SetStatus", _toneOk,
                        F1("mmp.status_active", preset1, ModCompat.GpuVendorName),
                        F2("mmp.status_active", preset2, ModCompat.GpuVendorName));

                    ReportFeature(_featUrp, _healthOk,
                        UrpRendererOptimizer.ActiveRendererSummary,
                        UrpRendererOptimizer.ActiveRendererSummary);

                    ReportFeature(_featCulling, _healthOk,
                        F1("mmp.feat_culling_val", BatchingAndInstancingOptimizer.InstancedMaterialsBoosted, BatchingAndInstancingOptimizer.SmallPropShadowsStripped, SmartCullingOptimizer.OptimizedLightsTuned),
                        F2("mmp.feat_culling_val", BatchingAndInstancingOptimizer.InstancedMaterialsBoosted, BatchingAndInstancingOptimizer.SmallPropShadowsStripped, SmartCullingOptimizer.OptimizedLightsTuned));
                }
                else
                {
                    Invoke(_mmpMod, "SetStatus", _toneWarn, L1("mmp.status_paused"), L2("mmp.status_paused"));
                    ReportFeature(_featUrp, _healthUnknown, L1("mmp.feat_urp_off"), L2("mmp.feat_urp_off"));
                    ReportFeature(_featCulling, _healthUnknown, L1("mmp.feat_culling_off"), L2("mmp.feat_culling_off"));
                }

                ReportFeature(_featHarmony,
                    CpuAndMemoryOptimizer.HarmonyPatched ? _healthOk : _healthDegraded,
                    CpuAndMemoryOptimizer.HarmonyPatched ? L1("mmp.feat_harmony_on") : L1("mmp.feat_harmony_off"),
                    CpuAndMemoryOptimizer.HarmonyPatched ? L2("mmp.feat_harmony_on") : L2("mmp.feat_harmony_off"));

                ReportFeature(_featDebug,
                    HylandBoostConfig.EnableDebugLog.Value ? _healthOk : _healthUnknown,
                    HylandBoostConfig.EnableDebugLog.Value
                        ? F1("mmp.feat_debug_on", DebugProfilerLogger.SnapshotCount)
                        : L1("mmp.feat_debug_off"),
                    HylandBoostConfig.EnableDebugLog.Value
                        ? F2("mmp.feat_debug_on", DebugProfilerLogger.SnapshotCount)
                        : L2("mmp.feat_debug_off"));
            }
            catch { }
        }

        private static void RegisterFeatures()
        {
            _featUrp = Invoke(_mmpMod, "AddFeature", "urp_pipeline", L1("mmp.feat_urp"), L2("mmp.feat_urp"));
            _featCulling = Invoke(_mmpMod, "AddFeature", "batching_culling", L1("mmp.feat_culling"), L2("mmp.feat_culling"));
            _featHarmony = Invoke(_mmpMod, "AddFeature", "harmony_hooks", L1("mmp.feat_harmony"), L2("mmp.feat_harmony"));
            _featDebug = Invoke(_mmpMod, "AddFeature", "debug_log", L1("mmp.feat_debug"), L2("mmp.feat_debug"));
        }

        private static void RegisterActions()
        {
            Invoke(_mmpMod, "AddAction", "open_overlay", L1("mmp.act_open_overlay"), L2("mmp.act_open_overlay"), (Action)(() =>
            {
                HylandBoostUI.SetMenuOpen(true);
            }));

            Invoke(_mmpMod, "AddAction", "rescan_scene", L1("mmp.act_rescan"), L2("mmp.act_rescan"), (Action)(() =>
            {
                BatchingAndInstancingOptimizer.TriggerRescan();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, L1("mmp.notify_rescan"), L2("mmp.notify_rescan"));
            }));

            object dumpAct = Invoke(_mmpMod, "AddAction", "dump_debug", L1("mmp.act_dump"), L2("mmp.act_dump"), (Action)(() =>
            {
                DebugProfilerLogger.DumpFullProfile("MMP_ACTION");
                UpdateStatus();
                Notify(_toneInfo, L1("mmp.notify_dump"), L2("mmp.notify_dump"));
            }));
            Invoke(dumpAct, "EnabledIf", (Func<bool>)(() => HylandBoostConfig.EnableDebugLog.Value));

            object resetDefAct = Invoke(_mmpMod, "AddAction", "reset_defaults", L1("mmp.act_reset_defaults"), L2("mmp.act_reset_defaults"), (Action)(() =>
            {
                HylandBoostConfig.ResetToDefaults();
                HylandLocalization.OnConfigOverrideChanged();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, L1("mmp.notify_reset"), L2("mmp.notify_reset"));
            }));
            Invoke(resetDefAct, "Confirm", L1("mmp.confirm_reset"), L2("mmp.confirm_reset"));

            object vanillaAct = Invoke(_mmpMod, "AddAction", "restore_vanilla", L1("mmp.act_revert_vanilla"), L2("mmp.act_revert_vanilla"), (Action)(() =>
            {
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneWarn, L1("mmp.notify_vanilla"), L2("mmp.notify_vanilla"));
            }));
            Invoke(vanillaAct, "Confirm", L1("mmp.confirm_vanilla"), L2("mmp.confirm_vanilla"));
        }

        private static void RegisterPages()
        {
            string[] presetLabels1 = PresetOptions.Select(p => HylandLocalization.GetPresetLabelLong(p, EffectiveLang())).ToArray();
            string[] presetLabels2 = PresetOptions.Select(p => HylandLocalization.GetPresetLabelLong(p,
                HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value) ? "de" : HylandLocalization.CurrentCode)).ToArray();

            // The main page opens when the mod is clicked; the other pages are only reachable through its links.
            object pOverview = _mmpMod.GetType().GetProperty("MainPage")?.GetValue(_mmpMod);
            Invoke(pOverview, "Layout", _pageTabs);

            object sPreset = Invoke(pOverview, "AddSection", "presets", L1("mmp.sec_presets"), L2("mmp.sec_presets"));
            Invoke(sPreset, "Layout", _layoutTwoCol);
            object presetDrop = AddChoice(sPreset, "active_preset", "mmp.preset_label", HylandBoostConfig.ActivePreset,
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
                        Notify(_toneOk, F1("mmp.notify_preset", presetLabels1[idx]), F2("mmp.notify_preset", presetLabels2[idx]));
                    }
                },
                presetLabels1, presetLabels2, "mmp.preset_hint", Array.IndexOf(PresetOptions, HylandBoostConfig.ActivePreset.DefaultValue));
            Invoke(presetDrop, "Wide");

            string[] langVals = HylandLocalization.ConfigLanguageValues;
            string[] langLabels1 = HylandLocalization.BuildLanguageOptionLabels(EffectiveLang());
            string[] langLabels2 = HylandLocalization.BuildLanguageOptionLabels(
                HylandLocalization.IsAutoOverride(HylandBoostConfig.LanguageOverride?.Value) ? "de" : HylandLocalization.CurrentCode);
            AddChoice(sPreset, "language_override", "lang.label", HylandBoostConfig.LanguageOverride,
                () =>
                {
                    string cur = HylandBoostConfig.LanguageOverride.Value;
                    if (HylandLocalization.IsAutoOverride(cur)) return 0;
                    string norm = HylandLocalization.NormalizeCode(cur);
                    int idx = Array.FindIndex(langVals, v => string.Equals(v, norm, StringComparison.OrdinalIgnoreCase));
                    return idx >= 0 ? idx : 0;
                },
                idx =>
                {
                    if (idx < 0 || idx >= langVals.Length) return;
                    if (string.Equals(HylandBoostConfig.LanguageOverride.Value, langVals[idx], StringComparison.OrdinalIgnoreCase)) return;
                    HylandBoostConfig.LanguageOverride.Value = langVals[idx];
                    HylandBoostConfig.Save();
                    HylandLocalization.OnConfigOverrideChanged();
                },
                langLabels1, langLabels2, "lang.note", 0);

            AddToggle(sPreset, "mod_enabled", "opt.mod_enabled.label", HylandBoostConfig.ModEnabled, "opt.mod_enabled.note");
            AddToggle(sPreset, "show_hud", "opt.show_hud.label", HylandBoostConfig.ShowPerformanceHud, "opt.show_hud.note", HylandBoostConfig.HudHotkey.Value);
            AddToggle(sPreset, "detailed_hud", "opt.detailed_hud.label", HylandBoostConfig.ShowDetailedHud, "opt.detailed_hud.note", HylandBoostConfig.HudHotkey.Value);

            object btnResetDef = Invoke(sPreset, "Button", "btn_reset_defaults", L1("mmp.btn_reset_label"), L2("mmp.btn_reset_label"), (Action)(() =>
            {
                HylandBoostConfig.ResetToDefaults();
                HylandLocalization.OnConfigOverrideChanged();
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneOk, L1("mmp.notify_reset"), L2("mmp.notify_reset"));
            }));
            Invoke(btnResetDef, "Hint", L1("mmp.btn_reset_hint"), L2("mmp.btn_reset_hint"));

            object btnVanilla = Invoke(sPreset, "Button", "btn_revert_vanilla", L1("mmp.act_revert_vanilla"), L2("mmp.act_revert_vanilla"), (Action)(() =>
            {
                HylandBoostConfig.ApplyPreset(HylandPreset.Vanilla);
                HylandBoostMod.ApplyAllOptimizations();
                Notify(_toneWarn, L1("mmp.notify_vanilla"), L2("mmp.notify_vanilla"));
            }));
            Invoke(btnVanilla, "Hint", L1("mmp.btn_vanilla_hint"), L2("mmp.btn_vanilla_hint"));

            object sStatus = Invoke(pOverview, "AddSection", "status", L1("mmp.sec_status"), L2("mmp.sec_status"));
            Invoke(sStatus, "Layout", _layoutTiles);
            AddInfo(sStatus, "gpu_info", "mmp.info_gpu", () => $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            AddInfo(sStatus, "fps_info", "mmp.info_fps", () =>
                PerformanceMonitor.AverageFps > 0.1f
                    ? $"{PerformanceMonitor.AverageFps:0} FPS / {PerformanceMonitor.OnePercentLowFps:0} (1% low)"
                    : L1("common.open_hud_measure"));
            AddInfo(sStatus, "renderer_info", "mmp.info_pipeline", () => UrpRendererOptimizer.ActiveRendererSummary);
            AddInfo(sStatus, "save_safety", "mmp.info_save", () => L1("common.safe_zero_writes_short"));

            object sUpscale = Invoke(pOverview, "AddSection", "upscaling", L1("sec.upscaling"), L2("sec.upscaling"));
            Invoke(sUpscale, "Layout", _layoutTwoCol);
            AddSlider(sUpscale, "render_scale", "opt.render_scale.label", HylandBoostConfig.RenderScale, 0.50, 1.00, 0.05, "opt.render_scale.note");
            AddToggle(sUpscale, "use_fsr", "opt.use_fsr.label", HylandBoostConfig.UseFsrUpscaling, "opt.use_fsr.note");
            AddSlider(sUpscale, "fsr_sharpness", "opt.fsr_sharpness.label", HylandBoostConfig.FsrSharpness, 0.0, 1.0, 0.05, "opt.fsr_sharpness.note");
            AddIntChoiceLoc(sUpscale, "vsync_mode", "opt.vsync.label", HylandBoostConfig.VSyncMode,
                new[] { -1, 0, 1 }, new[] { "common.game_driver_default", "common.off", "common.on" }, "opt.vsync.note");
            AddIntChoice(sUpscale, "target_fps", "opt.target_fps.label", HylandBoostConfig.TargetFps,
                new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { L1("common.game_rtss_default"), L1("common.unlimited"), "60", "90", "120", "144", "165", "240" },
                new[] { L2("common.game_rtss_default"), L2("common.unlimited"), "60", "90", "120", "144", "165", "240" },
                "opt.target_fps.note");

            object pQuality = Invoke(_mmpMod, "AddPage", "quality", L1("mmp.page_quality"), L2("mmp.page_quality"));
            Invoke(pQuality, "Layout", _pageTabs);

            object sUrp = Invoke(pQuality, "AddSection", "urp", L1("sec.urp_batching"), L2("sec.urp_batching"));
            Invoke(sUrp, "Layout", _layoutTwoCol);
            AddToggle(sUrp, "srp_batcher", "opt.srp_batcher.label", HylandBoostConfig.ForceSrpBatcher, "opt.srp_batcher.note");
            AddToggle(sUrp, "dyn_batching", "opt.dyn_batching.label", HylandBoostConfig.EnableDynamicBatching, "opt.dyn_batching.note");
            AddToggle(sUrp, "fast_srgb", "opt.fast_srgb.label", HylandBoostConfig.FastSrgbAndDiscardStore, "opt.fast_srgb.note");
            AddIntChoice(sUrp, "msaa", "opt.msaa.label", HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 },
                new[] { L1("common.off"), "2x", "4x" }, new[] { L2("common.off"), "2x", "4x" }, "opt.msaa.note");
            AddIntChoice(sUrp, "camera_aa", "opt.camera_aa.label", HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2, 3 },
                new[] { L1("common.game_default"), L1("common.off"), "FXAA", "SMAA", "TAA" },
                new[] { L2("common.game_default"), L2("common.off"), "FXAA", "SMAA", "TAA" }, "opt.camera_aa.note");
            AddToggle(sUrp, "hdr", "opt.hdr.label", HylandBoostConfig.AllowHdr, "opt.hdr.note");
            AddToggle(sUrp, "depth_tex", "opt.depth_tex.label", HylandBoostConfig.AllowDepthTexture, "opt.depth_tex.note");
            AddToggle(sUrp, "opaque_tex", "opt.opaque_tex.label", HylandBoostConfig.AllowOpaqueTexture, "opt.opaque_tex.note");
            AddIntChoiceLoc(sUrp, "opaque_down", "opt.opaque_down.label", HylandBoostConfig.OpaqueDownsampling, new[] { 0, 1, 2, 3 },
                new[] { "common.down_none", "common.down_2x_bi", "common.down_4x_box", "common.down_4x_bi" }, "opt.opaque_down.note");
            AddSlider(sUrp, "lod_bias", "opt.lod_bias.label", HylandBoostConfig.LodBias, 0.35, 1.50, 0.05, "opt.lod_bias.note");
            AddIntChoiceLoc(sUrp, "max_lod", "opt.max_lod.label", HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 },
                new[] { "common.lod_0", "common.lod_1", "common.lod_2" }, "opt.max_lod.note");
            AddIntChoiceLoc(sUrp, "tex_mip", "opt.tex_mip.label", HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 },
                new[] { "common.full", "common.half", "common.quarter" }, "opt.tex_mip.note");
            AddToggle(sUrp, "mip_stream", "opt.mip_stream.label", HylandBoostConfig.EnableMipmapStreaming, "opt.mip_stream.note");
            AddIntChoiceLoc(sUrp, "skin_weights", "opt.skin_weights.label", HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 },
                new[] { "common.bone_1", "common.bone_2_rec", "common.bone_4" }, "opt.skin_weights.note");
            AddIntChoiceLoc(sUrp, "aniso", "opt.aniso.label", HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 },
                new[] { "common.off", "common.per_texture", "common.force_on" }, "opt.aniso.note");
            AddToggle(sUrp, "refl_probes", "opt.refl_probes.label", HylandBoostConfig.RealtimeReflectionProbes, "opt.refl_probes.note");

            object sPost = Invoke(pQuality, "AddSection", "postfx", L1("sec.postfx"), L2("sec.postfx"));
            Invoke(sPost, "Layout", _layoutTwoCol);
            AddToggle(sPost, "respect_mod_fx", "opt.respect_mod_fx.label", HylandBoostConfig.RespectGameplayAndModPostFx, "opt.respect_mod_fx.note");
            AddToggle(sPost, "dof", "opt.dof.label", HylandBoostConfig.EnableDepthOfField, "opt.dof.note");
            AddToggle(sPost, "ssao", "opt.ssao.label", HylandBoostConfig.EnableSsao, "opt.ssao.note");
            AddToggle(sPost, "beautify", "opt.beautify.label", HylandBoostConfig.EnableBeautify, "opt.beautify.note");
            AddToggle(sPost, "godrays", "opt.godrays.label", HylandBoostConfig.EnableGodRays, "opt.godrays.note");
            AddToggle(sPost, "bloom", "opt.bloom.label", HylandBoostConfig.EnableBloom, "opt.bloom.note");
            AddToggle(sPost, "ca", "opt.ca.label", HylandBoostConfig.EnableChromaticAberration, "opt.ca.note");
            AddToggle(sPost, "vignette", "opt.vignette.label", HylandBoostConfig.EnableVignette, "opt.vignette.note");

            object pShadCull = Invoke(_mmpMod, "AddPage", "shadows_culling", L1("mmp.page_shadows_culling"), L2("mmp.page_shadows_culling"));
            Invoke(pShadCull, "Layout", _pageTabs);

            object sShad = Invoke(pShadCull, "AddSection", "shadows", L1("sec.dir_shadows"), L2("sec.dir_shadows"));
            Invoke(sShad, "Layout", _layoutTwoCol);
            AddToggle(sShad, "main_shadows", "opt.main_shadows.label", HylandBoostConfig.EnableMainShadows, "opt.main_shadows.note");
            AddIntChoice(sShad, "main_shad_res", "opt.main_shad_res.label", HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" }, new[] { "256", "512", "1024", "2048", "4096" }, "opt.main_shad_res.note");
            AddSlider(sShad, "shad_dist", "opt.shad_dist.label", HylandBoostConfig.ShadowDistance, 15, 150, 5, "opt.shad_dist.note");
            AddIntChoice(sShad, "shad_cascades", "opt.shad_cascades.label", HylandBoostConfig.ShadowCascades,
                new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" }, new[] { "1", "2", "3", "4" }, "opt.shad_cascades.note");
            AddIntChoiceLoc(sShad, "soft_shad", "opt.soft_shad.label", HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { "common.off_hard", "common.low", "common.medium", "common.high" }, "opt.soft_shad.note");
            AddToggle(sShad, "add_light_shad", "opt.add_light_shad.label", HylandBoostConfig.EnableAdditionalLightShadows, "opt.add_light_shad.note");
            AddIntChoice(sShad, "add_shad_res", "opt.add_shad_res.label", HylandBoostConfig.AdditionalShadowResolution,
                new[] { 256, 512, 1024, 2048 }, new[] { "256", "512", "1024", "2048" }, new[] { "256", "512", "1024", "2048" }, "opt.add_shad_res.note");
            AddIntChoice(sShad, "max_add_lights", "opt.max_add_lights.label", HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 3, 4, 6, 8 }, new[] { "0", "1", "2", "3", "4", "6", "8" }, new[] { "0", "1", "2", "3", "4", "6", "8" }, "opt.max_add_lights.note");
            AddSlider(sShad, "opt_light_scale", "opt.opt_light_scale.label", HylandBoostConfig.OptimizedLightDistanceScale, 0.25, 1.0, 0.05, "opt.opt_light_scale.note");
            AddSlider(sShad, "shad_lod_scale", "opt.shad_lod_scale.label", HylandBoostConfig.ShadowLodDistanceScale, 0.25, 1.0, 0.05, "opt.shad_lod_scale.note");
            AddToggle(sShad, "strip_small_shad", "opt.strip_small_shad.label", HylandBoostConfig.StripSmallPropShadows, "opt.strip_small_shad.note");
            AddSlider(sShad, "small_shad_rad", "opt.small_shad_rad.label", HylandBoostConfig.SmallPropShadowRadius, 0.10, 1.50, 0.05, "opt.small_shad_rad.note");

            object sCull = Invoke(pShadCull, "AddSection", "culling", L1("sec.instancing_culling"), L2("sec.instancing_culling"));
            Invoke(sCull, "Layout", _layoutTwoCol);
            AddToggle(sCull, "gpu_instancing", "opt.gpu_instancing.label", HylandBoostConfig.EnableGpuInstancingBoost, "opt.gpu_instancing.note");
            AddToggle(sCull, "safe_shaders", "opt.safe_shaders.label", HylandBoostConfig.StrictSafeShaderInstancing, "opt.safe_shaders.note");
            AddToggle(sCull, "spherical_cull", "opt.spherical_cull.label", HylandBoostConfig.EnableSphericalLayerCulling, "opt.spherical_cull.note");
            AddSlider(sCull, "far_clip", "opt.far_clip.label", HylandBoostConfig.FarClipDistance, 0, 900, 25, "opt.far_clip.note");
            AddSlider(sCull, "layer_cull_scale", "opt.layer_cull_scale.label", HylandBoostConfig.LayerCullScale, 0.35, 1.0, 0.05, "opt.layer_cull_scale.note");
            AddToggle(sCull, "shadow_culler", "opt.shadow_culler.label", HylandBoostConfig.OptimizeShadowCasterCuller, "opt.shadow_culler.note");
            AddToggle(sCull, "disable_vlb", "opt.disable_vlb.label", HylandBoostConfig.DisableVolumetricBeams, "opt.disable_vlb.note");
            AddSlider(sCull, "vlb_dist", "opt.vlb_dist.label", HylandBoostConfig.VolumetricBeamCullDistance, 10, 120, 5, "opt.vlb_dist.note");
            AddToggle(sCull, "disable_vlb_dust", "opt.disable_vlb_dust.label", HylandBoostConfig.DisableVolumetricDust, "opt.disable_vlb_dust.note");
            AddSlider(sCull, "avatar_cull", "opt.avatar_cull.label", HylandBoostConfig.AvatarCullDistanceScale, 0.35, 1.0, 0.05, "opt.avatar_cull.note");
            AddToggle(sCull, "cull_animators", "opt.cull_animators.label", HylandBoostConfig.CullOffscreenAnimators, "opt.cull_animators.note");
            AddSlider(sCull, "particle_cull", "opt.particle_cull.label", HylandBoostConfig.ParticleCullDistance, 15, 150, 5, "opt.particle_cull.note");
            AddSlider(sCull, "canvas_cull", "opt.canvas_cull.label", HylandBoostConfig.WorldCanvasCullDistance, 10, 80, 5, "opt.canvas_cull.note");

            object pCpu = Invoke(_mmpMod, "AddPage", "cpu_debug", L1("mmp.page_cpu_debug"), L2("mmp.page_cpu_debug"));
            Invoke(pCpu, "Layout", _pageTabs);

            object sCpu = Invoke(pCpu, "AddSection", "cpu", L1("sec.gc"), L2("sec.gc"));
            Invoke(sCpu, "Layout", _layoutTwoCol);
            AddToggle(sCpu, "inc_gc", "opt.inc_gc.label", HylandBoostConfig.OptimizeIncrementalGc, "opt.inc_gc.note");
            AddSlider(sCpu, "inc_gc_ms", "opt.inc_gc_ms.label", HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5, 4.0, 0.5, "opt.inc_gc_ms.note");
            AddIntChoice(sCpu, "upload_slice", "opt.upload_slice.label", HylandBoostConfig.AsyncUploadTimeSliceMs,
                new[] { 2, 3, 4, 6, 8 }, new[] { "2 ms", "3 ms", "4 ms", "6 ms", "8 ms" }, new[] { "2 ms", "3 ms", "4 ms", "6 ms", "8 ms" }, "opt.upload_slice.note");
            AddIntChoice(sCpu, "upload_buf", "opt.upload_buf.label", HylandBoostConfig.AsyncUploadBufferMb,
                new[] { 4, 8, 16, 32 }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" }, new[] { "4 MB", "8 MB", "16 MB", "32 MB" }, "opt.upload_buf.note");

            object advSync = AddToggle(sCpu, "disable_autosync", "opt.disable_autosync.label", HylandBoostConfig.DisableAutoSyncTransforms, "opt.disable_autosync.note");
            Invoke(advSync, "Advanced");

            object advHz = AddFloatChoice(sCpu, "physics_hz", "opt.physics_hz.label", HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f },
                new[] { L1("common.vanilla_mod_safe"), "50 Hz", "40 Hz", "30 Hz" },
                new[] { L2("common.vanilla_mod_safe"), "50 Hz", "40 Hz", "30 Hz" },
                "opt.physics_hz.note");
            Invoke(advHz, "Advanced");

            object sKeys = Invoke(pCpu, "AddSection", "hotkeys", L1("mmp.sec_hotkeys"), L2("mmp.sec_hotkeys"));
            Invoke(sKeys, "Layout", _layoutTwoCol);
            AddKey(sKeys, "key_menu", "opt.key_menu.label", HylandBoostConfig.MenuHotkey, "opt.key_menu.note");
            AddKey(sKeys, "key_hud", "opt.key_hud.label", HylandBoostConfig.HudHotkey, "opt.key_hud.note");
            AddKey(sKeys, "key_preset", "opt.key_preset.label", HylandBoostConfig.CyclePresetHotkey, "opt.key_preset.note");

            object sDbg = Invoke(pCpu, "AddSection", "troubleshooting", L1("sec.debug_log"), L2("sec.debug_log"));
            Invoke(sDbg, "Layout", _layoutList);
            Invoke(sDbg, "Note", L1("mmp.debug_note"), L2("mmp.debug_note"));
            AddToggle(sDbg, "enable_debug_log", "opt.debug_log.label", HylandBoostConfig.EnableDebugLog, "opt.debug_log.note");
            object btnDump = Invoke(sDbg, "Button", "dump_now", L1("prof.btn_dump"), L2("prof.btn_dump"), (Action)(() =>
            {
                DebugProfilerLogger.DumpFullProfile("MMP_BUTTON");
                UpdateStatus();
                Notify(_toneInfo, L1("mmp.notify_dump"), L2("mmp.notify_dump"));
            }));
            Invoke(btnDump, "EnabledIf", (Func<bool>)(() => HylandBoostConfig.EnableDebugLog.Value));

            Invoke(sPreset, "PageLink", "link_quality", pQuality);
            Invoke(sPreset, "PageLink", "link_shadows_culling", pShadCull);
            Invoke(sPreset, "PageLink", "link_cpu_debug", pCpu);
        }

        // ModManagerPlus lists every visible preference again under "More settings", next to its element on our page.
        // Mod Manager - Phone App has no such page and only shows visible preferences, so leave them alone when it is installed.
        private static void HideDuplicate(object element, MelonPreferences_Entry entry)
        {
            if (element != null && !ModCompat.PhoneModManagerLoaded) entry.IsHidden = true;
        }

        private static object AddToggle(object section, string id, string labelKey, MelonPreferences_Entry<bool> entry, string hintKey, params object[] labelArgs)
        {
            string l1 = labelArgs != null && labelArgs.Length > 0 ? F1(labelKey, labelArgs) : L1(labelKey);
            string l2 = labelArgs != null && labelArgs.Length > 0 ? F2(labelKey, labelArgs) : L2(labelKey);

            object el = Invoke(section, "Toggle", id, l1, l2,
                (Func<bool>)(() => entry.Value),
                (Action<bool>)(val =>
                {
                    if (entry.Value == val) return;
                    entry.Value = val;
                    if (entry != HylandBoostConfig.ModEnabled && entry != HylandBoostConfig.ShowPerformanceHud &&
                        entry != HylandBoostConfig.ShowDetailedHud && entry != HylandBoostConfig.EnableDebugLog)
                        HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostUI.QueueApplyAndSave();
                }));
            Invoke(el, "Applies", _appliesLive);
            Invoke(el, "Default", entry.DefaultValue);
            HideDuplicate(el, entry);
            if (!string.IsNullOrEmpty(hintKey)) Invoke(el, "Hint", L1(hintKey), L2(hintKey));
            return el;
        }

        private static object AddSlider(object section, string id, string labelKey, MelonPreferences_Entry<float> entry, double min, double max, double step, string hintKey)
        {
            object el = Invoke(section, "Slider", id, L1(labelKey), L2(labelKey),
                (Func<double>)(() => Math.Round(entry.Value, 3)),
                (Action<double>)(val =>
                {
                    float f = (float)val;
                    if (Mathf.Abs(entry.Value - f) < 0.001f) return;
                    entry.Value = f;
                    HylandBoostConfig.ActivePreset.Value = nameof(HylandPreset.Custom);
                    HylandBoostUI.QueueApplyAndSave();
                }),
                min, max, step);
            Invoke(el, "Applies", _appliesLive);
            Invoke(el, "Default", Math.Round(entry.DefaultValue, 3));
            HideDuplicate(el, entry);
            if (!string.IsNullOrEmpty(hintKey)) Invoke(el, "Hint", L1(hintKey), L2(hintKey));
            return el;
        }

        private static object AddChoice(object section, string id, string labelKey, MelonPreferences_Entry entry, Func<int> get, Action<int> set, string[] opts1, string[] opts2, string hintKey, int defaultIndex)
        {
            object el = Invoke(section, "Choice", id, L1(labelKey), L2(labelKey), get, set, opts1, opts2);
            Invoke(el, "Applies", _appliesLive);
            Invoke(el, "Default", Math.Max(0, defaultIndex));
            HideDuplicate(el, entry);
            if (!string.IsNullOrEmpty(hintKey)) Invoke(el, "Hint", L1(hintKey), L2(hintKey));
            return el;
        }

        private static object AddIntChoiceLoc(object section, string id, string labelKey, MelonPreferences_Entry<int> entry, int[] values, string[] labelKeys, string hintKey)
        {
            return AddIntChoice(section, id, labelKey, entry, values, L1Array(labelKeys), L2Array(labelKeys), hintKey);
        }

        private static object AddIntChoice(object section, string id, string labelKey, MelonPreferences_Entry<int> entry, int[] values, string[] labels1, string[] labels2, string hintKey)
        {
            return AddChoice(section, id, labelKey, entry,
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
                    HylandBoostUI.QueueApplyAndSave();
                },
                labels1, labels2, hintKey, Array.IndexOf(values, entry.DefaultValue));
        }

        private static object AddFloatChoice(object section, string id, string labelKey, MelonPreferences_Entry<float> entry, float[] values, string[] labels1, string[] labels2, string hintKey)
        {
            return AddChoice(section, id, labelKey, entry,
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
                    HylandBoostUI.QueueApplyAndSave();
                },
                labels1, labels2, hintKey, Array.IndexOf(values, entry.DefaultValue));
        }

        private static object AddKey(object section, string id, string labelKey, MelonPreferences_Entry<string> entry, string hintKey)
        {
            object el = Invoke(section, "Key", id, L1(labelKey), L2(labelKey),
                (Func<string>)(() => entry.Value),
                (Action<string>)(val =>
                {
                    string clean = string.IsNullOrWhiteSpace(val) ? "None" : val.Trim();
                    if (string.Equals(entry.Value, clean, StringComparison.OrdinalIgnoreCase)) return;
                    entry.Value = clean;
                    HylandBoostConfig.Save();
                    HylandBoostMod.RefreshHotkeyCache();
                }));
            Invoke(el, "Applies", _appliesLive);
            Invoke(el, "Default", entry.DefaultValue);
            HideDuplicate(el, entry);
            if (!string.IsNullOrEmpty(hintKey)) Invoke(el, "Hint", L1(hintKey), L2(hintKey));
            return el;
        }

        private static void AddInfo(object section, string id, string labelKey, Func<string> getter)
        {
            Invoke(section, "Info", id, L1(labelKey), L2(labelKey), getter);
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

        private static string GetChangelogText() => L1("mmp.changelog");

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

            if (chosen == null)
            {
                MelonLogger.Warning($"ModManagerPlus API has no matching {target.GetType().Name}.{methodName}.");
                return null;
            }
            return chosen.Invoke(target, args);
        }
    }
}
