using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;
using UrpShadowResolution = UnityEngine.Rendering.Universal.ShadowResolution;

namespace HylandBoost.Core
{
    public static class UnitySafe
    {
        public static bool IsAlive(UnityEngine.Object obj) => obj != null;
    }

    public sealed class UrpAssetSnapshot
    {
        public bool UseSrpBatcher;
        public bool SupportsDynamicBatching;
        public bool UseFastSrgb;
        public StoreActionsOptimization StoreActions;
        public float RenderScale;
        public UpscalingFilterSelection UpscalingFilter;
        public bool FsrOverrideSharpness;
        public float FsrSharpness;
        public int MsaaSampleCount;
        public bool SupportsHdr;
        public bool SupportsDepthTexture;
        public bool SupportsOpaqueTexture;
        public Downsampling OpaqueDownsampling;
        public bool MainLightShadows;
        public UrpShadowResolution MainShadowRes;
        public float ShadowDistance;
        public int ShadowCascades;
        public bool SoftShadows;
        public SoftShadowQuality SoftShadowQuality;
        public bool AdditionalLightShadows;
        public UrpShadowResolution AdditionalShadowRes;
        public int MaxAdditionalLights;
    }

    public sealed class QualitySnapshot
    {
        public bool Captured;
        public float LodBias;
        public int MaximumLodLevel;
        public int GlobalMipmapLimit;
        public bool StreamingMipmaps;
        public SkinWeights SkinWeights;
        public AnisotropicFiltering Anisotropic;
        public bool RealtimeReflectionProbes;
        public int ParticleRaycastBudget;
        public int AsyncUploadTimeSlice;
        public int AsyncUploadBufferSize;
        public ulong IncrementalGcNs;
        public bool CameraRelativeLightCulling;
        public bool CameraRelativeShadowCulling;
    }

    public static class EngineStateBackup
    {
        public static readonly Dictionary<int, UrpAssetSnapshot> UrpBackups = new();
        public static readonly QualitySnapshot Quality = new();
        public static readonly Dictionary<int, float> OriginalOptimizedLightDistances = new();
        public static readonly Dictionary<int, float> OriginalAvatarCullRanges = new();
        public static readonly Dictionary<int, ShadowCastingMode> OriginalShadowCastingModes = new();
        public static readonly Dictionary<int, bool> OriginalMaterialInstancing = new();
        public static readonly Dictionary<int, AnimatorCullingMode> OriginalAnimatorCulling = new();
        public static readonly Dictionary<int, float> OriginalCameraFarClips = new();

        private static readonly Dictionary<(int id, string what), (UnityEngine.Object target, Action undo)> _undo = new();

        // Stores how to undo a change to target. The first call wins, so undo must capture the value from before the change.
        public static void Remember(UnityEngine.Object target, string what, Action undo) =>
            _undo.TryAdd((target.GetInstanceID(), what), (target, undo));

        public static void Undo(UnityEngine.Object target, string what)
        {
            if (_undo.Remove((target.GetInstanceID(), what), out var entry))
                RunUndo(entry.target, entry.undo);
        }

        public static void UndoAll()
        {
            var entries = _undo.Values.ToArray();
            _undo.Clear();
            foreach (var (target, undo) in entries)
                RunUndo(target, undo);
        }

        private static void RunUndo(UnityEngine.Object target, Action undo)
        {
            if (!UnitySafe.IsAlive(target)) return;
            try { undo(); }
            catch (Exception ex) { MelonLoader.MelonLogger.Warning($"[HylandBoost] Restore error: {ex.Message}"); }
        }

        public static void CaptureQualityIfNeeded()
        {
            if (Quality.Captured) return;
            Quality.Captured = true;
            Quality.LodBias = QualitySettings.lodBias;
            Quality.MaximumLodLevel = QualitySettings.maximumLODLevel;
            Quality.GlobalMipmapLimit = QualitySettings.globalTextureMipmapLimit;
            Quality.StreamingMipmaps = QualitySettings.streamingMipmapsActive;
            Quality.SkinWeights = QualitySettings.skinWeights;
            Quality.Anisotropic = QualitySettings.anisotropicFiltering;
            Quality.RealtimeReflectionProbes = QualitySettings.realtimeReflectionProbes;
            Quality.ParticleRaycastBudget = QualitySettings.particleRaycastBudget;
            Quality.AsyncUploadTimeSlice = QualitySettings.asyncUploadTimeSlice;
            Quality.AsyncUploadBufferSize = QualitySettings.asyncUploadBufferSize;
            Quality.IncrementalGcNs = GarbageCollector.incrementalTimeSliceNanoseconds;
            Quality.CameraRelativeLightCulling = GraphicsSettings.cameraRelativeLightCulling;
            Quality.CameraRelativeShadowCulling = GraphicsSettings.cameraRelativeShadowCulling;
        }

        public static UrpAssetSnapshot CaptureUrpIfNeeded(UniversalRenderPipelineAsset asset)
        {
            if (!UnitySafe.IsAlive(asset)) return null;
            int id = asset.GetInstanceID();
            if (UrpBackups.TryGetValue(id, out var existing)) return existing;

            var snap = new UrpAssetSnapshot
            {
                UseSrpBatcher = asset.useSRPBatcher,
                SupportsDynamicBatching = asset.supportsDynamicBatching,
                UseFastSrgb = asset.useFastSRGBLinearConversion,
                StoreActions = asset.storeActionsOptimization,
                RenderScale = asset.renderScale,
                UpscalingFilter = asset.upscalingFilter,
                FsrOverrideSharpness = asset.fsrOverrideSharpness,
                FsrSharpness = asset.fsrSharpness,
                MsaaSampleCount = asset.msaaSampleCount,
                SupportsHdr = asset.supportsHDR,
                SupportsDepthTexture = asset.supportsCameraDepthTexture,
                SupportsOpaqueTexture = asset.supportsCameraOpaqueTexture,
                OpaqueDownsampling = asset.opaqueDownsampling,
                MainLightShadows = asset.m_MainLightShadowsSupported,
                MainShadowRes = asset.m_MainLightShadowmapResolution,
                ShadowDistance = asset.shadowDistance,
                ShadowCascades = asset.shadowCascadeCount,
                SoftShadows = asset.m_SoftShadowsSupported,
                SoftShadowQuality = asset.m_SoftShadowQuality,
                AdditionalLightShadows = asset.m_AdditionalLightShadowsSupported,
                AdditionalShadowRes = asset.m_AdditionalLightsShadowmapResolution,
                MaxAdditionalLights = asset.maxAdditionalLightsCount
            };
            UrpBackups[id] = snap;
            return snap;
        }

        // The Original* values stay: objects that survive a scene load would otherwise be scaled down a second time.
        public static void ForgetDestroyed()
        {
            foreach (var key in _undo.Where(e => !UnitySafe.IsAlive(e.Value.target)).Select(e => e.Key).ToArray())
                _undo.Remove(key);
        }
    }
}
