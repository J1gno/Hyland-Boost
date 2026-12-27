using System;
using System.Collections.Generic;
using System.Globalization;
using Il2CppScheduleOne.DevUtilities;
using HylandBoost.Config;
using MelonLoader;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace HylandBoost.Localization
{
    public enum LocaleScript
    {
        Latin = 0,
        Japanese = 1,
        ChineseSimplified = 2
    }

    public readonly struct LocaleDescriptor
    {
        public readonly string Code;
        public readonly string NativeName;
        public readonly string EnglishName;
        public readonly LocaleScript Script;

        public LocaleDescriptor(string code, string nativeName, string englishName, LocaleScript script)
        {
            Code = code;
            NativeName = nativeName;
            EnglishName = englishName;
            Script = script;
        }
    }

    // Native Schedule I 0.4.8 localization bridge (Unity.Localization + DisplaySettings.LocaleID).
    // Automatically tracks all 8 native Schedule I locales in real time, with an optional user override.
    public static class HylandLocalization
    {
        public const string AutoCode = "Auto";

        // Exact 8 native locales shipped in Schedule I 0.4.8.
        public static readonly LocaleDescriptor[] SupportedLocales =
        {
            new("en", "English", "English", LocaleScript.Latin),
            new("de", "Deutsch", "German", LocaleScript.Latin),
            new("es", "Español", "Spanish", LocaleScript.Latin),
            new("fr", "Français", "French", LocaleScript.Latin),
            new("it", "Italiano", "Italian", LocaleScript.Latin),
            new("ja", "日本語", "Japanese", LocaleScript.Japanese),
            new("pt-BR", "Português (Brasil)", "Portuguese (Brazil)", LocaleScript.Latin),
            new("zh-Hans", "简体中文", "Chinese (Simplified)", LocaleScript.ChineseSimplified)
        };

        public static readonly string[] ConfigLanguageValues =
        {
            AutoCode, "en", "de", "es", "fr", "it", "ja", "pt-BR", "zh-Hans"
        };

        public static string CurrentCode { get; private set; } = "en";
        public static string DetectedGameLocaleCode { get; private set; } = "en";
        public static bool IsUnityLocalizationAttached { get; private set; }
        public static LocaleScript CurrentScript => GetScriptForCode(CurrentCode);
        public static bool IsCjk => CurrentScript != LocaleScript.Latin;

        public static event Action<string> OnLanguageChanged;

        // Keep strong references to delegates passed to IL2CPP so GC never collects them.
        private static Action<Locale> _managedLocaleHandler;
        private static Il2CppSystem.Action<Locale> _il2cppLocaleHandler;
        private static float _nextAttachOrPollTime;
        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            DetectedGameLocaleCode = MapSystemLanguage(Application.systemLanguage);
            TryAttachUnityLocalization();
            SyncFromGame(silent: true);
        }

        public static void Shutdown()
        {
            DetachUnityLocalization();
            _initialized = false;
        }

        public static void Tick()
        {
            if (!_initialized) return;

            float now = Time.realtimeSinceStartup;
            if (now < _nextAttachOrPollTime) return;

            if (!IsUnityLocalizationAttached)
            {
                _nextAttachOrPollTime = now + 1.0f;
                TryAttachUnityLocalization();
                SyncFromGame(silent: false);
            }
            else
            {
                // Lightweight safety poll every 3s in case a locale swap bypassed the event.
                _nextAttachOrPollTime = now + 3.0f;
                SyncFromGame(silent: false);
            }
        }

        public static void SyncFromGame(bool silent = false)
        {
            string detected = ReadGameLocaleCode();
            if (!string.IsNullOrEmpty(detected))
                DetectedGameLocaleCode = NormalizeCode(detected);

            ApplyEffectiveLanguage(silent);
        }

        public static void OnConfigOverrideChanged()
        {
            ApplyEffectiveLanguage(silent: false);
        }

        private static void ApplyEffectiveLanguage(bool silent)
        {
            string overrideVal = HylandBoostConfig.LanguageOverride?.Value;
            string effective = IsAutoOverride(overrideVal)
                ? DetectedGameLocaleCode
                : NormalizeCode(overrideVal);

            if (string.Equals(effective, CurrentCode, StringComparison.Ordinal))
                return;

            CurrentCode = effective;

            if (!silent)
            {
                MelonLogger.Msg($"[HylandBoost:Locale] Active language -> {CurrentCode} ({GetNativeName(CurrentCode)}, game={DetectedGameLocaleCode}, override={(IsAutoOverride(overrideVal) ? AutoCode : overrideVal)})");
            }

            try
            {
                OnLanguageChanged?.Invoke(CurrentCode);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:Locale] Listener error: {ex.Message}");
            }
        }

        private static void TryAttachUnityLocalization()
        {
            if (IsUnityLocalizationAttached) return;

            try
            {
                if (!LocalizationSettings.HasSettings)
                    return;

                _managedLocaleHandler ??= OnUnitySelectedLocaleChanged;
                _il2cppLocaleHandler ??= (Il2CppSystem.Action<Locale>)_managedLocaleHandler;

                LocalizationSettings.add_SelectedLocaleChanged(_il2cppLocaleHandler);
                IsUnityLocalizationAttached = true;

                var selected = LocalizationSettings.SelectedLocale;
                if (selected != null)
                {
                    string code = selected.Identifier.Code;
                    if (!string.IsNullOrEmpty(code))
                        DetectedGameLocaleCode = NormalizeCode(code);
                }
            }
            catch
            {
                // Unity.Localization may not be initialized yet during early boot; Tick() will retry safely.
            }
        }

        private static void DetachUnityLocalization()
        {
            if (!IsUnityLocalizationAttached) return;
            try
            {
                if (_il2cppLocaleHandler != null)
                    LocalizationSettings.remove_SelectedLocaleChanged(_il2cppLocaleHandler);
            }
            catch { }
            IsUnityLocalizationAttached = false;
        }

        private static void OnUnitySelectedLocaleChanged(Locale locale)
        {
            try
            {
                if (locale == null) return;
                string code = locale.Identifier.Code;
                if (string.IsNullOrEmpty(code)) return;

                DetectedGameLocaleCode = NormalizeCode(code);
                ApplyEffectiveLanguage(silent: false);
            }
            catch { }
        }

        private static string ReadGameLocaleCode()
        {
            // 1. Live Unity Localization selected locale (Schedule I 0.4.8 authoritative source).
            try
            {
                if (LocalizationSettings.HasSettings)
                {
                    var selected = LocalizationSettings.SelectedLocale;
                    if (selected != null)
                    {
                        string code = selected.Identifier.Code;
                        if (!string.IsNullOrEmpty(code))
                            return code;
                    }
                }
            }
            catch { }

            // 2. Schedule I DisplaySettings.LocaleID (persisted in Schedule I settings).
            try
            {
                if (Settings.InstanceExists && Settings.Instance != null && Settings.Instance.DisplaySettings != null)
                {
                    string localeId = Settings.Instance.DisplaySettings.LocaleID;
                    if (!string.IsNullOrEmpty(localeId))
                        return localeId;
                }
            }
            catch { }

            // 3. Fallback to OS/Unity system language.
            return DetectedGameLocaleCode;
        }

        public static bool IsAutoOverride(string value) =>
            string.IsNullOrWhiteSpace(value) ||
            value.Equals(AutoCode, StringComparison.OrdinalIgnoreCase);

        public static string NormalizeCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "en";

            string s = raw.Trim().Replace('_', '-');
            string lower = s.ToLowerInvariant();

            if (lower == "en" || lower.StartsWith("en-") || lower == "english")
                return "en";
            if (lower == "de" || lower.StartsWith("de-") || lower == "german" || lower == "deutsch")
                return "de";
            if (lower == "es" || lower.StartsWith("es-") || lower == "spanish" || lower == "español" || lower == "espanol" || lower == "latam")
                return "es";
            if (lower == "fr" || lower.StartsWith("fr-") || lower == "french" || lower == "français" || lower == "francais")
                return "fr";
            if (lower == "it" || lower.StartsWith("it-") || lower == "italian" || lower == "italiano")
                return "it";
            if (lower == "ja" || lower.StartsWith("ja-") || lower == "jp" || lower == "japanese" || lower == "日本語")
                return "ja";
            if (lower == "pt-br" || lower == "pt" || lower.StartsWith("pt-") || lower == "brazilian" || lower == "portuguese" || lower.StartsWith("português") || lower.StartsWith("portugues"))
                return "pt-BR";
            if (lower == "zh-hans" || lower == "zh-cn" || lower == "zh-sg" || lower == "zh" || lower.StartsWith("zh-") || lower == "schinese" || lower == "chinese" || lower == "简体中文")
                return "zh-Hans";

            return "en";
        }

        public static string MapSystemLanguage(SystemLanguage lang) => lang switch
        {
            SystemLanguage.German => "de",
            SystemLanguage.Spanish => "es",
            SystemLanguage.French => "fr",
            SystemLanguage.Italian => "it",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Portuguese => "pt-BR",
            SystemLanguage.Chinese => "zh-Hans",
            SystemLanguage.ChineseSimplified => "zh-Hans",
            _ => "en"
        };

        public static LocaleScript GetScriptForCode(string code)
        {
            string norm = NormalizeCode(code);
            return norm switch
            {
                "ja" => LocaleScript.Japanese,
                "zh-Hans" => LocaleScript.ChineseSimplified,
                _ => LocaleScript.Latin
            };
        }

        public static string GetNativeName(string code)
        {
            if (IsAutoOverride(code))
                return F("lang.auto_option", GetNativeName(DetectedGameLocaleCode));

            string norm = NormalizeCode(code);
            for (int i = 0; i < SupportedLocales.Length; i++)
            {
                if (string.Equals(SupportedLocales[i].Code, norm, StringComparison.Ordinal))
                    return SupportedLocales[i].NativeName;
            }
            return "English";
        }

        public static string[] BuildLanguageOptionLabels(string langCode = null)
        {
            string target = string.IsNullOrEmpty(langCode) ? CurrentCode : NormalizeCode(langCode);
            var labels = new string[ConfigLanguageValues.Length];
            labels[0] = FIn(target, "lang.auto_option", GetNativeName(DetectedGameLocaleCode));
            for (int i = 1; i < ConfigLanguageValues.Length; i++)
                labels[i] = GetNativeName(ConfigLanguageValues[i]);
            return labels;
        }

        public static string T(string key) => TIn(CurrentCode, key);

        public static string TIn(string langCode, string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            string norm = NormalizeCode(langCode);

            if (LocalizationTables.TryGet(norm, key, out string val))
                return val;

            if (!string.Equals(norm, "en", StringComparison.Ordinal) &&
                LocalizationTables.TryGet("en", key, out string fallback))
                return fallback;

            return key;
        }

        public static string F(string key, params object[] args) => FIn(CurrentCode, key, args);

        public static string FIn(string langCode, string key, params object[] args)
        {
            string template = TIn(langCode, key);
            if (args == null || args.Length == 0) return template;
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch
            {
                return template;
            }
        }

        public static string GetPresetName(HylandPreset preset, string langCode = null) =>
            GetPresetName(preset.ToString(), langCode);

        public static string GetPresetName(string presetId, string langCode = null)
        {
            string target = string.IsNullOrEmpty(langCode) ? CurrentCode : NormalizeCode(langCode);
            return (presetId ?? string.Empty).ToLowerInvariant() switch
            {
                "vanilla" => TIn(target, "preset.vanilla"),
                "qualityplus" => TIn(target, "preset.quality_plus"),
                "balanced" => TIn(target, "preset.balanced"),
                "maxfps" => TIn(target, "preset.max_fps"),
                "potato" => TIn(target, "preset.potato"),
                "custom" => TIn(target, "preset.custom"),
                _ => presetId ?? TIn(target, "preset.custom")
            };
        }

        public static string GetPresetLabelLong(string presetId, string langCode = null)
        {
            string target = string.IsNullOrEmpty(langCode) ? CurrentCode : NormalizeCode(langCode);
            return (presetId ?? string.Empty).ToLowerInvariant() switch
            {
                "vanilla" => TIn(target, "preset.vanilla_paused"),
                "qualityplus" => TIn(target, "preset.quality_plus"),
                "balanced" => TIn(target, "preset.balanced"),
                "maxfps" => TIn(target, "preset.max_fps"),
                "potato" => TIn(target, "preset.potato_clean"),
                "custom" => TIn(target, "preset.custom"),
                _ => presetId ?? TIn(target, "preset.custom")
            };
        }
    }
}
