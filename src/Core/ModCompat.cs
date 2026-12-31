using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HylandBoost.Core
{
    // Contributors: Add mod-exclusion filters, or instancing-safe shaders here.
    public static class ModCompat
    {
        private static readonly HashSet<int> _excludedInstanceIds = new();
        private static readonly HashSet<string> _externalPauseHolders = new(StringComparer.OrdinalIgnoreCase);

        public static bool DetectedModManagerPlus { get; private set; }
        public static bool DetectedPhoneModManager { get; private set; }
        public static bool DetectedRtssOverlayFix { get; private set; }
        public static bool DetectedBlueSkyMod { get; private set; }
        public static bool DetectedS1Api { get; private set; }
        public static bool DetectedNoMoreTrash { get; private set; }
        public static string DetectedCompetingOptimizer { get; private set; } = string.Empty;
        public static string DetectedModsSummary { get; private set; } = "None";

        public static string GpuVendorName { get; private set; } = "Unknown";
        public static int GpuVramMb { get; private set; }

        // Other mods that write the same URP / quality settings, compared without spaces.
        private static readonly string[] CompetingOptimizers =
        {
            "FPSBoost", "LiteOptimizer", "ScheduleOptimizer", "BarsGraphics",
            "GraphicsMOD", "GraphicsControl", "AdvancedGraphics", "LocalPerformance"
        };

        public static void DetectHardware()
        {
            try
            {
                GpuVramMb = SystemInfo.graphicsMemorySize;
                GpuVendorName = GpuVendor.Identify(SystemInfo.graphicsDeviceVendorID, SystemInfo.graphicsDeviceVendor, SystemInfo.graphicsDeviceName);
            }
            catch
            {
                GpuVendorName = "Unknown";
            }
        }

        public static bool IsModActive =>
            Config.HylandBoostConfig.ModEnabled != null &&
            Config.HylandBoostConfig.ModEnabled.Value &&
            _externalPauseHolders.Count == 0;

        public static void RegisterExcludedObject(UnityEngine.Object obj)
        {
            if (UnitySafe.IsAlive(obj))
                _excludedInstanceIds.Add(obj.GetInstanceID());
        }

        public static void UnregisterExcludedObject(UnityEngine.Object obj)
        {
            if (UnitySafe.IsAlive(obj))
                _excludedInstanceIds.Remove(obj.GetInstanceID());
        }

        public static void SetPausedByOtherMod(string modId, bool paused)
        {
            if (string.IsNullOrWhiteSpace(modId)) return;
            bool changed = paused ? _externalPauseHolders.Add(modId) : _externalPauseHolders.Remove(modId);
            if (changed)
                HylandBoostMod.ApplyAllOptimizations();
        }

        // By assembly: its melon is registered after ours, so DetectedPhoneModManager can miss it.
        public static bool PhoneModManagerLoaded =>
            Array.Exists(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name == "ModManager&PhoneApp");

        public static void DetectInstalledMods()
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var melon in MelonBase.RegisteredMelons)
                {
                    if (melon?.Info == null) continue;
                    string name = melon.Info.Name ?? string.Empty;
                    if (name.IndexOf("ModManagerPlus", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedModManagerPlus = true;
                        found.Add("ModManagerPlus");
                    }
                    else if (name.IndexOf("RTSS", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedRtssOverlayFix = true;
                        found.Add("RTSSOverlayFix");
                    }
                    else if (name.IndexOf("Blue Sky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             name.IndexOf("BlueSky", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedBlueSkyMod = true;
                        found.Add("BlueSkyMod");
                    }
                    else if (name.IndexOf("S1API", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedS1Api = true;
                        found.Add("S1API");
                    }
                    else if (name.IndexOf("Mod Manager", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             name.IndexOf("ModManagerPhone", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedPhoneModManager = true;
                        found.Add("ModManagerPhoneApp");
                    }
                    else if (name.IndexOf("NoMoreTrash", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        DetectedNoMoreTrash = true;
                        found.Add("NoMoreTrash");
                    }
                    else if (IsCompetingOptimizer($"{name} {melon.MelonAssembly?.Assembly?.GetName().Name}"))
                    {
                        DetectedCompetingOptimizer = name;
                    }
                }
            }
            catch { }

            DetectedModsSummary = found.Count > 0 ? string.Join(", ", found) : "Standalone";
            MelonLogger.Msg($"Compat: Coexistence active with {DetectedModsSummary}. Zero save-file footprint (safe to remove mid-save).");
            if (!string.IsNullOrEmpty(DetectedCompetingOptimizer))
            {
                MelonLogger.Warning($"Compat: Detected another URP/FPS optimizer mod ('{DetectedCompetingOptimizer}'). Use only one graphics/URP optimizer at a time to avoid conflicting settings.");
            }
        }

        private static bool IsCompetingOptimizer(string names)
        {
            names = names.Replace(" ", string.Empty);
            foreach (string id in CompetingOptimizers)
                if (names.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static bool IsExcluded(Component comp)
        {
            if (!UnitySafe.IsAlive(comp)) return true;
            if (_excludedInstanceIds.Contains(comp.GetInstanceID())) return true;

            var go = comp.gameObject;
            if (!UnitySafe.IsAlive(go)) return true;
            if (_excludedInstanceIds.Contains(go.GetInstanceID())) return true;

            string name = go.name ?? string.Empty;
            if (name.IndexOf("HylandBoostIgnore", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            return false;
        }

        // Contributors: Add custom camera name exclusions here to protect minimap/photo/CCTV mods.
        public static bool IsPrimaryScreenCamera(Camera cam)
        {
            if (!UnitySafe.IsAlive(cam) || IsExcluded(cam)) return false;
            if (UnitySafe.IsAlive(cam.targetTexture)) return false;

            string name = cam.gameObject.name ?? string.Empty;
            if (name.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Mugshot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Minimap", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Map", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Preview", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Portrait", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Thumbnail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Photo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Freecam", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Cutscene", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Security", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("CCTV", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Mirror", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Reflection", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("UI", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            var uac = cam.GetComponent<UniversalAdditionalCameraData>();
            if (UnitySafe.IsAlive(uac) && uac.renderType != CameraRenderType.Base)
                return false;

            return true;
        }

        // Contributors: Add custom world-space UI hierarchy exclusions here.
        public static bool IsSafeToCullWorldCanvas(Canvas canvas)
        {
            if (!UnitySafe.IsAlive(canvas) || IsExcluded(canvas)) return false;
            if (canvas.renderMode != RenderMode.WorldSpace) return false;

            var go = canvas.gameObject;
            if (go.scene.name == "DontDestroyOnLoad") return false;

            Transform cur = go.transform;
            int depth = 0;
            while (UnitySafe.IsAlive(cur) && depth < 5)
            {
                string n = cur.name ?? string.Empty;
                if (n.IndexOf("ModManager", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("S1API", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Recipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("BlueSky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Station", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Phone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("HUD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Sign", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Billboard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Shop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Screen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("TV", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Computer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Terminal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Dialog", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("HylandBoostIgnore", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;

                cur = cur.parent;
                depth++;
            }

            return true;
        }

        // Contributors: Add verified instancing-safe Schedule I shaders to the allowlist below.
        public static bool IsShaderSafeForGpuInstancing(Material mat, bool strictAllowlist)
        {
            if (!UnitySafe.IsAlive(mat)) return false;
            var shader = mat.shader;
            if (!UnitySafe.IsAlive(shader)) return false;

            string name = shader.name ?? string.Empty;
            if (name.Length == 0) return false;

            if (name.StartsWith("Hidden/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("UI/", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Skybox/", StringComparison.OrdinalIgnoreCase) ||
                name.IndexOf("Volumetric", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("TextMeshPro", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Particles", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Beautify", StringComparison.OrdinalIgnoreCase) >= 0)
                return false;

            if (!strictAllowlist)
                return true;

            return name.Equals("Universal Render Pipeline/Lit", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Universal Render Pipeline/Simple Lit", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Universal Render Pipeline/Unlit", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Universal Render Pipeline/Baked Lit", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Universal Render Pipeline/Complex Lit", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("Universal Render Pipeline/Nature/", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Shader Graphs/WorldspaceUV_New", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Shader Graphs/Triplanar", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Standard", StringComparison.OrdinalIgnoreCase);
        }
    }
}
