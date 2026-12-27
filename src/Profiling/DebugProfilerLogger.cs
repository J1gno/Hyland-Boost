using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Il2CppScheduleOne.AvatarFramework;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.FX;
using Il2CppScheduleOne.Lighting;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Trash;
using Il2CppVLB;
using MelonLoader;
using MelonLoader.Utils;
using HylandBoost.Config;
using HylandBoost.Core;
using HylandBoost.Modules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityGraphicsSettings = UnityEngine.Rendering.GraphicsSettings;

namespace HylandBoost.Profiling
{
    /// <summary>
    /// Writes detailed hardware, Unity ProfilerRecorder, URP pipeline, shader, lighting,
    /// entity, and frame-spike telemetry to UserData/HylandBoost/debug.log for offline bottleneck analysis.
    /// Zero save-file writes; overwritten cleanly on each game launch.
    /// </summary>
    public static class DebugProfilerLogger
    {
        public static string LogFilePath { get; private set; } = string.Empty;
        public static int SnapshotCount { get; private set; }
        public static string LastSnapshotTime { get; private set; } = "None";

        private static StreamWriter _writer;
        private static readonly object _lock = new();
        private static float _nextPeriodicSampleTime;
        private static bool _pendingSceneDump;
        private static float _pendingSceneDumpTime;
        private static string _pendingSceneName = string.Empty;

        public static void Initialize()
        {
            try
            {
                string dir = Path.Combine(MelonEnvironment.UserDataDirectory, "HylandBoost");
                Directory.CreateDirectory(dir);
                LogFilePath = Path.Combine(dir, "debug.log");

                if (!HylandBoostConfig.EnableDebugLog.Value) return;

                OpenWriter();
                WriteHeader();
                _nextPeriodicSampleTime = Time.realtimeSinceStartup + 10f;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"DebugProfilerLogger init failed: {ex.Message}");
            }
        }

        private static void OpenWriter()
        {
            lock (_lock)
            {
                if (_writer != null) return;
                if (string.IsNullOrEmpty(LogFilePath))
                {
                    string dir = Path.Combine(MelonEnvironment.UserDataDirectory, "HylandBoost");
                    Directory.CreateDirectory(dir);
                    LogFilePath = Path.Combine(dir, "debug.log");
                }
                _writer = new StreamWriter(LogFilePath, append: false, Encoding.UTF8)
                {
                    AutoFlush = true
                };
            }
        }

        public static void Shutdown()
        {
            lock (_lock)
            {
                try
                {
                    if (_writer != null)
                    {
                        _writer.WriteLine($"[{DateTime.Now:HH:mm:ss}] === SESSION END ===");
                        _writer.Flush();
                        _writer.Dispose();
                        _writer = null;
                    }
                }
                catch { }
            }
        }

        public static void OnSceneLoaded(string sceneName)
        {
            if (!HylandBoostConfig.EnableDebugLog.Value) return;
            EnsureOpen();
            WriteLine($"--- SCENE LOADED: '{sceneName}' ---");

            // Schedule a deep scene breakdown once managers & HylandBoost finish applying
            _pendingSceneName = sceneName;
            _pendingSceneDump = true;
            _pendingSceneDumpTime = Time.realtimeSinceStartup + 6.0f;
        }

        public static void OnPresetApplied(string reason)
        {
            if (!HylandBoostConfig.EnableDebugLog.Value) return;
            EnsureOpen();
            WriteLine($"*** APPLY ({reason}) | Preset={HylandBoostConfig.ActivePreset.Value} | Enabled={ModCompat.IsModActive} | {UrpRendererOptimizer.ActiveRendererSummary} ***");
            LogMetricsSample("POST-APPLY");
        }

        public static void Tick()
        {
            if (!HylandBoostConfig.EnableDebugLog.Value) return;

            float now = Time.realtimeSinceStartup;

            if (_pendingSceneDump && now >= _pendingSceneDumpTime)
            {
                _pendingSceneDump = false;
                DumpFullProfile($"SCENE:{_pendingSceneName}");
            }

            if (now >= _nextPeriodicSampleTime)
            {
                _nextPeriodicSampleTime = now + 10f;
                LogMetricsSample("SAMPLE");
            }
        }

        private static void WriteHeader()
        {
            var sb = new StringBuilder();
            sb.AppendLine("======================================================================");
            sb.AppendLine($" HYLANDBOOST FOR SCHEDULE I - DEBUG PERFORMANCE PROFILE ({DateTime.Now:yyyy-MM-dd HH:mm:ss})");
            sb.AppendLine("======================================================================");
            sb.AppendLine($"OS:          {SystemInfo.operatingSystem}");
            sb.AppendLine($"CPU:         {SystemInfo.processorType} ({SystemInfo.processorCount} logical cores @ {SystemInfo.processorFrequency} MHz)");
            sb.AppendLine($"RAM:         {SystemInfo.systemMemorySize} MB");
            sb.AppendLine($"GPU:         {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB VRAM) | API: {SystemInfo.graphicsDeviceType}");
            sb.AppendLine($"Display:     {Screen.width}x{Screen.height} | FullScreenMode: {Screen.fullScreenMode} | VSync: {QualitySettings.vSyncCount} | TargetFPS: {Application.targetFrameRate}");
            sb.AppendLine($"Unity:       {Application.unityVersion} | GameVersion: {Application.version}");
            sb.AppendLine($"Mods Compat: {ModCompat.DetectedModsSummary}");
            sb.AppendLine($"Recorders:   {PerformanceMonitor.GetRecorderValiditySummary()}");
            sb.AppendLine($"Preset:      {HylandBoostConfig.ActivePreset.Value} (ModEnabled={HylandBoostConfig.ModEnabled.Value})");
            sb.AppendLine("======================================================================");
            WriteRaw(sb.ToString());
        }

        public static void LogMetricsSample(string tag)
        {
            if (!HylandBoostConfig.EnableDebugLog.Value) return;
            EnsureOpen();

            string scene = SceneManager.GetActiveScene().name ?? "?";
            string line =
                $"[{tag}] Scene={scene} | Preset={HylandBoostConfig.ActivePreset.Value} | " +
                $"FPS={PerformanceMonitor.AverageFps:0.0} (1%Low={PerformanceMonitor.OnePercentLowFps:0.0}, Avg={PerformanceMonitor.FrameTimeMs:0.00}ms, SpikeMax={PerformanceMonitor.WindowMaxFrameMs:0.0}ms) | " +
                $"Main={PerformanceMonitor.MainThreadMs:0.00}ms Render={PerformanceMonitor.RenderThreadMs:0.00}ms ModTick={PerformanceMonitor.ModTickMs:0.000}ms | " +
                $"Draws={PerformanceMonitor.DrawCalls} SetPass={PerformanceMonitor.SetPassCalls} Batches={PerformanceMonitor.Batches} Tris={PerformanceMonitor.Triangles} ShadCast={PerformanceMonitor.ShadowCasters} | " +
                $"Mem={PerformanceMonitor.TotalMemoryMb:0}MB Heap={PerformanceMonitor.ManagedHeapMb:0}MB GC=({PerformanceMonitor.GcGen0Count}/{PerformanceMonitor.GcGen1Count}/{PerformanceMonitor.GcGen2Count}) | " +
                $"Hint={PerformanceMonitor.BottleneckHint}";

            WriteLine(line);
            PerformanceMonitor.ResetWindowSpike();
        }

        /// <summary>
        /// Captures a comprehensive deep snapshot of the current scene, URP pipeline, renderer features,
        /// top shaders, lights, shadows, volumetric beams, NPCs/avatars, physics, and culling impact.
        /// </summary>
        public static void DumpFullProfile(string trigger)
        {
            try
            {
                EnsureOpen();
                var sb = new StringBuilder(4096);
                string scene = SceneManager.GetActiveScene().name ?? "?";

                sb.AppendLine();
                sb.AppendLine($"==================== FULL PROFILE SNAPSHOT ({trigger}) @ {DateTime.Now:HH:mm:ss} ====================");
                sb.AppendLine($"Scene: {scene} | ActivePreset: {HylandBoostConfig.ActivePreset.Value} | ModEnabled: {ModCompat.IsModActive}");
                sb.AppendLine($"FPS: {PerformanceMonitor.AverageFps:0.0} | 1% Low: {PerformanceMonitor.OnePercentLowFps:0.0} | Frame: {PerformanceMonitor.FrameTimeMs:0.00}ms | WindowMaxSpike: {PerformanceMonitor.WindowMaxFrameMs:0.0}ms");
                sb.AppendLine($"Threads: Main={PerformanceMonitor.MainThreadMs:0.00}ms | Render={PerformanceMonitor.RenderThreadMs:0.00}ms | ModTick={PerformanceMonitor.ModTickMs:0.000}ms | Hint: {PerformanceMonitor.BottleneckHint}");
                sb.AppendLine($"Render Counters: Draws={PerformanceMonitor.DrawCalls} | SetPass={PerformanceMonitor.SetPassCalls} | Batches={PerformanceMonitor.Batches} | Tris={PerformanceMonitor.Triangles:N0} | ShadowCasters={PerformanceMonitor.ShadowCasters}");
                sb.AppendLine($"Memory & GC: Total={PerformanceMonitor.TotalMemoryMb:0.0}MB | ManagedHeap={PerformanceMonitor.ManagedHeapMb:0.0}MB | GC(0/1/2)={PerformanceMonitor.GcGen0Count}/{PerformanceMonitor.GcGen1Count}/{PerformanceMonitor.GcGen2Count}");

                // 1. Active URP Asset & QualitySettings
                sb.AppendLine("--- URP & QUALITY ---");
                var rpa = UnityGraphicsSettings.currentRenderPipeline;
                var urp = UnitySafe.IsAlive(rpa) ? rpa.TryCast<UniversalRenderPipelineAsset>() : null;
                if (UnitySafe.IsAlive(urp))
                {
                    sb.AppendLine($"URP Asset: '{urp.name}' | RenderScale={urp.renderScale:0.00} ({urp.upscalingFilter}) | MSAA={urp.msaaSampleCount} | HDR={urp.supportsHDR} | DepthTex={urp.supportsCameraDepthTexture} | OpaqueTex={urp.supportsCameraOpaqueTexture} ({urp.m_OpaqueDownsampling})");
                    sb.AppendLine($"URP Batching: SRPBatcher={urp.useSRPBatcher} (Global={UnityGraphicsSettings.useScriptableRenderPipelineBatching}) | DynBatch={urp.supportsDynamicBatching} | FastSRGB={urp.m_UseFastSRGBLinearConversion} | StoreOpt={urp.storeActionsOptimization}");
                    sb.AppendLine($"URP Shadows: Main={urp.m_MainLightShadowsSupported} ({urp.m_MainLightShadowmapResolution}, Dist={urp.shadowDistance:0}m, Cascades={urp.shadowCascadeCount}, Soft={urp.m_SoftShadowsSupported}/{urp.m_SoftShadowQuality}) | AddLights={urp.maxAdditionalLightsCount} (AddShad={urp.m_AdditionalLightShadowsSupported}/{urp.m_AdditionalLightsShadowmapResolution})");
                }
                sb.AppendLine($"Quality: Level={QualitySettings.GetQualityLevel()} | LODBias={QualitySettings.lodBias:0.00} | MaxLOD={QualitySettings.maximumLODLevel} | MipLimit={QualitySettings.globalTextureMipmapLimit} | MipStream={QualitySettings.streamingMipmapsActive} | SkinWeights={QualitySettings.skinWeights} | Aniso={QualitySettings.anisotropicFiltering} | VSync={QualitySettings.vSyncCount} | TargetFPS={Application.targetFrameRate} | FixedDt={Time.fixedDeltaTime:0.0000}s | AutoSyncTransforms={Physics.autoSyncTransforms}");

                // 2. Post-Processing & Renderer Features
                sb.AppendLine("--- POST-PROCESSING & RENDERER FEATURES ---");
                if (PostProcessingManager.InstanceExists && UnitySafe.IsAlive(PostProcessingManager.Instance))
                {
                    var ppm = PostProcessingManager.Instance;
                    sb.AppendLine($"Volume Components: Beautify={(UnitySafe.IsAlive(ppm.beautifySettings) ? ppm.beautifySettings.active.ToString() : "null")} | Bloom={(UnitySafe.IsAlive(ppm.bloom) ? ppm.bloom.active.ToString() : "null")} | DoF={(UnitySafe.IsAlive(ppm.DoF) ? ppm.DoF.active.ToString() : "null")} | CA={(UnitySafe.IsAlive(ppm.chromaticAberration) ? ppm.chromaticAberration.active.ToString() : "null")} | Vig={(UnitySafe.IsAlive(ppm.vig) ? ppm.vig.active.ToString() : "null")} | GodRays={(UnitySafe.IsAlive(ppm.GodRays) ? ppm.GodRays.active.ToString() : "null")}");
                    if (UnitySafe.IsAlive(ppm.rendererData) && ppm.rendererData.rendererFeatures != null)
                    {
                        var feats = new List<string>();
                        for (int i = 0; i < ppm.rendererData.rendererFeatures.Count; i++)
                        {
                            var f = ppm.rendererData.rendererFeatures[i];
                            if (UnitySafe.IsAlive(f))
                                feats.Add($"{f.name}={(f.isActive ? "ON" : "OFF")}");
                        }
                        sb.AppendLine($"RendererFeatures ({feats.Count}): {string.Join(", ", feats)}");
                    }
                }

                // 3. Cameras
                sb.AppendLine("--- CAMERAS ---");
                var cams = Camera.allCameras;
                if (cams != null)
                {
                    for (int i = 0; i < cams.Length; i++)
                    {
                        var c = cams[i];
                        if (!UnitySafe.IsAlive(c)) continue;
                        var uac = c.GetComponent<UniversalAdditionalCameraData>();
                        string rt = UnitySafe.IsAlive(c.targetTexture) ? $"RT({c.targetTexture.width}x{c.targetTexture.height})" : "Screen";
                        string aa = UnitySafe.IsAlive(uac) ? uac.antialiasing.ToString() : "?";
                        string ctype = UnitySafe.IsAlive(uac) ? uac.renderType.ToString() : "?";
                        sb.AppendLine($"  Cam '{c.name}': {ctype}/{rt} | Far={c.farClipPlane:0}m | SphericalCull={c.layerCullSpherical} | Occl={c.useOcclusionCulling} | HDR={c.allowHDR} | MSAA={c.allowMSAA} | AA={aa} | Primary={ModCompat.IsPrimaryScreenCamera(c)}");
                    }
                }

                // 4. MeshRenderers, Shadow Casters & Top Shaders
                sb.AppendLine("--- RENDERERS & TOP SHADERS ---");
                var mrs = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int mrTotal = mrs?.Length ?? 0;
                int mrEnabled = 0, mrCastShadows = 0, mrInstanced = 0, mrNonInstanced = 0;
                var shaderCounts = new Dictionary<string, (int count, int instanced)>();
                if (mrs != null)
                {
                    for (int i = 0; i < mrs.Length; i++)
                    {
                        var mr = mrs[i];
                        if (!UnitySafe.IsAlive(mr)) continue;
                        if (mr.enabled) mrEnabled++;
                        if (mr.shadowCastingMode != ShadowCastingMode.Off) mrCastShadows++;
                        var mat = mr.sharedMaterial;
                        if (UnitySafe.IsAlive(mat))
                        {
                            bool inst = mat.enableInstancing;
                            if (inst) mrInstanced++; else mrNonInstanced++;
                            string shName = UnitySafe.IsAlive(mat.shader) ? (mat.shader.name ?? "<null>") : "<null>";
                            shaderCounts.TryGetValue(shName, out var entry);
                            shaderCounts[shName] = (entry.count + 1, entry.instanced + (inst ? 1 : 0));
                        }
                    }
                }
                var smrs = UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int smrTotal = smrs?.Length ?? 0;
                int smrEnabled = 0;
                if (smrs != null)
                    for (int i = 0; i < smrs.Length; i++)
                        if (UnitySafe.IsAlive(smrs[i]) && smrs[i].enabled) smrEnabled++;

                var lods = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                sb.AppendLine($"MeshRenderers: Total={mrTotal}, Enabled={mrEnabled}, CastingShadows={mrCastShadows}, Instanced={mrInstanced}, NonInstanced={mrNonInstanced} | SkinnedMesh={smrEnabled}/{smrTotal} | LODGroups={lods?.Length ?? 0}");
                sb.AppendLine("Top Shaders (count [instanced]):");
                foreach (var kv in shaderCounts.OrderByDescending(k => k.Value.count).Take(12))
                    sb.AppendLine($"  {kv.Value.count,5} [{kv.Value.instanced,5} inst]  {kv.Key}");

                // 5. Lights, Shadows & Volumetrics
                sb.AppendLine("--- LIGHTS, SHADOWS & VOLUMETRICS ---");
                var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int lTotal = lights?.Length ?? 0, lEnabled = 0, lShadow = 0, lPoint = 0, lSpot = 0, lDir = 0;
                if (lights != null)
                {
                    for (int i = 0; i < lights.Length; i++)
                    {
                        var l = lights[i];
                        if (!UnitySafe.IsAlive(l) || !l.enabled) continue;
                        lEnabled++;
                        if (l.shadows != LightShadows.None) lShadow++;
                        if (l.type == LightType.Point) lPoint++;
                        else if (l.type == LightType.Spot) lSpot++;
                        else if (l.type == LightType.Directional) lDir++;
                    }
                }
                var optLights = UnityEngine.Object.FindObjectsByType<OptimizedLight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int olTotal = optLights?.Length ?? 0, olCulled = 0;
                if (optLights != null)
                    for (int i = 0; i < optLights.Length; i++)
                        if (UnitySafe.IsAlive(optLights[i]) && optLights[i].culled) olCulled++;

                var vlbSd = UnityEngine.Object.FindObjectsByType<VolumetricLightBeamSD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var vlbHd = UnityEngine.Object.FindObjectsByType<VolumetricLightBeamHD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var vlbDust = UnityEngine.Object.FindObjectsByType<VolumetricDustParticles>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                sb.AppendLine($"Lights: Active={lEnabled}/{lTotal} (Dir={lDir}, Point={lPoint}, Spot={lSpot}, ShadowCasting={lShadow}) | OptimizedLights: {olCulled}/{olTotal} culled");
                sb.AppendLine($"ShadowCasterCuller: {SmartCullingOptimizer.StaticShadowCastersCulled}/{SmartCullingOptimizer.StaticShadowCastersTotal} static casters culled");
                sb.AppendLine($"Volumetrics: VLB_SD={vlbSd?.Length ?? 0}, VLB_HD={vlbHd?.Length ?? 0} (Culled={SmartCullingOptimizer.VolumetricBeamsCulled}) | VLB_Dust={vlbDust?.Length ?? 0} (Culled={SmartCullingOptimizer.VolumetricDustCulled})");

                // 6. Entities, Animation, Particles, UI & Physics
                sb.AppendLine("--- ENTITIES, ANIMATION, PARTICLES, UI & PHYSICS ---");
                var anims = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int aTotal = anims?.Length ?? 0, aAlways = 0, aCull = 0;
                if (anims != null)
                {
                    for (int i = 0; i < anims.Length; i++)
                    {
                        var a = anims[i];
                        if (!UnitySafe.IsAlive(a) || !a.enabled) continue;
                        if (a.cullingMode == AnimatorCullingMode.AlwaysAnimate) aAlways++; else aCull++;
                    }
                }

                var ps = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int psTotal = ps?.Length ?? 0, psPlaying = 0;
                if (ps != null)
                    for (int i = 0; i < ps.Length; i++)
                        if (UnitySafe.IsAlive(ps[i]) && ps[i].isPlaying) psPlaying++;

                var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int cTotal = canvases?.Length ?? 0, cWorld = 0, cScreen = 0;
                if (canvases != null)
                {
                    for (int i = 0; i < canvases.Length; i++)
                    {
                        var c = canvases[i];
                        if (!UnitySafe.IsAlive(c)) continue;
                        if (c.renderMode == RenderMode.WorldSpace) cWorld++; else cScreen++;
                    }
                }

                var rbs = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int rbTotal = rbs?.Length ?? 0, rbAwake = 0;
                if (rbs != null)
                    for (int i = 0; i < rbs.Length; i++)
                        if (UnitySafe.IsAlive(rbs[i]) && !rbs[i].IsSleeping()) rbAwake++;

                int npcTotal = 0, npcVisible = 0;
                if (NPCManager.NPCRegistry != null)
                {
                    var reg = NPCManager.NPCRegistry;
                    npcTotal = reg.Count;
                    for (int i = 0; i < reg.Count; i++)
                        if (UnitySafe.IsAlive(reg[i]) && reg[i].isVisible) npcVisible++;
                }

                int trashCount = 0;
                if (TrashManager.InstanceExists && UnitySafe.IsAlive(TrashManager.Instance) && TrashManager.Instance._trashItems != null)
                    trashCount = TrashManager.Instance._trashItems.Count;

                var avatars = UnityEngine.Object.FindObjectsByType<Il2CppScheduleOne.AvatarFramework.Avatar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                int avTotal = avatars?.Length ?? 0, avCulled = 0;
                if (avatars != null)
                    for (int i = 0; i < avatars.Length; i++)
                        if (UnitySafe.IsAlive(avatars[i]) && avatars[i].IsCulled) avCulled++;

                sb.AppendLine($"NPCs: Visible={npcVisible}/{npcTotal} | Avatars: Culled={avCulled}/{avTotal} | TrashItems={trashCount}");
                sb.AppendLine($"Animators: Total={aTotal} (AlwaysAnimate={aAlways}, CulledMode={aCull}) | Rigidbodies: Awake={rbAwake}/{rbTotal}");
                sb.AppendLine($"Particles: Playing={psPlaying}/{psTotal} (ModCulled={SmartCullingOptimizer.ParticlesCulled}) | Canvases: World={cWorld}, Screen={cScreen} (ModCulled={SmartCullingOptimizer.WorldCanvasesCulled})");
                sb.AppendLine($"HylandBoost Impact: InstancedMats=+{BatchingAndInstancingOptimizer.InstancedMaterialsBoosted} | SmallShadowsStripped={BatchingAndInstancingOptimizer.SmallPropShadowsStripped}");
                sb.AppendLine("======================================================================");

                WriteRaw(sb.ToString());
                SnapshotCount++;
                LastSnapshotTime = DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex)
            {
                WriteLine($"[ERROR] DumpFullProfile failed: {ex.Message}");
            }
        }

        private static void EnsureOpen()
        {
            if (_writer == null) OpenWriter();
        }

        private static void WriteLine(string text)
        {
            lock (_lock)
            {
                if (_writer == null) return;
                _writer.WriteLine($"[{DateTime.Now:HH:mm:ss}] {text}");
            }
        }

        private static void WriteRaw(string text)
        {
            lock (_lock)
            {
                if (_writer == null) return;
                _writer.Write(text);
            }
        }
    }
}
