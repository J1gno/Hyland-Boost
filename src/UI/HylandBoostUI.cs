using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.PlayerScripts;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Localization;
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
        private static readonly string[] TabKeys =
        {
            "tab.general", "tab.quality", "tab.shadows", "tab.culling", "tab.cpu", "tab.profiler"
        };

        private static Vector2 _scrollPos;
        private static Rect _windowRect = new(80f, 60f, 760f, 560f);
        private static bool _stylesReady;
        private static LocaleScript _stylesScript = (LocaleScript)(-1);
        private static bool _localeSubscribed;
        private static bool _pendingAutoSave;
        private static float _autoSaveDueTime;
        private static float _savedFlashUntil;

        private static HashSet<string> _installedOsFonts;
        private static readonly Dictionary<LocaleScript, Font> _scriptFonts = new();
        private static readonly GUIContent _measureContent = new();

        public static void OnLanguageChanged(string _)
        {
            _nextHudTextRefresh = 0f;
            _hudLine1 = string.Empty;
        }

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
        private static float _hudWidth = 250f;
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

                    float w = Mathf.Min(780f, Screen.width - 40f);
                    float h = Mathf.Min(580f, Screen.height - 40f);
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

            if (!_localeSubscribed)
            {
                _localeSubscribed = true;
                HylandLocalization.OnLanguageChanged += OnLanguageChanged;
            }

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

        private static string T(string key) => HylandLocalization.T(key);
        private static string F(string key, params object[] args) => HylandLocalization.F(key, args);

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
                string status = HylandBoostConfig.ModEnabled.Value
                    ? HylandLocalization.GetPresetName(HylandBoostConfig.ActivePreset.Value)
                    : T("hud.vanilla_tag");

                string fpsStr = PerformanceMonitor.AverageFps.ToString("0", CultureInfo.InvariantCulture);
                string ftStr = PerformanceMonitor.FrameTimeMs.ToString("0.0", CultureInfo.InvariantCulture);
                string lowStr = PerformanceMonitor.OnePercentLowFps.ToString("0", CultureInfo.InvariantCulture);
                string heapStr = PerformanceMonitor.ManagedHeapMb.ToString("0", CultureInfo.InvariantCulture);
                string tickStr = PerformanceMonitor.ModTickMs.ToString("0.00", CultureInfo.InvariantCulture);

                _hudLine1 = $"<b><color=#4ade80>HYLAND BOOST</color></b> <color=#9EABB8>[{status}]</color>  <color={fpsColor}><b>{fpsStr} FPS</b></color>";
                _hudLine2 = F("hud.line2", ftStr, lowStr);
                _hudLine3 = F("hud.line3", heapStr, tickStr, HylandBoostConfig.MenuHotkey.Value);

                if (detailed)
                {
                    _hudLine4 = F("hud.line4", ModCompat.GpuVendorName, ModCompat.GpuVramMb, PerformanceMonitor.GcGen0Count);
                    _hudLine5 = F("hud.line5", BatchingAndInstancingOptimizer.InstancedMaterialsBoosted, BatchingAndInstancingOptimizer.SmallPropShadowsStripped);
                    _hudLine6 = F("hud.line6", SmartCullingOptimizer.OptimizedLightsTuned, SmartCullingOptimizer.VolumetricBeamsCulled, SmartCullingOptimizer.ParticlesCulled);
                    _hudLine7 = $"<color=#7D8A97>{F("hud.line7", HylandBoostConfig.MenuHotkey.Value, HylandBoostConfig.HudHotkey.Value)}</color>";
                }

                float maxW = detailed ? 320f : 235f;
                maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine1));
                maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine2));
                maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine3));
                if (detailed)
                {
                    maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine4));
                    maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine5));
                    maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine6));
                    maxW = Mathf.Max(maxW, MeasureHudLine(_hudLine7));
                }
                _hudWidth = Mathf.Clamp(maxW + 26f, detailed ? 320f : 235f, Mathf.Max(360f, Screen.width - 40f));
            }

            float h = detailed ? 152f : 72f;
            Rect rect = new(14f, 14f, _hudWidth, h);

            GUI.Box(rect, GUIContent.none, _hudBoxStyle);

            float y = rect.y + 6f;
            float x = rect.x + 10f;
            float cw = rect.width - 20f;

            GUI.Label(new Rect(x, y, cw, 20f), _hudLine1, _hudTextStyle); y += 20f;
            GUI.Label(new Rect(x, y, cw, 19f), _hudLine2, _hudTextStyle); y += 19f;
            GUI.Label(new Rect(x, y, cw, 19f), _hudLine3, _hudTextStyle);

            if (!detailed) return;

            y += 22f;
            GUI.Label(new Rect(x, y, cw, 19f), _hudLine4, _hudTextStyle); y += 19f;
            GUI.Label(new Rect(x, y, cw, 19f), _hudLine5, _hudTextStyle); y += 19f;
            GUI.Label(new Rect(x, y, cw, 19f), _hudLine6, _hudTextStyle); y += 19f;
            GUI.Label(new Rect(x, y, cw, 18f), _hudLine7, _hudTextStyle);
        }

        private static float MeasureHudLine(string text)
        {
            if (string.IsNullOrEmpty(text) || _hudTextStyle == null) return 0f;
            _measureContent.text = text;
            return _hudTextStyle.CalcSize(_measureContent).x;
        }

        private static void DrawSettingsWindow(int id)
        {
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b><color=#4ade80>HYLAND BOOST</color></b> <color=#B0BEC5>{T("ui.subtitle")}</color>", _headerStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                $"<color=#69F0AE><b>{PerformanceMonitor.AverageFps:0} FPS</b></color> ({PerformanceMonitor.FrameTimeMs:0.0}ms) | {ModCompat.GpuVendorName}",
                _badgeStyle);
            if (GUILayout.Button("X", _buttonStyle, GUILayout.Width(28f), GUILayout.Height(24f)))
                SetMenuOpen(false);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            GUILayout.BeginHorizontal(_panelStyle);
            GUILayout.Label($"<b>{T("preset.label")}</b>", _labelStyle, GUILayout.ExpandWidth(false));
            GUILayout.Space(6f);
            DrawPresetButton(T("preset.vanilla"), HylandPreset.Vanilla);
            DrawPresetButton(T("preset.quality_plus"), HylandPreset.QualityPlus);
            DrawPresetButton(T("preset.balanced"), HylandPreset.Balanced);
            DrawPresetButton(T("preset.max_fps"), HylandPreset.MaxFps);
            DrawPresetButton(T("preset.potato"), HylandPreset.Potato);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabKeys.Length; i++)
            {
                if (GUILayout.Button(T(TabKeys[i]), i == _activeTab ? _tabActiveStyle : _tabStyle, GUILayout.Height(28f)))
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
                ? $"<color=#FFD740>{T("ui.autosaving")}</color>"
                : (Time.realtimeSinceStartup < _savedFlashUntil
                    ? $"<color=#4ade80>{T("ui.saved")}</color>"
                    : $"<color=#90A4AE>{T("ui.autosave_on")}</color>");
            GUILayout.Label(saveState, _labelStyle, GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(T("ui.btn_rescan"), _buttonStyle, FitWidth(T("ui.btn_rescan"), _buttonStyle, 76f), GUILayout.Height(28f), GUILayout.ExpandWidth(false)))
            {
                BatchingAndInstancingOptimizer.TriggerRescan();
                HylandBoostMod.ApplyAllOptimizations();
            }
            if (GUILayout.Button(T("ui.btn_reset_defaults"), _buttonStyle, FitWidth(T("ui.btn_reset_defaults"), _buttonStyle, 115f), GUILayout.Height(28f), GUILayout.ExpandWidth(false)))
            {
                _pendingAutoSave = false;
                HylandBoostConfig.ResetToDefaults();
                HylandLocalization.OnConfigOverrideChanged();
                HylandBoostMod.ApplyAllOptimizations();
                _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
            }
            if (GUILayout.Button(T("ui.btn_revert_vanilla"), _accentButtonStyle, FitWidth(T("ui.btn_revert_vanilla"), _accentButtonStyle, 130f), GUILayout.Height(28f), GUILayout.ExpandWidth(false)))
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

        // Never call GUILayout.MinWidth / MaxWidth: the game strips them and the restored copy throws in Il2Cpp.
        private static GUILayoutOption FitWidth(string text, GUIStyle style, float min)
        {
            _measureContent.text = text;
            return GUILayout.Width(Mathf.Max(min, style.CalcSize(_measureContent).x));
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
            Section(T("sec.master_controls"));
            DrawLanguageRow();
            ToggleRow(T("opt.mod_enabled.label"), HylandBoostConfig.ModEnabled, T("opt.mod_enabled.note"));
            ToggleRow(F("opt.show_hud.label", HylandBoostConfig.HudHotkey.Value), HylandBoostConfig.ShowPerformanceHud, T("opt.show_hud.note"));
            ToggleRow(F("opt.detailed_hud.label", HylandBoostConfig.HudHotkey.Value), HylandBoostConfig.ShowDetailedHud, T("opt.detailed_hud.note"));
            ToggleRow(T("opt.debug_log.label"), HylandBoostConfig.EnableDebugLog, T("opt.debug_log.note"));

            Section(T("sec.frame_pacing"));
            CycleIntRow(T("opt.vsync.label"), HylandBoostConfig.VSyncMode, new[] { -1, 0, 1 },
                new[] { T("common.game_default"), T("common.off"), T("common.on") },
                T("opt.vsync.note"));
            CycleIntRow(T("opt.target_fps.label"), HylandBoostConfig.TargetFps, new[] { -1, 0, 60, 90, 120, 144, 165, 240 },
                new[] { T("common.default"), T("common.unlimited"), "60", "90", "120", "144", "165", "240" },
                T("opt.target_fps.note"));

            Section(T("sec.upscaling"));
            SliderRow(T("opt.render_scale.label"), HylandBoostConfig.RenderScale, 0.50f, 1.00f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                T("opt.render_scale.note"));
            ToggleRow(T("opt.use_fsr.label"), HylandBoostConfig.UseFsrUpscaling, T("opt.use_fsr.note"));
            SliderRow(T("opt.fsr_sharpness.label"), HylandBoostConfig.FsrSharpness, 0.0f, 1.0f, v => $"{Mathf.RoundToInt(v * 100f)}%",
                T("opt.fsr_sharpness.note"));
        }

        private static void DrawLanguageRow()
        {
            string[] values = HylandLocalization.ConfigLanguageValues;
            string current = HylandBoostConfig.LanguageOverride.Value;
            int idx = 0;
            if (!HylandLocalization.IsAutoOverride(current))
            {
                string norm = HylandLocalization.NormalizeCode(current);
                for (int i = 1; i < values.Length; i++)
                {
                    if (string.Equals(values[i], norm, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
            }

            string display = HylandLocalization.GetNativeName(values[idx]);
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("lang.label"), _labelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(display, _buttonStyle, FitWidth(display, _buttonStyle, 170f), GUILayout.Height(22f), GUILayout.ExpandWidth(false)))
            {
                int nextIdx = (idx + 1) % values.Length;
                HylandBoostConfig.LanguageOverride.Value = values[nextIdx];
                HylandBoostConfig.Save();
                HylandLocalization.OnConfigOverrideChanged();
                _savedFlashUntil = Time.realtimeSinceStartup + 2.0f;
            }
            GUILayout.EndHorizontal();
            DrawNote(T("lang.note"));
        }

        private static void DrawQualityTab()
        {
            Section(T("sec.urp_batching"));
            ToggleRow(T("opt.srp_batcher.label"), HylandBoostConfig.ForceSrpBatcher, T("opt.srp_batcher.note"));
            ToggleRow(T("opt.dyn_batching.label"), HylandBoostConfig.EnableDynamicBatching, T("opt.dyn_batching.note"));
            ToggleRow(T("opt.fast_srgb.label"), HylandBoostConfig.FastSrgbAndDiscardStore, T("opt.fast_srgb.note"));
            CycleIntRow(T("opt.msaa.label"), HylandBoostConfig.MsaaSamples, new[] { 1, 2, 4 },
                new[] { T("common.off"), "2x", "4x" }, T("opt.msaa.note"));
            CycleIntRow(T("opt.camera_aa.label"), HylandBoostConfig.CameraAaMode, new[] { -1, 0, 1, 2, 3 },
                new[] { T("common.default"), T("common.off"), "FXAA", "SMAA", "TAA" }, T("opt.camera_aa.note"));
            ToggleRow(T("opt.hdr.label"), HylandBoostConfig.AllowHdr, T("opt.hdr.note"));
            ToggleRow(T("opt.depth_tex.label"), HylandBoostConfig.AllowDepthTexture, T("opt.depth_tex.note"));
            ToggleRow(T("opt.opaque_tex.label"), HylandBoostConfig.AllowOpaqueTexture, T("opt.opaque_tex.note"));
            CycleIntRow(T("opt.opaque_down.label"), HylandBoostConfig.OpaqueDownsampling, new[] { 0, 1, 2, 3 },
                new[] { T("common.down_none"), T("common.down_2x_bi"), T("common.down_4x_box"), T("common.down_4x_bi") },
                T("opt.opaque_down.note"));

            Section(T("sec.geo_tex_anim"));
            SliderRow(T("opt.lod_bias.label"), HylandBoostConfig.LodBias, 0.30f, 1.50f, v => $"{v:0.00}x", T("opt.lod_bias.note"));
            CycleIntRow(T("opt.max_lod.label"), HylandBoostConfig.MaximumLodLevel, new[] { 0, 1, 2 },
                new[] { T("common.lod_0"), T("common.lod_1"), T("common.lod_2") }, T("opt.max_lod.note"));
            CycleIntRow(T("opt.tex_mip.label"), HylandBoostConfig.TextureMipmapLimit, new[] { 0, 1, 2 },
                new[] { T("common.full"), T("common.half"), T("common.quarter") }, T("opt.tex_mip.note"));
            ToggleRow(T("opt.mip_stream.label"), HylandBoostConfig.EnableMipmapStreaming, T("opt.mip_stream.note"));
            CycleIntRow(T("opt.skin_weights.label"), HylandBoostConfig.SkinWeightsQuality, new[] { 1, 2, 4 },
                new[] { T("common.bone_1"), T("common.bone_2"), T("common.bone_4") }, T("opt.skin_weights.note"));
            CycleIntRow(T("opt.aniso.label"), HylandBoostConfig.AnisotropicMode, new[] { 0, 1, 2 },
                new[] { T("common.off"), T("common.per_texture"), T("common.force_on") }, T("opt.aniso.note"));
            ToggleRow(T("opt.refl_probes.label"), HylandBoostConfig.RealtimeReflectionProbes, T("opt.refl_probes.note"));

            Section(T("sec.postfx"));
            ToggleRow(T("opt.respect_mod_fx.label"), HylandBoostConfig.RespectGameplayAndModPostFx, T("opt.respect_mod_fx.note"));
            ToggleRow(T("opt.ssao.label"), HylandBoostConfig.EnableSsao, T("opt.ssao.note"));
            ToggleRow(T("opt.godrays.label"), HylandBoostConfig.EnableGodRays, T("opt.godrays.note"));
            ToggleRow(T("opt.beautify.label"), HylandBoostConfig.EnableBeautify, T("opt.beautify.note"));
            ToggleRow(T("opt.bloom.label"), HylandBoostConfig.EnableBloom, T("opt.bloom.note"));
            ToggleRow(T("opt.dof.label"), HylandBoostConfig.EnableDepthOfField, T("opt.dof.note"));
            ToggleRow(T("opt.ca.label"), HylandBoostConfig.EnableChromaticAberration, T("opt.ca.note"));
            ToggleRow(T("opt.vignette.label"), HylandBoostConfig.EnableVignette, T("opt.vignette.note"));
        }

        private static void DrawShadowsTab()
        {
            Section(T("sec.dir_shadows"));
            ToggleRow(T("opt.main_shadows.label"), HylandBoostConfig.EnableMainShadows, T("opt.main_shadows.note"));
            CycleIntRow(T("opt.main_shad_res.label"), HylandBoostConfig.MainShadowResolution,
                new[] { 256, 512, 1024, 2048, 4096 }, new[] { "256", "512", "1024", "2048", "4096" },
                T("opt.main_shad_res.note"));
            SliderRow(T("opt.shad_dist.label"), HylandBoostConfig.ShadowDistance, 15f, 150f, v => $"{v:0}m", T("opt.shad_dist.note"));
            CycleIntRow(T("opt.shad_cascades.label"), HylandBoostConfig.ShadowCascades, new[] { 1, 2, 3, 4 }, new[] { "1", "2", "3", "4" },
                T("opt.shad_cascades.note"));
            CycleIntRow(T("opt.soft_shad.label"), HylandBoostConfig.SoftShadowQualityLevel,
                new[] { 0, 1, 2, 3 }, new[] { T("common.off_hard"), T("common.low"), T("common.medium"), T("common.high") },
                T("opt.soft_shad.note"));

            Section(T("sec.local_lights"));
            ToggleRow(T("opt.add_light_shad.label"), HylandBoostConfig.EnableAdditionalLightShadows, T("opt.add_light_shad.note"));
            CycleIntRow(T("opt.add_shad_res.label"), HylandBoostConfig.AdditionalShadowResolution,
                new[] { 256, 512, 1024, 2048 }, new[] { "256", "512", "1024", "2048" },
                T("opt.add_shad_res.note"));
            CycleIntRow(T("opt.max_add_lights.label"), HylandBoostConfig.MaxAdditionalLightsPerObject,
                new[] { 0, 1, 2, 3, 4, 6, 8 }, new[] { "0", "1", "2", "3", "4", "6", "8" },
                T("opt.max_add_lights.note"));
            SliderRow(T("opt.opt_light_scale.label"), HylandBoostConfig.OptimizedLightDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                T("opt.opt_light_scale.note"));
            SliderRow(T("opt.shad_lod_scale.label"), HylandBoostConfig.ShadowLodDistanceScale, 0.25f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                T("opt.shad_lod_scale.note"));

            Section(T("sec.small_clutter"));
            ToggleRow(T("opt.strip_small_shad.label"), HylandBoostConfig.StripSmallPropShadows, T("opt.strip_small_shad.note"));
            SliderRow(T("opt.small_shad_rad.label"), HylandBoostConfig.SmallPropShadowRadius, 0.10f, 1.50f, v => $"{v:0.00}m",
                T("opt.small_shad_rad.note"));
        }

        private static void DrawCullingTab()
        {
            Section(T("sec.instancing_culling"));
            ToggleRow(T("opt.gpu_instancing.label"), HylandBoostConfig.EnableGpuInstancingBoost, T("opt.gpu_instancing.note"));
            ToggleRow(T("opt.safe_shaders.label"), HylandBoostConfig.StrictSafeShaderInstancing, T("opt.safe_shaders.note"));
            ToggleRow(T("opt.spherical_cull.label"), HylandBoostConfig.EnableSphericalLayerCulling, T("opt.spherical_cull.note"));
            SliderRow(T("opt.far_clip.label"), HylandBoostConfig.FarClipDistance, 0f, 900f, v => v < 50f ? T("common.vanilla") : $"{v:0}m",
                T("opt.far_clip.note"));
            SliderRow(T("opt.layer_cull_scale.label"), HylandBoostConfig.LayerCullScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                T("opt.layer_cull_scale.note"));
            ToggleRow(T("opt.shadow_culler.label"), HylandBoostConfig.OptimizeShadowCasterCuller, T("opt.shadow_culler.note"));

            Section(T("sec.vlb"));
            ToggleRow(T("opt.disable_vlb.label"), HylandBoostConfig.DisableVolumetricBeams, T("opt.disable_vlb.note"));
            SliderRow(T("opt.vlb_dist.label"), HylandBoostConfig.VolumetricBeamCullDistance, 10f, 120f, v => $"{v:0}m",
                T("opt.vlb_dist.note"));
            ToggleRow(T("opt.disable_vlb_dust.label"), HylandBoostConfig.DisableVolumetricDust, T("opt.disable_vlb_dust.note"));

            Section(T("sec.entities_ui"));
            SliderRow(T("opt.avatar_cull.label"), HylandBoostConfig.AvatarCullDistanceScale, 0.35f, 1.0f, v => $"{Mathf.RoundToInt(v * 100)}%",
                T("opt.avatar_cull.note"));
            ToggleRow(T("opt.cull_animators.label"), HylandBoostConfig.CullOffscreenAnimators, T("opt.cull_animators.note"));
            SliderRow(T("opt.particle_cull.label"), HylandBoostConfig.ParticleCullDistance, 15f, 150f, v => $"{v:0}m",
                T("opt.particle_cull.note"));
            SliderRow(T("opt.canvas_cull.label"), HylandBoostConfig.WorldCanvasCullDistance, 10f, 80f, v => $"{v:0}m",
                T("opt.canvas_cull.note"));
        }

        private static void DrawCpuTab()
        {
            Section(T("sec.gc"));
            ToggleRow(T("opt.inc_gc.label"), HylandBoostConfig.OptimizeIncrementalGc, T("opt.inc_gc.note"));
            SliderRow(T("opt.inc_gc_ms.label"), HylandBoostConfig.IncrementalGcTimeSliceMs, 0.5f, 4.0f, v => $"{v:0.0} ms",
                T("opt.inc_gc_ms.note"));

            Section(T("sec.streaming"));
            CycleIntRow(T("opt.upload_slice.label"), HylandBoostConfig.AsyncUploadTimeSliceMs, new[] { 2, 3, 4, 6, 8 },
                new[] { "2 ms", "3 ms", "4 ms", "6 ms", "8 ms" }, T("opt.upload_slice.note"));
            CycleIntRow(T("opt.upload_buf.label"), HylandBoostConfig.AsyncUploadBufferMb, new[] { 4, 8, 16, 32 },
                new[] { "4 MB", "8 MB", "16 MB", "32 MB" }, T("opt.upload_buf.note"));

            Section(T("sec.physics"));
            ToggleRow(T("opt.disable_autosync.label"), HylandBoostConfig.DisableAutoSyncTransforms, T("opt.disable_autosync.note"));
            CycleFloatRow(T("opt.physics_hz.label"), HylandBoostConfig.PhysicsTickRateHz,
                new[] { 0f, 50f, 40f, 30f }, new[] { T("common.vanilla"), "50 Hz", "40 Hz", "30 Hz" },
                T("opt.physics_hz.note"));
        }

        private static void DrawProfilerTab()
        {
            Section(T("sec.live_perf"));
            InfoRow(T("prof.gpu"), $"{SystemInfo.graphicsDeviceName} ({ModCompat.GpuVendorName}, {ModCompat.GpuVramMb} MB)");
            InfoRow(T("prof.pipeline"), UrpRendererOptimizer.ActiveRendererSummary);
            InfoRow(T("prof.fps_low"), $"{PerformanceMonitor.AverageFps:0.0} FPS / {PerformanceMonitor.OnePercentLowFps:0.0} FPS ({PerformanceMonitor.FrameTimeMs:0.00} ms)");
            InfoRow(T("prof.mod_overhead"), $"{PerformanceMonitor.ModTickMs:0.000} ms");
            InfoRow(T("prof.heap_gc"), $"{PerformanceMonitor.ManagedHeapMb:0.0} MB (GC 0/1/2: {PerformanceMonitor.GcGen0Count}/{PerformanceMonitor.GcGen1Count}/{PerformanceMonitor.GcGen2Count})");
            InfoRow(T("prof.game_locale"), $"{HylandLocalization.GetNativeName(HylandLocalization.CurrentCode)} ({HylandLocalization.CurrentCode}) | {HylandLocalization.DetectedGameLocaleCode}");

            Section(T("sec.opt_impact"));
            InfoRow(T("prof.urp_tuned"), $"{UrpRendererOptimizer.LastTunedUrpAssetCount}");
            InfoRow(T("prof.mats_instanced"), F("prof.mats_instanced_val", BatchingAndInstancingOptimizer.InstancedMaterialsBoosted, BatchingAndInstancingOptimizer.ScannedRendererCount));
            InfoRow(T("prof.small_shad"), $"{BatchingAndInstancingOptimizer.SmallPropShadowsStripped}");
            InfoRow(T("prof.opt_lights"), $"{SmartCullingOptimizer.OptimizedLightsTuned}");
            InfoRow(T("prof.shadow_culler"), F("prof.shadow_culler_val", SmartCullingOptimizer.StaticShadowCastersCulled, SmartCullingOptimizer.StaticShadowCastersTotal));
            InfoRow(T("prof.vlb_dust"), F("prof.vlb_dust_val", SmartCullingOptimizer.VolumetricBeamsCulled, SmartCullingOptimizer.VolumetricDustCulled));
            InfoRow(T("prof.avatars_anims"), $"{SmartCullingOptimizer.AvatarsTuned} / {SmartCullingOptimizer.AnimatorsCulled}");
            InfoRow(T("prof.particles_canvases"), $"{SmartCullingOptimizer.ParticlesCulled} / {SmartCullingOptimizer.WorldCanvasesCulled}");
            InfoRow(T("prof.harmony"), CpuAndMemoryOptimizer.HarmonyPatched ? T("common.active_priority") : T("common.inactive"));
            InfoRow(T("prof.compat"), string.Equals(ModCompat.DetectedModsSummary, "Standalone", StringComparison.Ordinal) ? T("common.standalone") : ModCompat.DetectedModsSummary);
            InfoRow(T("prof.save_safety"), T("common.safe_zero_writes"));

            Section(T("sec.debug_log"));
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("opt.debug_log.label"), _labelStyle);
            GUILayout.FlexibleSpace();
            bool dbgOn = HylandBoostConfig.EnableDebugLog.Value;
            if (GUILayout.Button(dbgOn ? T("common.on") : T("common.off"), dbgOn ? _accentButtonStyle : _buttonStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
            {
                HylandBoostConfig.EnableDebugLog.Value = !dbgOn;
                DebugProfilerLogger.SyncEnabledState();
                HylandBoostConfig.Save();
            }
            GUILayout.EndHorizontal();

            if (HylandBoostConfig.EnableDebugLog.Value)
            {
                InfoRow(T("prof.log_path"), string.IsNullOrEmpty(DebugProfilerLogger.LogFilePath) ? "UserData/HylandBoost/debug.log" : DebugProfilerLogger.LogFilePath);
                string lastSnap = string.Equals(DebugProfilerLogger.LastSnapshotTime, "None", StringComparison.Ordinal)
                    ? T("common.none")
                    : DebugProfilerLogger.LastSnapshotTime;
                InfoRow(T("prof.snapshots"), F("prof.snapshots_val", DebugProfilerLogger.SnapshotCount, lastSnap));
                GUILayout.Space(4f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(T("prof.btn_dump"), _accentButtonStyle, FitWidth(T("prof.btn_dump"), _accentButtonStyle, 240f), GUILayout.Height(26f), GUILayout.ExpandWidth(false)))
                    DebugProfilerLogger.DumpFullProfile("MANUAL_UI");
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label($"<color=#90A4AE>{T("prof.disabled_hint")}</color>", _labelStyle);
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
            GUILayout.Label(label, _labelStyle, GUILayout.Width(275f));
            GUILayout.Label($"<b>{value}</b>", _valueStyle);
            GUILayout.EndHorizontal();
        }

        private static void ToggleRow(string label, MelonLoader.MelonPreferences_Entry<bool> entry, string note = null)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            bool cur = entry.Value;
            if (GUILayout.Button(cur ? T("common.on") : T("common.off"), cur ? _accentButtonStyle : _buttonStyle, GUILayout.Width(76f), GUILayout.Height(22f)))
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
            GUILayout.Label(label, _labelStyle, GUILayout.ExpandWidth(true));
            float cur = entry.Value;
            float next = GUILayout.HorizontalSlider(cur, min, max, GUILayout.Width(190f));
            GUILayout.Label(fmt(next), _valueStyle, GUILayout.Width(80f));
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
            string disp = idx >= 0 ? names[idx] : entry.Value.ToString(CultureInfo.InvariantCulture);
            if (GUILayout.Button(disp, _buttonStyle, FitWidth(disp, _buttonStyle, 145f), GUILayout.Height(22f), GUILayout.ExpandWidth(false)))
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
            if (GUILayout.Button(names[idx], _buttonStyle, FitWidth(names[idx], _buttonStyle, 145f), GUILayout.Height(22f), GUILayout.ExpandWidth(false)))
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
            QueueApplyAndSave();
        }

        public static void QueueApplyAndSave()
        {
            _pendingAutoSave = true;
            _autoSaveDueTime = Time.realtimeSinceStartup + 0.35f;
        }

        private static Font GetDynamicFontForScript(LocaleScript script)
        {
            if (_scriptFonts.TryGetValue(script, out Font cached) && UnitySafe.IsAlive(cached))
                return cached;

            try
            {
                if (_installedOsFonts == null)
                {
                    _installedOsFonts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var osNames = Font.GetOSInstalledFontNames();
                    if (osNames != null)
                    {
                        for (int i = 0; i < osNames.Length; i++)
                        {
                            if (!string.IsNullOrEmpty(osNames[i]))
                                _installedOsFonts.Add(osNames[i]);
                        }
                    }
                }

                string[] candidates = script switch
                {
                    LocaleScript.Japanese => new[]
                    {
                        "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS UI Gothic",
                        "Noto Sans CJK JP", "Microsoft YaHei UI", "Segoe UI", "Noto Sans", "Arial"
                    },
                    LocaleScript.ChineseSimplified => new[]
                    {
                        "Microsoft YaHei UI", "Microsoft YaHei", "DengXian", "SimHei",
                        "Noto Sans CJK SC", "Yu Gothic UI", "Segoe UI", "Noto Sans", "Arial"
                    },
                    _ => new[]
                    {
                        "Segoe UI", "Noto Sans", "Liberation Sans", "DejaVu Sans", "Arial", "Tahoma"
                    }
                };

                var matched = new List<string>(candidates.Length);
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (_installedOsFonts.Contains(candidates[i]))
                        matched.Add(candidates[i]);
                }

                if (matched.Count > 0)
                {
                    var il2Arr = new Il2CppStringArray(matched.Count);
                    for (int i = 0; i < matched.Count; i++)
                        il2Arr[i] = matched[i];

                    var font = Font.CreateDynamicFontFromOSFont(il2Arr, 14);
                    if (UnitySafe.IsAlive(font))
                    {
                        font.hideFlags = HideFlags.HideAndDontSave;
                        _scriptFonts[script] = font;
                        return font;
                    }
                }
            }
            catch { }

            return null;
        }

        private static void ApplyFontToStyles(Font font)
        {
            if (_headerStyle != null) _headerStyle.font = font;
            if (_subHeaderStyle != null) _subHeaderStyle.font = font;
            if (_labelStyle != null) _labelStyle.font = font;
            if (_noteStyle != null) _noteStyle.font = font;
            if (_valueStyle != null) _valueStyle.font = font;
            if (_badgeStyle != null) _badgeStyle.font = font;
            if (_buttonStyle != null) _buttonStyle.font = font;
            if (_accentButtonStyle != null) _accentButtonStyle.font = font;
            if (_tabStyle != null) _tabStyle.font = font;
            if (_tabActiveStyle != null) _tabActiveStyle.font = font;
            if (_hudTextStyle != null) _hudTextStyle.font = font;
        }

        private static void EnsureStyles()
        {
            LocaleScript targetScript = HylandLocalization.CurrentScript;

            if (_stylesReady && UnitySafe.IsAlive(_bgDark))
            {
                if (_stylesScript != targetScript)
                {
                    _stylesScript = targetScript;
                    ApplyFontToStyles(GetDynamicFontForScript(targetScript));
                    _nextHudTextRefresh = 0f;
                }
                return;
            }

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
                wordWrap = true,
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
                richText = true,
                padding = new RectOffset(8, 8, 2, 2)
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

            _stylesScript = targetScript;
            ApplyFontToStyles(GetDynamicFontForScript(targetScript));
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
