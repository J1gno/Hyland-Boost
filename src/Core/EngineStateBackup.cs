using System.Collections.Generic;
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
        public int VSyncCount;
        public int TargetFrameRate;
        public float FixedDeltaTime;
        public bool AutoSyncTransforms;
        public ulong IncrementalGcNs;
        public bool CameraRelativeLightCulling;
        public bool CameraRelativeShadowCulling;
    }

    public static class EngineStateBackup
    {
        public static readonly Dictionary<int, UrpAssetSnapshot> UrpBackups = new();
        public static readonly QualitySnapshot Quality = new();
        public static readonly Dictionary<int, float> OriginalOptimizedLightDistances = new();
        public static readonly Dictionary<int, (float softDist, float hardDist, bool softEnabled)> OriginalShadowLods = new();
        public static readonly Dictionary<int, float> OriginalAvatarCullRanges = new();
        public static readonly Dictionary<int, ShadowCastingMode> OriginalShadowCastingModes = new();
        public static readonly Dictionary<int, bool> OriginalMaterialInstancing = new();
        public static readonly Dictionary<int, AnimatorCullingMode> OriginalAnimatorCulling = new();
        public static readonly Dictionary<int, float> OriginalCameraFarClips = new();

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
            Quality.VSyncCount = QualitySettings.vSyncCount;
            Quality.TargetFrameRate = Application.targetFrameRate;
            Quality.FixedDeltaTime = Time.fixedDeltaTime;
            Quality.AutoSyncTransforms = Physics.autoSyncTransforms;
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

        public static void ClearSceneCaches()
        {
            OriginalOptimizedLightDistances.Clear();
            OriginalShadowLods.Clear();
            OriginalAvatarCullRanges.Clear();
            OriginalShadowCastingModes.Clear();
            OriginalAnimatorCulling.Clear();
            OriginalCameraFarClips.Clear();
        }
    }
}
