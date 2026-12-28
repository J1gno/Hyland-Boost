using System.Linq;
using MelonLoader;
using UnityEngine;

namespace HylandBoost.Config
{
    public enum HylandPreset
    {
        Custom = 0,
        Vanilla = 1,
        QualityPlus = 2,
        Balanced = 3,
        MaxFps = 4,
        Potato = 5
    }

    // Contributors: Add new MelonPreferences entries here and assign preset defaults in ApplyPreset().
    public static class HylandBoostConfig
    {
        private static MelonPreferences_Category _general;
        private static MelonPreferences_Category _renderer;
        private static MelonPreferences_Category _shadows;
        private static MelonPreferences_Category _culling;
        private static MelonPreferences_Category _cpu;

        public static MelonPreferences_Entry<bool> ModEnabled;
        public static MelonPreferences_Entry<string> LanguageOverride;
        public static MelonPreferences_Entry<string> ActivePreset;
        public static MelonPreferences_Entry<bool> ShowPerformanceHud;
        public static MelonPreferences_Entry<bool> ShowDetailedHud;
        public static MelonPreferences_Entry<bool> EnableDebugLog;
        public static MelonPreferences_Entry<string> MenuHotkey;
        public static MelonPreferences_Entry<string> HudHotkey;
        public static MelonPreferences_Entry<string> CyclePresetHotkey;
        public static MelonPreferences_Entry<int> TargetFps;
        public static MelonPreferences_Entry<int> VSyncMode;

        public static MelonPreferences_Entry<bool> ForceSrpBatcher;
        public static MelonPreferences_Entry<bool> EnableDynamicBatching;
        public static MelonPreferences_Entry<bool> FastSrgbAndDiscardStore;
        public static MelonPreferences_Entry<float> RenderScale;
        public static MelonPreferences_Entry<bool> UseFsrUpscaling;
        public static MelonPreferences_Entry<float> FsrSharpness;
        public static MelonPreferences_Entry<int> MsaaSamples;
        public static MelonPreferences_Entry<int> CameraAaMode;
        public static MelonPreferences_Entry<bool> AllowHdr;
        public static MelonPreferences_Entry<bool> AllowDepthTexture;
        public static MelonPreferences_Entry<bool> AllowOpaqueTexture;
        public static MelonPreferences_Entry<int> OpaqueDownsampling;
        public static MelonPreferences_Entry<float> LodBias;
        public static MelonPreferences_Entry<int> MaximumLodLevel;
        public static MelonPreferences_Entry<int> TextureMipmapLimit;
        public static MelonPreferences_Entry<bool> EnableMipmapStreaming;
        public static MelonPreferences_Entry<int> SkinWeightsQuality;
        public static MelonPreferences_Entry<int> AnisotropicMode;
        public static MelonPreferences_Entry<bool> RealtimeReflectionProbes;

        public static MelonPreferences_Entry<bool> RespectGameplayAndModPostFx;
        public static MelonPreferences_Entry<bool> EnableSsao;
        public static MelonPreferences_Entry<bool> EnableGodRays;
        public static MelonPreferences_Entry<bool> EnableBeautify;
        public static MelonPreferences_Entry<bool> EnableBloom;
        public static MelonPreferences_Entry<bool> EnableDepthOfField;
        public static MelonPreferences_Entry<bool> EnableChromaticAberration;
        public static MelonPreferences_Entry<bool> EnableVignette;

        public static MelonPreferences_Entry<bool> EnableMainShadows;
        public static MelonPreferences_Entry<int> MainShadowResolution;
        public static MelonPreferences_Entry<float> ShadowDistance;
        public static MelonPreferences_Entry<int> ShadowCascades;
        public static MelonPreferences_Entry<int> SoftShadowQualityLevel;
        public static MelonPreferences_Entry<bool> EnableAdditionalLightShadows;
        public static MelonPreferences_Entry<int> AdditionalShadowResolution;
        public static MelonPreferences_Entry<int> MaxAdditionalLightsPerObject;
        public static MelonPreferences_Entry<float> OptimizedLightDistanceScale;
        public static MelonPreferences_Entry<float> ShadowLodDistanceScale;
        public static MelonPreferences_Entry<bool> StripSmallPropShadows;
        public static MelonPreferences_Entry<float> SmallPropShadowRadius;

        public static MelonPreferences_Entry<bool> EnableGpuInstancingBoost;
        public static MelonPreferences_Entry<bool> StrictSafeShaderInstancing;
        public static MelonPreferences_Entry<bool> EnableSphericalLayerCulling;
        public static MelonPreferences_Entry<float> FarClipDistance;
        public static MelonPreferences_Entry<float> LayerCullScale;
        public static MelonPreferences_Entry<bool> OptimizeShadowCasterCuller;
        public static MelonPreferences_Entry<bool> DisableVolumetricBeams;
        public static MelonPreferences_Entry<float> VolumetricBeamCullDistance;
        public static MelonPreferences_Entry<bool> DisableVolumetricDust;
        public static MelonPreferences_Entry<float> AvatarCullDistanceScale;
        public static MelonPreferences_Entry<bool> CullOffscreenAnimators;
        public static MelonPreferences_Entry<float> ParticleCullDistance;
        public static MelonPreferences_Entry<float> WorldCanvasCullDistance;

        public static MelonPreferences_Entry<bool> OptimizeIncrementalGc;
        public static MelonPreferences_Entry<float> IncrementalGcTimeSliceMs;
        public static MelonPreferences_Entry<int> AsyncUploadTimeSliceMs;
        public static MelonPreferences_Entry<int> AsyncUploadBufferMb;
        public static MelonPreferences_Entry<bool> DisableAutoSyncTransforms;
        public static MelonPreferences_Entry<float> PhysicsTickRateHz;

        public static void Initialize()
        {
            _general = MelonPreferences.CreateCategory("HylandBoost_General", "Hyland Boost - General");
            ModEnabled = _general.CreateEntry("ModEnabled", true, "Enable Hyland Boost Optimizations");
            LanguageOverride = _general.CreateEntry("LanguageOverride", "Auto", "Language (Auto = Follow Schedule I 0.4.8 Native Language, or en/de/es/fr/it/ja/pt-BR/zh-Hans)");
            ActivePreset = _general.CreateEntry("ActivePreset", nameof(HylandPreset.Balanced), "Active Preset");
            ShowPerformanceHud = _general.CreateEntry("ShowPerformanceHud", true, "Show Live Performance HUD");
            ShowDetailedHud = _general.CreateEntry("ShowDetailedHud", false, "Show Detailed Stats in HUD");
            EnableDebugLog = _general.CreateEntry("EnableDebugLog", false, "Write Optional Debug Profile to UserData/HylandBoost/debug.log (Off by Default)");
            MenuHotkey = _general.CreateEntry("MenuHotkey", "F9", "Hyland Boost Menu Hotkey (e.g. F9, F7, None)");
            HudHotkey = _general.CreateEntry("HudHotkey", "F8", "Performance HUD Hotkey (e.g. F8, F6, None)");
            CyclePresetHotkey = _general.CreateEntry("CyclePresetHotkey", "F10", "Cycle Preset Hotkey (e.g. F10, None)");
            TargetFps = _general.CreateEntry("TargetFps", -1, "Target FPS Limit (-1 = Game/RTSS Default, 0 = Unlimited)");
            VSyncMode = _general.CreateEntry("VSyncMode", -1, "VSync (-1 = Game/RTSS Default, 0 = Off, 1 = On)");

            _renderer = MelonPreferences.CreateCategory("HylandBoost_Renderer", "Hyland Boost - Renderer & Quality");
            ForceSrpBatcher = _renderer.CreateEntry("ForceSrpBatcher", true, "Force URP SRP Batcher");
            EnableDynamicBatching = _renderer.CreateEntry("EnableDynamicBatching", true, "Enable URP Dynamic Batching");
            FastSrgbAndDiscardStore = _renderer.CreateEntry("FastSrgbAndDiscardStore", true, "Fast sRGB & Render Store Optimization");
            RenderScale = _renderer.CreateEntry("RenderScale", 1.0f, "Render Resolution Scale (0.5 - 1.0)");
            UseFsrUpscaling = _renderer.CreateEntry("UseFsrUpscaling", true, "Use FSR 1.0 Upscaling when RenderScale < 1.0");
            FsrSharpness = _renderer.CreateEntry("FsrSharpness", 0.75f, "FSR 1.0 Sharpness (0.0 - 1.0)");
            MsaaSamples = _renderer.CreateEntry("MsaaSamples", 1, "URP MSAA Samples (1 = Off, 2 = 2x, 4 = 4x)");
            CameraAaMode = _renderer.CreateEntry("CameraAaMode", 1, "Camera Anti-Aliasing (-1=Default, 0=Off, 1=FXAA, 2=SMAA, 3=TAA)");
            AllowHdr = _renderer.CreateEntry("AllowHdr", true, "URP HDR Rendering");
            AllowDepthTexture = _renderer.CreateEntry("AllowDepthTexture", true, "URP Camera Depth Texture");
            AllowOpaqueTexture = _renderer.CreateEntry("AllowOpaqueTexture", true, "URP Camera Opaque Texture");
            OpaqueDownsampling = _renderer.CreateEntry("OpaqueDownsampling", 1, "Opaque Downsampling (0=None, 1=2x, 2=4xBox, 3=4xBilinear)");
            LodBias = _renderer.CreateEntry("LodBias", 0.85f, "LOD Bias (Lower = Earlier LOD Switch)");
            MaximumLodLevel = _renderer.CreateEntry("MaximumLodLevel", 0, "Maximum LOD Level (0 = Full, 1 = Skip LOD0)");
            TextureMipmapLimit = _renderer.CreateEntry("TextureMipmapLimit", 0, "Texture Mipmap Limit (0=Full, 1=Half, 2=Quarter)");
            EnableMipmapStreaming = _renderer.CreateEntry("EnableMipmapStreaming", true, "Enable Texture Mipmap Streaming");
            SkinWeightsQuality = _renderer.CreateEntry("SkinWeightsQuality", 2, "Skinned Mesh Bones (1, 2, or 4)");
            AnisotropicMode = _renderer.CreateEntry("AnisotropicMode", 1, "Anisotropic Filtering (0=Off, 1=PerTexture, 2=Force)");
            RealtimeReflectionProbes = _renderer.CreateEntry("RealtimeReflectionProbes", false, "Realtime Reflection Probes");

            RespectGameplayAndModPostFx = _renderer.CreateEntry("RespectGameplayAndModPostFx", true, "Preserve Active Gameplay & Mod Post-FX (BlueSkyMod, Drug Visuals)");
            EnableSsao = _renderer.CreateEntry("EnableSsao", false, "Enable SSAO (Heavy GPU)");
            EnableGodRays = _renderer.CreateEntry("EnableGodRays", true, "Enable God Rays");
            EnableBeautify = _renderer.CreateEntry("EnableBeautify", true, "Enable Beautify Post-Processing");
            EnableBloom = _renderer.CreateEntry("EnableBloom", true, "Enable Bloom");
            EnableDepthOfField = _renderer.CreateEntry("EnableDepthOfField", false, "Enable Depth of Field (Off by Default)");
            EnableChromaticAberration = _renderer.CreateEntry("EnableChromaticAberration", false, "Enable Chromatic Aberration");
            EnableVignette = _renderer.CreateEntry("EnableVignette", true, "Enable Vignette");

            _shadows = MelonPreferences.CreateCategory("HylandBoost_Shadows", "Hyland Boost - Shadows & Lighting");
            EnableMainShadows = _shadows.CreateEntry("EnableMainShadows", true, "Enable Main Directional Shadows");
            MainShadowResolution = _shadows.CreateEntry("MainShadowResolution", 1024, "Main Shadow Map Resolution (256-4096)");
            ShadowDistance = _shadows.CreateEntry("ShadowDistance", 65f, "Shadow Draw Distance (m)");
            ShadowCascades = _shadows.CreateEntry("ShadowCascades", 2, "Shadow Cascades (1-4)");
            SoftShadowQualityLevel = _shadows.CreateEntry("SoftShadowQualityLevel", 1, "Soft Shadow Quality (0=Hard, 1=Low, 2=Med, 3=High)");
            EnableAdditionalLightShadows = _shadows.CreateEntry("EnableAdditionalLightShadows", true, "Enable Local Light Shadows");
            AdditionalShadowResolution = _shadows.CreateEntry("AdditionalShadowResolution", 512, "Additional Light Shadow Atlas (256-2048)");
            MaxAdditionalLightsPerObject = _shadows.CreateEntry("MaxAdditionalLightsPerObject", 4, "Max Additional Lights Per Object (0-8)");
            OptimizedLightDistanceScale = _shadows.CreateEntry("OptimizedLightDistanceScale", 0.75f, "World Light Distance Scale (0.25-1.0)");
            ShadowLodDistanceScale = _shadows.CreateEntry("ShadowLodDistanceScale", 0.75f, "Shadow LOD Distance Scale (0.25-1.0)");
            StripSmallPropShadows = _shadows.CreateEntry("StripSmallPropShadows", true, "Disable Shadow Casting on Tiny Clutter");
            SmallPropShadowRadius = _shadows.CreateEntry("SmallPropShadowRadius", 0.35f, "Small Prop Shadow Cutoff Radius (m)");

            _culling = MelonPreferences.CreateCategory("HylandBoost_Culling", "Hyland Boost - Batching & Culling");
            EnableGpuInstancingBoost = _culling.CreateEntry("EnableGpuInstancingBoost", true, "Force GPU Instancing on Eligible Materials");
            StrictSafeShaderInstancing = _culling.CreateEntry("StrictSafeShaderInstancing", true, "Mod-Safe Shader Allowlist for GPU Instancing");
            EnableSphericalLayerCulling = _culling.CreateEntry("EnableSphericalLayerCulling", true, "Use Spherical Camera Layer Culling");
            FarClipDistance = _culling.CreateEntry("FarClipDistance", 450f, "Camera Far Clip Plane (m, 0 = Vanilla)");
            LayerCullScale = _culling.CreateEntry("LayerCullScale", 0.80f, "Schedule I Layer Cull Distance Scale (0.35-1.0)");
            OptimizeShadowCasterCuller = _culling.CreateEntry("OptimizeShadowCasterCuller", true, "Optimize Schedule I ShadowCasterCuller");
            DisableVolumetricBeams = _culling.CreateEntry("DisableVolumetricBeams", false, "Disable All Volumetric Light Beams");
            VolumetricBeamCullDistance = _culling.CreateEntry("VolumetricBeamCullDistance", 45f, "Volumetric Light Beam Cull Distance (m)");
            DisableVolumetricDust = _culling.CreateEntry("DisableVolumetricDust", true, "Disable Volumetric Dust Particles");
            AvatarCullDistanceScale = _culling.CreateEntry("AvatarCullDistanceScale", 0.80f, "NPC Avatar Cull Distance Scale (0.35-1.0)");
            CullOffscreenAnimators = _culling.CreateEntry("CullOffscreenAnimators", true, "Cull Off-Screen NPC Animators");
            ParticleCullDistance = _culling.CreateEntry("ParticleCullDistance", 55f, "Particle System Cull Distance (m)");
            WorldCanvasCullDistance = _culling.CreateEntry("WorldCanvasCullDistance", 35f, "World-Space UI Canvas Cull Distance (m)");

            _cpu = MelonPreferences.CreateCategory("HylandBoost_CPU", "Hyland Boost - CPU, Physics & Memory");
            OptimizeIncrementalGc = _cpu.CreateEntry("OptimizeIncrementalGc", true, "Tune Incremental GC to Cut Frame Spikes");
            IncrementalGcTimeSliceMs = _cpu.CreateEntry("IncrementalGcTimeSliceMs", 1.5f, "Incremental GC Slice (ms)");
            AsyncUploadTimeSliceMs = _cpu.CreateEntry("AsyncUploadTimeSliceMs", 4, "Async Texture Upload Slice (ms)");
            AsyncUploadBufferMb = _cpu.CreateEntry("AsyncUploadBufferMb", 16, "Async Upload Buffer Size (MB)");
            DisableAutoSyncTransforms = _cpu.CreateEntry("DisableAutoSyncTransforms", false, "Disable Physics.autoSyncTransforms (Advanced, may affect mod teleports)");
            PhysicsTickRateHz = _cpu.CreateEntry("PhysicsTickRateHz", 0f, "Physics Tick Rate Hz (0 = Vanilla 50Hz - Mod-Safe)");
        }

        public static void ApplyPreset(HylandPreset preset)
        {
            ActivePreset.Value = preset.ToString();

            switch (preset)
            {
                case HylandPreset.Vanilla:
                    ModEnabled.Value = false;
                    break;

                case HylandPreset.QualityPlus:
                    ModEnabled.Value = true;
                    ForceSrpBatcher.Value = true;
                    EnableDynamicBatching.Value = true;
                    FastSrgbAndDiscardStore.Value = true;
                    RenderScale.Value = 1.0f;
                    UseFsrUpscaling.Value = true;
                    FsrSharpness.Value = 0.75f;
                    MsaaSamples.Value = 2;
                    CameraAaMode.Value = 2; // SMAA
                    AllowHdr.Value = true;
                    AllowDepthTexture.Value = true;
                    AllowOpaqueTexture.Value = true;
                    OpaqueDownsampling.Value = 1;
                    LodBias.Value = 1.0f;
                    MaximumLodLevel.Value = 0;
                    TextureMipmapLimit.Value = 0;
                    EnableMipmapStreaming.Value = true;
                    SkinWeightsQuality.Value = 4;
                    AnisotropicMode.Value = 1;
                    RealtimeReflectionProbes.Value = false;

                    EnableSsao.Value = true;
                    EnableGodRays.Value = true;
                    EnableBeautify.Value = true;
                    EnableBloom.Value = true;
                    EnableDepthOfField.Value = false;
                    EnableChromaticAberration.Value = false;
                    EnableVignette.Value = true;

                    EnableMainShadows.Value = true;
                    MainShadowResolution.Value = 2048;
                    ShadowDistance.Value = 90f;
                    ShadowCascades.Value = 3;
                    SoftShadowQualityLevel.Value = 2;
                    EnableAdditionalLightShadows.Value = true;
                    AdditionalShadowResolution.Value = 1024;
                    MaxAdditionalLightsPerObject.Value = 6;
                    OptimizedLightDistanceScale.Value = 0.90f;
                    ShadowLodDistanceScale.Value = 0.90f;
                    StripSmallPropShadows.Value = true;
                    SmallPropShadowRadius.Value = 0.22f;

                    EnableGpuInstancingBoost.Value = true;
                    EnableSphericalLayerCulling.Value = true;
                    FarClipDistance.Value = 600f;
                    LayerCullScale.Value = 0.95f;
                    OptimizeShadowCasterCuller.Value = true;
                    DisableVolumetricBeams.Value = false;
                    VolumetricBeamCullDistance.Value = 75f;
                    DisableVolumetricDust.Value = false;
                    AvatarCullDistanceScale.Value = 0.95f;
                    CullOffscreenAnimators.Value = true;
                    ParticleCullDistance.Value = 80f;
                    WorldCanvasCullDistance.Value = 50f;

                    OptimizeIncrementalGc.Value = true;
                    IncrementalGcTimeSliceMs.Value = 1.5f;
                    AsyncUploadTimeSliceMs.Value = 4;
                    AsyncUploadBufferMb.Value = 16;
                    DisableAutoSyncTransforms.Value = false;
                    PhysicsTickRateHz.Value = 0f;
                    break;

                case HylandPreset.Balanced:
                    ModEnabled.Value = true;
                    ForceSrpBatcher.Value = true;
                    EnableDynamicBatching.Value = true;
                    FastSrgbAndDiscardStore.Value = true;
                    RenderScale.Value = 1.0f;
                    UseFsrUpscaling.Value = true;
                    FsrSharpness.Value = 0.75f;
                    MsaaSamples.Value = 1;
                    CameraAaMode.Value = 1; // FXAA
                    AllowHdr.Value = true;
                    AllowDepthTexture.Value = true;
                    AllowOpaqueTexture.Value = true;
                    OpaqueDownsampling.Value = 1;
                    LodBias.Value = 0.85f;
                    MaximumLodLevel.Value = 0;
                    TextureMipmapLimit.Value = 0;
                    EnableMipmapStreaming.Value = true;
                    SkinWeightsQuality.Value = 2;
                    AnisotropicMode.Value = 1;
                    RealtimeReflectionProbes.Value = false;

                    EnableSsao.Value = false;
                    EnableGodRays.Value = true;
                    EnableBeautify.Value = true;
                    EnableBloom.Value = true;
                    EnableDepthOfField.Value = false;
                    EnableChromaticAberration.Value = false;
                    EnableVignette.Value = true;

                    EnableMainShadows.Value = true;
                    MainShadowResolution.Value = 1024;
                    ShadowDistance.Value = 65f;
                    ShadowCascades.Value = 2;
                    SoftShadowQualityLevel.Value = 1;
                    EnableAdditionalLightShadows.Value = true;
                    AdditionalShadowResolution.Value = 512;
                    MaxAdditionalLightsPerObject.Value = 4;
                    OptimizedLightDistanceScale.Value = 0.75f;
                    ShadowLodDistanceScale.Value = 0.75f;
                    StripSmallPropShadows.Value = true;
                    SmallPropShadowRadius.Value = 0.35f;

                    EnableGpuInstancingBoost.Value = true;
                    EnableSphericalLayerCulling.Value = true;
                    FarClipDistance.Value = 450f;
                    LayerCullScale.Value = 0.80f;
                    OptimizeShadowCasterCuller.Value = true;
                    DisableVolumetricBeams.Value = false;
                    VolumetricBeamCullDistance.Value = 45f;
                    DisableVolumetricDust.Value = true;
                    AvatarCullDistanceScale.Value = 0.80f;
                    CullOffscreenAnimators.Value = true;
                    ParticleCullDistance.Value = 55f;
                    WorldCanvasCullDistance.Value = 35f;

                    OptimizeIncrementalGc.Value = true;
                    IncrementalGcTimeSliceMs.Value = 1.5f;
                    AsyncUploadTimeSliceMs.Value = 4;
                    AsyncUploadBufferMb.Value = 16;
                    DisableAutoSyncTransforms.Value = false;
                    PhysicsTickRateHz.Value = 0f;
                    break;

                case HylandPreset.MaxFps:
                    ModEnabled.Value = true;
                    ForceSrpBatcher.Value = true;
                    EnableDynamicBatching.Value = true;
                    FastSrgbAndDiscardStore.Value = true;
                    RenderScale.Value = 0.90f;
                    UseFsrUpscaling.Value = true;
                    FsrSharpness.Value = 0.78f;
                    MsaaSamples.Value = 1;
                    CameraAaMode.Value = 1; // FXAA
                    AllowHdr.Value = true;
                    AllowDepthTexture.Value = true;
                    AllowOpaqueTexture.Value = true;
                    OpaqueDownsampling.Value = 1; // 2x Bilinear (keeps glass/water intact)
                    LodBias.Value = 0.78f;
                    MaximumLodLevel.Value = 0;
                    TextureMipmapLimit.Value = 0;
                    EnableMipmapStreaming.Value = true;
                    SkinWeightsQuality.Value = 2;
                    AnisotropicMode.Value = 1;
                    RealtimeReflectionProbes.Value = false;

                    EnableSsao.Value = false;
                    EnableGodRays.Value = false;
                    EnableBeautify.Value = false;
                    EnableBloom.Value = true;
                    EnableDepthOfField.Value = false;
                    EnableChromaticAberration.Value = false;
                    EnableVignette.Value = true;

                    EnableMainShadows.Value = true;
                    MainShadowResolution.Value = 1024;
                    ShadowDistance.Value = 50f;
                    ShadowCascades.Value = 2;
                    SoftShadowQualityLevel.Value = 1;
                    EnableAdditionalLightShadows.Value = false;
                    AdditionalShadowResolution.Value = 256;
                    MaxAdditionalLightsPerObject.Value = 3;
                    OptimizedLightDistanceScale.Value = 0.65f;
                    ShadowLodDistanceScale.Value = 0.60f;
                    StripSmallPropShadows.Value = true;
                    SmallPropShadowRadius.Value = 0.50f;

                    EnableGpuInstancingBoost.Value = true;
                    EnableSphericalLayerCulling.Value = true;
                    FarClipDistance.Value = 360f;
                    LayerCullScale.Value = 0.70f;
                    OptimizeShadowCasterCuller.Value = true;
                    DisableVolumetricBeams.Value = false;
                    VolumetricBeamCullDistance.Value = 30f;
                    DisableVolumetricDust.Value = true;
                    AvatarCullDistanceScale.Value = 0.72f;
                    CullOffscreenAnimators.Value = true;
                    ParticleCullDistance.Value = 45f;
                    WorldCanvasCullDistance.Value = 28f;

                    OptimizeIncrementalGc.Value = true;
                    IncrementalGcTimeSliceMs.Value = 1.0f;
                    AsyncUploadTimeSliceMs.Value = 3;
                    AsyncUploadBufferMb.Value = 16;
                    DisableAutoSyncTransforms.Value = false;
                    PhysicsTickRateHz.Value = 0f;
                    break;

                case HylandPreset.Potato:
                    ModEnabled.Value = true;
                    ForceSrpBatcher.Value = true;
                    EnableDynamicBatching.Value = true;
                    FastSrgbAndDiscardStore.Value = true;
                    RenderScale.Value = 0.80f;
                    UseFsrUpscaling.Value = true;
                    FsrSharpness.Value = 0.82f;
                    MsaaSamples.Value = 1;
                    CameraAaMode.Value = 1; // FXAA prevents jagged edges
                    AllowHdr.Value = true;
                    AllowDepthTexture.Value = true; // Required for fog/water/outlines
                    AllowOpaqueTexture.Value = true; // Required for glass/transparent shaders
                    OpaqueDownsampling.Value = 2; // 4x Box (very cheap, keeps glass intact)
                    LodBias.Value = 0.65f;
                    MaximumLodLevel.Value = 0; // Keep close-up geometry crisp
                    TextureMipmapLimit.Value = 0; // Keep full sharp textures
                    EnableMipmapStreaming.Value = true;
                    SkinWeightsQuality.Value = 2; // Avoids 1-bone NPC deformation
                    AnisotropicMode.Value = 1; // Avoids blurry ground textures
                    RealtimeReflectionProbes.Value = false;

                    EnableSsao.Value = false;
                    EnableGodRays.Value = false;
                    EnableBeautify.Value = false;
                    EnableBloom.Value = false;
                    EnableDepthOfField.Value = false;
                    EnableChromaticAberration.Value = false;
                    EnableVignette.Value = true;

                    EnableMainShadows.Value = true; // Lightweight sun shadows prevent flat floating look
                    MainShadowResolution.Value = 512;
                    ShadowDistance.Value = 35f;
                    ShadowCascades.Value = 1;
                    SoftShadowQualityLevel.Value = 0;
                    EnableAdditionalLightShadows.Value = false;
                    AdditionalShadowResolution.Value = 256;
                    MaxAdditionalLightsPerObject.Value = 2;
                    OptimizedLightDistanceScale.Value = 0.50f;
                    ShadowLodDistanceScale.Value = 0.45f;
                    StripSmallPropShadows.Value = true;
                    SmallPropShadowRadius.Value = 0.75f;

                    EnableGpuInstancingBoost.Value = true;
                    EnableSphericalLayerCulling.Value = true;
                    FarClipDistance.Value = 260f;
                    LayerCullScale.Value = 0.55f;
                    OptimizeShadowCasterCuller.Value = true;
                    DisableVolumetricBeams.Value = true;
                    VolumetricBeamCullDistance.Value = 20f;
                    DisableVolumetricDust.Value = true;
                    AvatarCullDistanceScale.Value = 0.60f;
                    CullOffscreenAnimators.Value = true;
                    ParticleCullDistance.Value = 30f;
                    WorldCanvasCullDistance.Value = 22f;

                    OptimizeIncrementalGc.Value = true;
                    IncrementalGcTimeSliceMs.Value = 1.0f;
                    AsyncUploadTimeSliceMs.Value = 2;
                    AsyncUploadBufferMb.Value = 8;
                    DisableAutoSyncTransforms.Value = false;
                    PhysicsTickRateHz.Value = 0f;
                    break;
            }

            Save();
        }

        public static void ResetToDefaults()
        {
            LanguageOverride.Value = "Auto";
            ShowPerformanceHud.Value = true;
            ShowDetailedHud.Value = false;
            EnableDebugLog.Value = false;
            MenuHotkey.Value = "F9";
            HudHotkey.Value = "F8";
            CyclePresetHotkey.Value = "F10";
            TargetFps.Value = -1;
            VSyncMode.Value = -1;
            RespectGameplayAndModPostFx.Value = true;
            StrictSafeShaderInstancing.Value = true;
            ApplyPreset(HylandPreset.Balanced);
        }

        private static string _appliedValues;
        private static string _appliedPreset;

        private static string CurrentValues() => string.Join("|",
            new[] { _general, _renderer, _shadows, _culling, _cpu }.SelectMany(c => c.Entries).Select(e => e.BoxedValue));

        public static bool ChangedSinceApplied => CurrentValues() != _appliedValues;

        public static void MarkApplied()
        {
            _appliedValues = CurrentValues();
            _appliedPreset = ActivePreset.Value;
        }

        // Another settings menu only writes the preset's name; load its values too.
        public static void ApplyExternallyChosenPreset()
        {
            if (_appliedPreset != null && ActivePreset.Value != _appliedPreset &&
                System.Enum.TryParse<HylandPreset>(ActivePreset.Value, true, out var preset) &&
                System.Enum.IsDefined(preset) && preset != HylandPreset.Custom)
                ApplyPreset(preset);
        }

        public static bool IsSavingInternally { get; private set; }

        public static void Save()
        {
            try
            {
                IsSavingInternally = true;
                MelonPreferences.Save();
            }
            finally
            {
                IsSavingInternally = false;
            }
        }
    }
}
