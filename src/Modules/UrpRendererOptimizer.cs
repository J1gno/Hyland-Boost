using System;
using System.Collections.Generic;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.FX;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ShadowResolution = UnityEngine.Rendering.Universal.ShadowResolution;
using UnityGraphicsSettings = UnityEngine.Rendering.GraphicsSettings;

namespace HylandBoost.Modules
{
    public static class UrpRendererOptimizer
    {
        public static int LastTunedUrpAssetCount { get; private set; }
        public static string ActiveRendererSummary { get; private set; } = "Initializing...";

        public static void ApplyAll()
        {
            EngineStateBackup.CaptureQualityIfNeeded();

            if (!ModCompat.IsModActive)
            {
                RestoreVanilla();
                return;
            }

            try
            {
                ApplyUrpAssets();
                ApplyQualityAndDisplay();
                ApplyCameras();
                ApplyPostProcessingAndFeatures();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:URP] Apply error: {ex.Message}");
            }
        }

        private static IEnumerable<UniversalRenderPipelineAsset> EnumerateUrpAssets()
        {
            var seen = new HashSet<int>();
            var list = new List<UniversalRenderPipelineAsset>();

            void TryAdd(RenderPipelineAsset rpa)
            {
                if (!UnitySafe.IsAlive(rpa)) return;
                var urp = rpa.TryCast<UniversalRenderPipelineAsset>();
                if (UnitySafe.IsAlive(urp) && seen.Add(urp.GetInstanceID()))
                    list.Add(urp);
            }

            TryAdd(UnityGraphicsSettings.currentRenderPipeline);
            TryAdd(UnityGraphicsSettings.renderPipelineAsset);
            TryAdd(UnityGraphicsSettings.defaultRenderPipeline);
            TryAdd(QualitySettings.renderPipeline);

            try
            {
                var all = UnityGraphicsSettings.allConfiguredRenderPipelines;
                if (all != null)
                {
                    for (int i = 0; i < all.Length; i++)
                        TryAdd(all[i]);
                }
            }
            catch { }

            try
            {
                if (Settings.InstanceExists && UnitySafe.IsAlive(Settings.Instance) && Settings.Instance._urpAssets != null)
                {
                    var arr = Settings.Instance._urpAssets;
                    for (int i = 0; i < arr.Length; i++)
                        TryAdd(arr[i]);
                }
            }
            catch { }

            return list;
        }

        private static void ApplyUrpAssets()
        {
            if (HylandBoostConfig.ForceSrpBatcher.Value)
                UnityGraphicsSettings.useScriptableRenderPipelineBatching = true;

            UnityGraphicsSettings.cameraRelativeLightCulling = true;
            UnityGraphicsSettings.cameraRelativeShadowCulling = true;

            int count = 0;
            foreach (var urp in EnumerateUrpAssets())
            {
                EngineStateBackup.CaptureUrpIfNeeded(urp);
                count++;

                urp.useSRPBatcher = HylandBoostConfig.ForceSrpBatcher.Value;
                urp.supportsDynamicBatching = HylandBoostConfig.EnableDynamicBatching.Value;

                if (HylandBoostConfig.FastSrgbAndDiscardStore.Value)
                {
                    urp.m_UseFastSRGBLinearConversion = true;
                    // On desktop NVIDIA/AMD/Intel D3D11 drivers, Auto is safer and avoids
                    // unnecessary store/clear resolves compared to Discard (which targets mobile TBDR GPUs).
                    urp.storeActionsOptimization = ModCompat.IsNvidiaGpu
                        ? StoreActionsOptimization.Auto
                        : StoreActionsOptimization.Discard;
                }

                // Render scale + AMD FSR 1.0 upscaling
                float scale = Mathf.Clamp(HylandBoostConfig.RenderScale.Value, 0.50f, 1.00f);
                urp.renderScale = scale;
                if (scale < 0.999f && HylandBoostConfig.UseFsrUpscaling.Value)
                {
                    urp.upscalingFilter = UpscalingFilterSelection.FSR;
                    urp.fsrOverrideSharpness = true;
                    urp.fsrSharpness = Mathf.Clamp01(HylandBoostConfig.FsrSharpness.Value);
                }
                else
                {
                    urp.upscalingFilter = UpscalingFilterSelection.Auto;
                }

                // Buffers & MSAA
                int msaa = HylandBoostConfig.MsaaSamples.Value;
                urp.msaaSampleCount = (msaa == 4 || msaa == 2) ? msaa : 1;
                urp.supportsHDR = HylandBoostConfig.AllowHdr.Value;
                urp.supportsCameraDepthTexture = HylandBoostConfig.AllowDepthTexture.Value;
                urp.supportsCameraOpaqueTexture = HylandBoostConfig.AllowOpaqueTexture.Value;
                urp.m_OpaqueDownsampling = (Downsampling)Mathf.Clamp(HylandBoostConfig.OpaqueDownsampling.Value, 0, 3);

                // Shadows & Lights
                urp.m_MainLightShadowsSupported = HylandBoostConfig.EnableMainShadows.Value;
                urp.m_MainLightShadowmapResolution = ToShadowResolution(HylandBoostConfig.MainShadowResolution.Value);
                urp.shadowDistance = HylandBoostConfig.EnableMainShadows.Value
                    ? Mathf.Clamp(HylandBoostConfig.ShadowDistance.Value, 10f, 200f)
                    : 0f;
                urp.shadowCascadeCount = Mathf.Clamp(HylandBoostConfig.ShadowCascades.Value, 1, 4);

                int softQ = Mathf.Clamp(HylandBoostConfig.SoftShadowQualityLevel.Value, 0, 3);
                urp.m_SoftShadowsSupported = softQ > 0;
                urp.m_SoftShadowQuality = softQ switch
                {
                    1 => SoftShadowQuality.Low,
                    2 => SoftShadowQuality.Medium,
                    3 => SoftShadowQuality.High,
                    _ => SoftShadowQuality.Low
                };

                urp.m_AdditionalLightShadowsSupported = HylandBoostConfig.EnableAdditionalLightShadows.Value;
                urp.m_AdditionalLightsShadowmapResolution = ToShadowResolution(HylandBoostConfig.AdditionalShadowResolution.Value);
                int maxAddLights = Mathf.Clamp(HylandBoostConfig.MaxAdditionalLightsPerObject.Value, 0, 8);
                urp.maxAdditionalLightsCount = maxAddLights;
                urp.m_AdditionalLightsRenderingMode = maxAddLights == 0
                    ? LightRenderingMode.Disabled
                    : LightRenderingMode.PerPixel;
            }

            LastTunedUrpAssetCount = count;
            string upscaleTag = HylandBoostConfig.RenderScale.Value < 0.999f && HylandBoostConfig.UseFsrUpscaling.Value
                ? $"FSR {Mathf.RoundToInt(HylandBoostConfig.RenderScale.Value * 100)}%"
                : $"{Mathf.RoundToInt(HylandBoostConfig.RenderScale.Value * 100)}%";
            ActiveRendererSummary = $"URP ({count}) | {upscaleTag} | Shad {(HylandBoostConfig.EnableMainShadows.Value ? HylandBoostConfig.MainShadowResolution.Value + "px" : "Off")}";
        }

        private static void ApplyQualityAndDisplay()
        {
            QualitySettings.lodBias = Mathf.Clamp(HylandBoostConfig.LodBias.Value, 0.25f, 2.0f);
            QualitySettings.maximumLODLevel = Mathf.Clamp(HylandBoostConfig.MaximumLodLevel.Value, 0, 3);
            QualitySettings.globalTextureMipmapLimit = Mathf.Clamp(HylandBoostConfig.TextureMipmapLimit.Value, 0, 3);
            QualitySettings.streamingMipmapsActive = HylandBoostConfig.EnableMipmapStreaming.Value;

            QualitySettings.skinWeights = HylandBoostConfig.SkinWeightsQuality.Value switch
            {
                1 => SkinWeights.OneBone,
                2 => SkinWeights.TwoBones,
                _ => SkinWeights.FourBones
            };

            QualitySettings.anisotropicFiltering = (AnisotropicFiltering)Mathf.Clamp(HylandBoostConfig.AnisotropicMode.Value, 0, 2);
            QualitySettings.realtimeReflectionProbes = HylandBoostConfig.RealtimeReflectionProbes.Value;
            QualitySettings.particleRaycastBudget = HylandBoostConfig.LodBias.Value < 0.65f ? 16 : 64;

            if (HylandBoostConfig.VSyncMode.Value >= 0)
                QualitySettings.vSyncCount = Mathf.Clamp(HylandBoostConfig.VSyncMode.Value, 0, 2);

            if (HylandBoostConfig.TargetFps.Value >= 0)
                Application.targetFrameRate = HylandBoostConfig.TargetFps.Value == 0 ? -1 : HylandBoostConfig.TargetFps.Value;
        }

        public static void ApplyCameras()
        {
            var cameras = Camera.allCameras;
            if (cameras == null) return;

            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];
                if (!ModCompat.IsPrimaryScreenCamera(cam)) continue;

                cam.allowHDR = HylandBoostConfig.AllowHdr.Value;
                // Avoid redundant MSAA depth resolves on NVIDIA/AMD D3D11 when post-AA is active
                cam.allowMSAA = HylandBoostConfig.MsaaSamples.Value > 1;
                cam.useOcclusionCulling = true;

                var uac = cam.GetComponent<UniversalAdditionalCameraData>();
                if (!UnitySafe.IsAlive(uac)) continue;

                uac.renderShadows = HylandBoostConfig.EnableMainShadows.Value || HylandBoostConfig.EnableAdditionalLightShadows.Value;

                if (HylandBoostConfig.CameraAaMode.Value >= 0)
                {
                    uac.antialiasing = HylandBoostConfig.CameraAaMode.Value switch
                    {
                        0 => AntialiasingMode.None,
                        1 => AntialiasingMode.FastApproximateAntialiasing,
                        2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                        _ => AntialiasingMode.FastApproximateAntialiasing
                    };
                }
            }
        }

        public static void ApplyPostProcessingAndFeatures()
        {
            try
            {
                if (Settings.InstanceExists && UnitySafe.IsAlive(Settings.Instance))
                {
                    if (UnitySafe.IsAlive(Settings.Instance.SSAO))
                        Settings.Instance.SSAO.SetActive(HylandBoostConfig.EnableSsao.Value);

                    if (UnitySafe.IsAlive(Settings.Instance.GodRays))
                        Settings.Instance.GodRays.SetActive(HylandBoostConfig.EnableGodRays.Value);
                }
            }
            catch { }

            try
            {
                if (PostProcessingManager.InstanceExists && UnitySafe.IsAlive(PostProcessingManager.Instance))
                {
                    var ppm = PostProcessingManager.Instance;

                    bool respectFx = HylandBoostConfig.RespectGameplayAndModPostFx.Value;
                    bool bloomHasOverride = respectFx && HasActiveSmootherOverride(ppm.BloomController);
                    bool caHasOverride = respectFx && HasActiveSmootherOverride(ppm.ChromaticAberrationController);

                    if (UnitySafe.IsAlive(ppm.beautifySettings))
                        ppm.beautifySettings.active = HylandBoostConfig.EnableBeautify.Value;

                    if (UnitySafe.IsAlive(ppm.bloom))
                        ppm.bloom.active = HylandBoostConfig.EnableBloom.Value || bloomHasOverride;

                    if (UnitySafe.IsAlive(ppm.DoF))
                        ppm.DoF.active = HylandBoostConfig.EnableDepthOfField.Value;

                    if (UnitySafe.IsAlive(ppm.chromaticAberration))
                        ppm.chromaticAberration.active = HylandBoostConfig.EnableChromaticAberration.Value || caHasOverride;

                    if (UnitySafe.IsAlive(ppm.vig))
                        ppm.vig.active = HylandBoostConfig.EnableVignette.Value;

                    if (UnitySafe.IsAlive(ppm.GodRays))
                        ppm.GodRays.active = HylandBoostConfig.EnableGodRays.Value;

                    // Also toggle SSAO / GodRays renderer features on rendererData directly if present
                    if (UnitySafe.IsAlive(ppm.rendererData) && ppm.rendererData.rendererFeatures != null)
                    {
                        var features = ppm.rendererData.rendererFeatures;
                        for (int i = 0; i < features.Count; i++)
                        {
                            var feat = features[i];
                            if (!UnitySafe.IsAlive(feat)) continue;
                            string n = feat.name ?? string.Empty;
                            if (n.IndexOf("SSAO", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                n.IndexOf("AmbientOcclusion", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                feat.SetActive(HylandBoostConfig.EnableSsao.Value);
                            }
                            else if (n.IndexOf("GodRay", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                feat.SetActive(HylandBoostConfig.EnableGodRays.Value);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        public static void RestoreVanilla()
        {
            try
            {
                foreach (var urp in EnumerateUrpAssets())
                {
                    if (!EngineStateBackup.UrpBackups.TryGetValue(urp.GetInstanceID(), out var snap))
                        continue;

                    urp.useSRPBatcher = snap.UseSrpBatcher;
                    urp.supportsDynamicBatching = snap.SupportsDynamicBatching;
                    urp.m_UseFastSRGBLinearConversion = snap.UseFastSrgb;
                    urp.storeActionsOptimization = snap.StoreActions;
                    urp.renderScale = snap.RenderScale;
                    urp.upscalingFilter = snap.UpscalingFilter;
                    urp.fsrOverrideSharpness = snap.FsrOverrideSharpness;
                    urp.fsrSharpness = snap.FsrSharpness;
                    urp.msaaSampleCount = snap.MsaaSampleCount;
                    urp.supportsHDR = snap.SupportsHdr;
                    urp.supportsCameraDepthTexture = snap.SupportsDepthTexture;
                    urp.supportsCameraOpaqueTexture = snap.SupportsOpaqueTexture;
                    urp.m_OpaqueDownsampling = snap.OpaqueDownsampling;
                    urp.m_MainLightShadowsSupported = snap.MainLightShadows;
                    urp.m_MainLightShadowmapResolution = snap.MainShadowRes;
                    urp.shadowDistance = snap.ShadowDistance;
                    urp.shadowCascadeCount = snap.ShadowCascades;
                    urp.m_SoftShadowsSupported = snap.SoftShadows;
                    urp.m_SoftShadowQuality = snap.SoftShadowQuality;
                    urp.m_AdditionalLightShadowsSupported = snap.AdditionalLightShadows;
                    urp.m_AdditionalLightsShadowmapResolution = snap.AdditionalShadowRes;
                    urp.maxAdditionalLightsCount = snap.MaxAdditionalLights;
                    urp.m_AdditionalLightsRenderingMode = snap.MaxAdditionalLights == 0
                        ? LightRenderingMode.Disabled
                        : LightRenderingMode.PerPixel;
                }

                if (EngineStateBackup.Quality.Captured)
                {
                    var q = EngineStateBackup.Quality;
                    QualitySettings.lodBias = q.LodBias;
                    QualitySettings.maximumLODLevel = q.MaximumLodLevel;
                    QualitySettings.globalTextureMipmapLimit = q.GlobalMipmapLimit;
                    QualitySettings.streamingMipmapsActive = q.StreamingMipmaps;
                    QualitySettings.skinWeights = q.SkinWeights;
                    QualitySettings.anisotropicFiltering = q.Anisotropic;
                    QualitySettings.realtimeReflectionProbes = q.RealtimeReflectionProbes;
                    QualitySettings.particleRaycastBudget = q.ParticleRaycastBudget;
                    QualitySettings.vSyncCount = q.VSyncCount;
                    Application.targetFrameRate = q.TargetFrameRate;
                    UnityGraphicsSettings.cameraRelativeLightCulling = q.CameraRelativeLightCulling;
                    UnityGraphicsSettings.cameraRelativeShadowCulling = q.CameraRelativeShadowCulling;
                }

                if (Settings.InstanceExists && UnitySafe.IsAlive(Settings.Instance))
                {
                    Settings.Instance.ReloadGraphicsSettings();
                }

                ActiveRendererSummary = "Vanilla (HylandBoost Paused)";
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:URP] Restore error: {ex.Message}");
            }
        }

        private static bool HasActiveSmootherOverride(Il2CppScheduleOne.Tools.FloatSmoother smoother)
        {
            if (smoother == null) return false;
            try
            {
                if (smoother.overrides != null && smoother.overrides.Count > 1)
                    return true;
                return smoother.CurrentValue > smoother.DefaultValue + 0.02f;
            }
            catch
            {
                return false;
            }
        }

        private static ShadowResolution ToShadowResolution(int px) => px switch
        {
            <= 256 => ShadowResolution._256,
            <= 512 => ShadowResolution._512,
            <= 1024 => ShadowResolution._1024,
            <= 2048 => ShadowResolution._2048,
            _ => ShadowResolution._4096
        };
    }
}
