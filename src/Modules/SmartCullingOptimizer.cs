using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Il2CppScheduleOne.AvatarFramework;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Lighting;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppVLB;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Core;
using UnityEngine;

namespace HylandBoost.Modules
{
    // Contributors: Add new Schedule I culling targets here (cache Transform/Component refs upfront to avoid per-frame GetComponent calls).
    public static class SmartCullingOptimizer
    {
        public static int OptimizedLightsTuned { get; private set; }
        public static int VolumetricBeamsCulled { get; private set; }
        public static int VolumetricDustCulled { get; private set; }
        public static int AvatarsTuned { get; private set; }
        public static int AnimatorsCulled { get; private set; }
        public static int ParticlesCulled { get; private set; }
        public static int WorldCanvasesCulled { get; private set; }
        public static int StaticShadowCastersTotal { get; private set; }
        public static int StaticShadowCastersCulled { get; private set; }

        private struct CachedBeamSd { public VolumetricLightBeamSD Beam; public Transform Transform; public int Id; }
        private struct CachedBeamHd { public VolumetricLightBeamHD Beam; public Transform Transform; public int Id; }
        private struct CachedParticle { public ParticleSystem Ps; public ParticleSystemRenderer Renderer; public Transform Transform; public int Id; }
        private struct CachedCanvas { public Canvas Canvas; public Transform Transform; public int Id; }

        private static CachedBeamSd[] _vlbSd = Array.Empty<CachedBeamSd>();
        private static CachedBeamHd[] _vlbHd = Array.Empty<CachedBeamHd>();
        private static VolumetricDustParticles[] _vlbDust = Array.Empty<VolumetricDustParticles>();
        private static CachedParticle[] _particles = Array.Empty<CachedParticle>();
        private static CachedCanvas[] _worldCanvases = Array.Empty<CachedCanvas>();

        private static readonly HashSet<int> _culledByModParticles = new();
        private static readonly HashSet<int> _culledByModCanvases = new();
        private static readonly HashSet<int> _culledByModVlbSd = new();
        private static readonly HashSet<int> _culledByModVlbHd = new();

        private static int _vlbCursor;
        private static int _particleCursor;
        private static int _canvasCursor;
        private static bool _cachesBuilt;
        private static float _nextCacheRefreshTime;
        private static float _nextStaticSyncTime;
        private static Camera _cachedMainCamera;
        private static Transform _cachedMainCamTransform;

        private const int DynamicCullBudgetPerFrame = 24;

        public static void OnSceneLoaded()
        {
            ShowDistanceCulled();
            _vlbSd = Array.Empty<CachedBeamSd>();
            _vlbHd = Array.Empty<CachedBeamHd>();
            _vlbDust = Array.Empty<VolumetricDustParticles>();
            _particles = Array.Empty<CachedParticle>();
            _worldCanvases = Array.Empty<CachedCanvas>();
            VolumetricBeamsCulled = 0;
            VolumetricDustCulled = 0;
            ParticlesCulled = 0;
            WorldCanvasesCulled = 0;
            _cachedMainCamera = null;
            _cachedMainCamTransform = null;

            _vlbCursor = 0;
            _particleCursor = 0;
            _canvasCursor = 0;
            _cachesBuilt = false;
            _nextCacheRefreshTime = Time.realtimeSinceStartup + 3.0f;
            _nextStaticSyncTime = Time.realtimeSinceStartup + 2.0f;
        }

        public static void ApplyAll()
        {
            if (!ModCompat.IsModActive)
            {
                RestoreAll();
                return;
            }

            try
            {
                ApplyCameraCulling();
                ApplyOptimizedLights();
                ApplyShadowSystems();
                ApplyAvatarAndAnimatorCulling();
                RefreshDynamicCaches();
                ApplyVolumetricDustStatic();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:Culling] Apply error: {ex.Message}");
            }
        }

        public static void ApplyCameraCulling(PlayerCamera explicitPlayerCam = null)
        {
            if (!ModCompat.IsModActive) return;

            try
            {
                PlayerCamera pcam = explicitPlayerCam;
                if (!UnitySafe.IsAlive(pcam) && PlayerCamera.InstanceExists)
                    pcam = PlayerCamera.Instance;

                Camera cam = UnitySafe.IsAlive(pcam) && UnitySafe.IsAlive(pcam.Camera)
                    ? pcam.Camera
                    : Camera.main;

                if (!ModCompat.IsPrimaryScreenCamera(cam)) return;

                int camId = cam.GetInstanceID();
                if (!EngineStateBackup.OriginalCameraFarClips.ContainsKey(camId))
                    EngineStateBackup.OriginalCameraFarClips[camId] = cam.farClipPlane;

                float targetFar = HylandBoostConfig.FarClipDistance.Value;
                cam.farClipPlane = targetFar > 50f
                    ? Mathf.Clamp(targetFar, 100f, 2000f)
                    : EngineStateBackup.OriginalCameraFarClips[camId];

                bool spherical = cam.layerCullSpherical;
                EngineStateBackup.Remember(cam, "spherical", () => cam.layerCullSpherical = spherical);
                cam.layerCullSpherical = HylandBoostConfig.EnableSphericalLayerCulling.Value;

                float scale = Mathf.Clamp(HylandBoostConfig.LayerCullScale.Value, 0.30f, 1.0f);
                var dists = cam.layerCullDistances;
                if (dists != null && dists.Length == 32 && UnitySafe.IsAlive(pcam))
                {
                    SetLayerDistanceIfValid(dists, "Trash", PlayerCamera.TrashCullDistance * scale);
                    SetLayerDistanceIfValid(dists, "NPC", PlayerCamera.NPCCullDistance * scale);
                    SetLayerDistanceIfValid(dists, "StoredItem", PlayerCamera.StoredItemCullDistance * scale);
                    SetLayerDistanceIfValid(dists, "Tile", PlayerCamera.TileCullDistance * scale);
                    SetLayerDistanceIfValid(dists, "Glass", PlayerCamera.GlassCullDistance * scale);
                    cam.layerCullDistances = dists;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:Culling] Camera cull error: {ex.Message}");
            }
        }

        private static void SetLayerDistanceIfValid(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<float> dists, string layerName, float dist)
        {
            int idx = LayerMask.NameToLayer(layerName);
            if (idx >= 0 && idx < dists.Length && dist > 1f)
                dists[idx] = dist;
        }

        private static void ApplyOptimizedLights()
        {
            var lights = UnityEngine.Object.FindObjectsByType<OptimizedLight>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            if (lights == null) return;

            float scale = Mathf.Clamp(HylandBoostConfig.OptimizedLightDistanceScale.Value, 0.20f, 1.0f);
            int tuned = 0;

            for (int i = 0; i < lights.Length; i++)
            {
                var ol = lights[i];
                if (!UnitySafe.IsAlive(ol) || ModCompat.IsExcluded(ol)) continue;
                int id = ol.GetInstanceID();

                if (!EngineStateBackup.OriginalOptimizedLightDistances.TryGetValue(id, out float origDist))
                {
                    origDist = ol.MaxDistance;
                    EngineStateBackup.OriginalOptimizedLightDistances[id] = origDist;
                }

                float newDist = Mathf.Max(6f, origDist * scale);
                if (Mathf.Abs(ol.MaxDistance - newDist) > 0.05f)
                {
                    ol.MaxDistance = newDist;
                    ol.RecalculateRanges();
                }
                tuned++;
            }

            OptimizedLightsTuned = tuned;
        }

        private static void ApplyShadowSystems()
        {
            try
            {
                var culler = ShadowCasterCuller.Instance;
                if (UnitySafe.IsAlive(culler))
                {
                    EngineStateBackup.Undo(culler, "culler");
                    if (HylandBoostConfig.OptimizeShadowCasterCuller.Value)
                    {
                        bool enabled = culler.StaticCullingEnabled;
                        int delay = culler._disableDelayFrames;
                        float length = culler._maxShadowLength;
                        EngineStateBackup.Remember(culler, "culler", () =>
                        {
                            culler.StaticCullingEnabled = enabled;
                            culler._disableDelayFrames = delay;
                            culler._maxShadowLength = length;
                        });

                        culler.StaticCullingEnabled = true;
                        culler._disableDelayFrames = 2;
                        culler._maxShadowLength = Mathf.Min(culler._maxShadowLength > 1f ? culler._maxShadowLength : 50f,
                            Mathf.Max(20f, HylandBoostConfig.ShadowDistance.Value * 0.85f));
                    }
                    StaticShadowCastersTotal = culler.StaticCount;
                    StaticShadowCastersCulled = culler.StaticCulledCount;
                }
            }
            catch { }

            try
            {
                ApplyLightShadowLods();
            }
            catch { }

            try
            {
                var setters = UnityEngine.Object.FindObjectsByType<LightShadowCullingDistanceSetter>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                if (setters != null)
                {
                    float scale = Mathf.Clamp(HylandBoostConfig.ShadowLodDistanceScale.Value, 0.25f, 1.0f);
                    for (int i = 0; i < setters.Length; i++)
                    {
                        var s = setters[i];
                        if (!UnitySafe.IsAlive(s)) continue;
                        EngineStateBackup.Undo(s, "distances");
                        if (s.ShadowCullDistance > 0f)
                        {
                            float shadow = s.ShadowCullDistance, trash = s.TrashDistance, npc = s.NPCDistance;
                            EngineStateBackup.Remember(s, "distances", () =>
                            {
                                s.ShadowCullDistance = shadow;
                                s.TrashDistance = trash;
                                s.NPCDistance = npc;
                                s.Apply();
                            });

                            s.ShadowCullDistance = Mathf.Min(s.ShadowCullDistance, HylandBoostConfig.ShadowDistance.Value);
                            s.TrashDistance = Mathf.Min(s.TrashDistance, 25f * scale);
                            s.NPCDistance = Mathf.Min(s.NPCDistance, 60f * scale);
                            s.Apply();
                        }
                    }
                }
            }
            catch { }
        }

        // Kept separate: if a game update removes LightShadowLOD, only this call fails instead of every shadow tweak.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyLightShadowLods()
        {
            var lods = UnityEngine.Object.FindObjectsByType<LightShadowLOD>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            if (lods == null) return;

            float scale = Mathf.Clamp(HylandBoostConfig.ShadowLodDistanceScale.Value, 0.20f, 1.0f);
            for (int i = 0; i < lods.Length; i++)
            {
                var lod = lods[i];
                if (!UnitySafe.IsAlive(lod)) continue;
                EngineStateBackup.Undo(lod, "range");
                float range = lod._shadowRange;
                if (range <= 0f) continue;
                EngineStateBackup.Remember(lod, "range", () => lod._shadowRange = range);
                lod._shadowRange = range * scale;
            }
        }

        private static void ApplyAvatarAndAnimatorCulling()
        {
            int avatarsTuned = 0;
            int animsCulled = 0;

            try
            {
                float scale = Mathf.Clamp(HylandBoostConfig.AvatarCullDistanceScale.Value, 0.30f, 1.0f);
                var avatars = UnityEngine.Object.FindObjectsByType<Il2CppScheduleOne.AvatarFramework.Avatar>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                var npcAnimators = new HashSet<int>();
                Transform localPlayerRoot = null;
                if (UnitySafe.IsAlive(Player.Local))
                    localPlayerRoot = Player.Local.transform;

                if (avatars != null)
                {
                    for (int i = 0; i < avatars.Length; i++)
                    {
                        var av = avatars[i];
                        if (!UnitySafe.IsAlive(av)) continue;

                        if (UnitySafe.IsAlive(av.Animation) && UnitySafe.IsAlive(av.Animation._animator))
                            npcAnimators.Add(av.Animation._animator.GetInstanceID());

                        if (UnitySafe.IsAlive(localPlayerRoot) && av.transform.IsChildOf(localPlayerRoot))
                            continue;

                        int id = av.GetInstanceID();
                        if (!EngineStateBackup.OriginalAvatarCullRanges.TryGetValue(id, out float origRange))
                        {
                            origRange = av._cullingRange;
                            EngineStateBackup.OriginalAvatarCullRanges[id] = origRange;
                        }

                        if (origRange > 1f)
                        {
                            av._cullingRange = Mathf.Max(15f, origRange * scale);
                            av.RecalculateVisibilityRangeSqr(0, 0);
                            avatarsTuned++;
                        }
                    }
                }

                bool cullAnimators = HylandBoostConfig.CullOffscreenAnimators.Value;
                if (cullAnimators || EngineStateBackup.OriginalAnimatorCulling.Count > 0)
                {
                    var animators = UnityEngine.Object.FindObjectsByType<Animator>(
                        cullAnimators ? FindObjectsInactive.Exclude : FindObjectsInactive.Include,
                        FindObjectsSortMode.None);

                    if (animators != null)
                    {
                        for (int i = 0; i < animators.Length; i++)
                        {
                            var anim = animators[i];
                            if (!UnitySafe.IsAlive(anim)) continue;

                            if (UnitySafe.IsAlive(localPlayerRoot) && anim.transform.IsChildOf(localPlayerRoot))
                                continue;

                            if (PlayerCamera.InstanceExists && UnitySafe.IsAlive(PlayerCamera.Instance) &&
                                anim.transform.IsChildOf(PlayerCamera.Instance.transform))
                                continue;

                            int id = anim.GetInstanceID();
                            bool known = EngineStateBackup.OriginalAnimatorCulling.TryGetValue(id, out var origMode);
                            if (!cullAnimators)
                            {
                                if (known) anim.cullingMode = origMode;
                                continue;
                            }

                            // UI, machine and other mods' animators may have to keep running unseen.
                            if (!known && !npcAnimators.Contains(id)) continue;

                            if (!known)
                                EngineStateBackup.OriginalAnimatorCulling[id] = origMode = anim.cullingMode;

                            if (origMode == AnimatorCullingMode.AlwaysAnimate)
                            {
                                anim.cullingMode = AnimatorCullingMode.CullCompletely;
                                animsCulled++;
                            }
                        }
                    }
                }
            }
            catch { }

            AvatarsTuned = avatarsTuned;
            AnimatorsCulled = animsCulled;
        }

        private static void RefreshDynamicCaches()
        {
            try
            {
                ShowDistanceCulled();
                var sd = UnityEngine.Object.FindObjectsByType<VolumetricLightBeamSD>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                var sdList = new List<CachedBeamSd>(sd?.Length ?? 0);
                if (sd != null)
                {
                    for (int i = 0; i < sd.Length; i++)
                    {
                        var b = sd[i];
                        if (UnitySafe.IsAlive(b) && !ModCompat.IsExcluded(b))
                            sdList.Add(new CachedBeamSd { Beam = b, Transform = b.transform, Id = b.GetInstanceID() });
                    }
                }
                _vlbSd = sdList.ToArray();

                var hd = UnityEngine.Object.FindObjectsByType<VolumetricLightBeamHD>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                var hdList = new List<CachedBeamHd>(hd?.Length ?? 0);
                if (hd != null)
                {
                    for (int i = 0; i < hd.Length; i++)
                    {
                        var b = hd[i];
                        if (UnitySafe.IsAlive(b) && !ModCompat.IsExcluded(b))
                            hdList.Add(new CachedBeamHd { Beam = b, Transform = b.transform, Id = b.GetInstanceID() });
                    }
                }
                _vlbHd = hdList.ToArray();

                var dust = UnityEngine.Object.FindObjectsByType<VolumetricDustParticles>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
                _vlbDust = dust != null ? (VolumetricDustParticles[])dust : Array.Empty<VolumetricDustParticles>();

                Transform localPlayerRoot = UnitySafe.IsAlive(Player.Local) ? Player.Local.transform : null;
                var ps = UnityEngine.Object.FindObjectsByType<ParticleSystem>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
                var psList = new List<CachedParticle>(ps?.Length ?? 0);
                if (ps != null)
                {
                    for (int i = 0; i < ps.Length; i++)
                    {
                        var p = ps[i];
                        if (!UnitySafe.IsAlive(p) || ModCompat.IsExcluded(p)) continue;
                        var tf = p.transform;
                        if (UnitySafe.IsAlive(localPlayerRoot) && tf.IsChildOf(localPlayerRoot)) continue;
                        var rend = p.GetComponent<ParticleSystemRenderer>();
                        if (!UnitySafe.IsAlive(rend)) continue;
                        psList.Add(new CachedParticle { Ps = p, Renderer = rend, Transform = tf, Id = p.GetInstanceID() });
                    }
                }
                _particles = psList.ToArray();

                var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);
                var cList = new List<CachedCanvas>(32);
                if (canvases != null)
                {
                    for (int i = 0; i < canvases.Length; i++)
                    {
                        var c = canvases[i];
                        if (ModCompat.IsSafeToCullWorldCanvas(c))
                            cList.Add(new CachedCanvas { Canvas = c, Transform = c.transform, Id = c.GetInstanceID() });
                    }
                }
                _worldCanvases = cList.ToArray();

                _vlbCursor = 0;
                _particleCursor = 0;
                _canvasCursor = 0;
                _cachesBuilt = true;
                _nextCacheRefreshTime = Time.realtimeSinceStartup + 180f;
            }
            catch
            {
                _nextCacheRefreshTime = Time.realtimeSinceStartup + 180f;
            }
        }

        private static void ApplyVolumetricDustStatic()
        {
            bool disableDust = HylandBoostConfig.DisableVolumetricDust.Value || HylandBoostConfig.DisableVolumetricBeams.Value;
            float cullDist = Mathf.Clamp(HylandBoostConfig.VolumetricBeamCullDistance.Value, 10f, 150f);
            int culled = 0;

            for (int i = 0; i < _vlbDust.Length; i++)
            {
                var d = _vlbDust[i];
                if (!UnitySafe.IsAlive(d)) continue;

                EngineStateBackup.Undo(d, "dust");
                bool enabled = d.enabled, culling = d.cullingEnabled;
                float distance = d.cullingMaxDistance;
                EngineStateBackup.Remember(d, "dust", () =>
                {
                    d.cullingEnabled = culling;
                    d.cullingMaxDistance = distance;
                    d.enabled = enabled;
                });

                if (disableDust)
                {
                    if (d.enabled) d.enabled = false;
                    d.SetActive(false);
                    culled++;
                }
                else
                {
                    d.cullingEnabled = true;
                    d.cullingMaxDistance = cullDist;
                }
            }

            VolumetricDustCulled = culled;
        }

        public static void Tick()
        {
            if (!ModCompat.IsModActive) return;

            float now = Time.realtimeSinceStartup;

            if (now >= _nextStaticSyncTime)
            {
                _nextStaticSyncTime = now + 1.0f;
                try
                {
                    var culler = ShadowCasterCuller.Instance;
                    if (UnitySafe.IsAlive(culler))
                    {
                        StaticShadowCastersTotal = culler.StaticCount;
                        StaticShadowCastersCulled = culler.StaticCulledCount;
                    }
                }
                catch { }
            }

            if (!_cachesBuilt && now >= _nextCacheRefreshTime)
            {
                RefreshDynamicCaches();
                ApplyVolumetricDustStatic();
            }

            if (!UnitySafe.IsAlive(_cachedMainCamera) || !UnitySafe.IsAlive(_cachedMainCamTransform))
            {
                _cachedMainCamera = Camera.main;
                _cachedMainCamTransform = UnitySafe.IsAlive(_cachedMainCamera) ? _cachedMainCamera.transform : null;
                if (!UnitySafe.IsAlive(_cachedMainCamTransform)) return;
            }

            Vector3 camPos = _cachedMainCamTransform.position;

            TickVolumetricBeams(camPos);
            TickParticles(camPos);
            TickWorldCanvases(camPos);
        }

        private static void TickVolumetricBeams(Vector3 camPos)
        {
            bool forceDisable = HylandBoostConfig.DisableVolumetricBeams.Value;
            float maxDist = Mathf.Clamp(HylandBoostConfig.VolumetricBeamCullDistance.Value, 10f, 150f);
            float maxDistSqr = maxDist * maxDist;

            int sdCount = _vlbSd.Length;
            int hdCount = _vlbHd.Length;
            int total = sdCount + hdCount;
            if (total == 0) { VolumetricBeamsCulled = 0; return; }

            int steps = Math.Min(DynamicCullBudgetPerFrame, total);
            for (int s = 0; s < steps; s++)
            {
                int idx = (_vlbCursor + s) % total;
                if (idx < sdCount)
                {
                    var item = _vlbSd[idx];
                    if (!UnitySafe.IsAlive(item.Beam) || !UnitySafe.IsAlive(item.Transform)) continue;
                    bool shouldCull = forceDisable || (item.Transform.position - camPos).sqrMagnitude > maxDistSqr;

                    if (shouldCull)
                    {
                        if (item.Beam.enabled)
                        {
                            item.Beam.enabled = false;
                            _culledByModVlbSd.Add(item.Id);
                        }
                    }
                    else if (_culledByModVlbSd.Remove(item.Id))
                    {
                        item.Beam.enabled = true;
                    }
                }
                else
                {
                    var item = _vlbHd[idx - sdCount];
                    if (!UnitySafe.IsAlive(item.Beam) || !UnitySafe.IsAlive(item.Transform)) continue;
                    bool shouldCull = forceDisable || (item.Transform.position - camPos).sqrMagnitude > maxDistSqr;

                    if (shouldCull)
                    {
                        if (item.Beam.enabled)
                        {
                            item.Beam.enabled = false;
                            _culledByModVlbHd.Add(item.Id);
                        }
                    }
                    else if (_culledByModVlbHd.Remove(item.Id))
                    {
                        item.Beam.enabled = true;
                    }
                }
            }

            _vlbCursor = (_vlbCursor + steps) % total;
            VolumetricBeamsCulled = _culledByModVlbSd.Count + _culledByModVlbHd.Count;
        }

        private static void TickParticles(Vector3 camPos)
        {
            int total = _particles.Length;
            if (total == 0) { ParticlesCulled = 0; return; }

            float maxDist = Mathf.Clamp(HylandBoostConfig.ParticleCullDistance.Value, 10f, 200f);
            float maxDistSqr = maxDist * maxDist;
            int steps = Math.Min(DynamicCullBudgetPerFrame, total);

            for (int s = 0; s < steps; s++)
            {
                int idx = (_particleCursor + s) % total;
                var item = _particles[idx];
                if (!UnitySafe.IsAlive(item.Renderer) || !UnitySafe.IsAlive(item.Transform)) continue;

                bool tooFar = (item.Transform.position - camPos).sqrMagnitude > maxDistSqr;

                if (tooFar)
                {
                    if (item.Renderer.enabled)
                    {
                        item.Renderer.enabled = false;
                        _culledByModParticles.Add(item.Id);
                    }
                }
                else if (_culledByModParticles.Remove(item.Id))
                {
                    item.Renderer.enabled = true;
                }
            }

            _particleCursor = (_particleCursor + steps) % total;
            ParticlesCulled = _culledByModParticles.Count;
        }

        private static void TickWorldCanvases(Vector3 camPos)
        {
            int total = _worldCanvases.Length;
            if (total == 0) { WorldCanvasesCulled = 0; return; }

            float maxDist = Mathf.Clamp(HylandBoostConfig.WorldCanvasCullDistance.Value, 8f, 120f);
            float maxDistSqr = maxDist * maxDist;
            int steps = Math.Min(DynamicCullBudgetPerFrame, total);

            for (int s = 0; s < steps; s++)
            {
                int idx = (_canvasCursor + s) % total;
                var item = _worldCanvases[idx];
                if (!UnitySafe.IsAlive(item.Canvas) || !UnitySafe.IsAlive(item.Transform)) continue;

                bool tooFar = (item.Transform.position - camPos).sqrMagnitude > maxDistSqr;

                if (tooFar)
                {
                    if (item.Canvas.enabled)
                    {
                        item.Canvas.enabled = false;
                        _culledByModCanvases.Add(item.Id);
                    }
                }
                else if (_culledByModCanvases.Remove(item.Id))
                {
                    item.Canvas.enabled = true;
                }
            }

            _canvasCursor = (_canvasCursor + steps) % total;
            WorldCanvasesCulled = _culledByModCanvases.Count;
        }

        // Must run before the caches are replaced, or objects we hid would stay hidden for good.
        private static void ShowDistanceCulled()
        {
            for (int i = 0; i < _vlbSd.Length; i++)
                if (UnitySafe.IsAlive(_vlbSd[i].Beam) && _culledByModVlbSd.Contains(_vlbSd[i].Id))
                    _vlbSd[i].Beam.enabled = true;

            for (int i = 0; i < _vlbHd.Length; i++)
                if (UnitySafe.IsAlive(_vlbHd[i].Beam) && _culledByModVlbHd.Contains(_vlbHd[i].Id))
                    _vlbHd[i].Beam.enabled = true;

            for (int i = 0; i < _particles.Length; i++)
                if (UnitySafe.IsAlive(_particles[i].Renderer) && _culledByModParticles.Contains(_particles[i].Id))
                    _particles[i].Renderer.enabled = true;

            for (int i = 0; i < _worldCanvases.Length; i++)
                if (UnitySafe.IsAlive(_worldCanvases[i].Canvas) && _culledByModCanvases.Contains(_worldCanvases[i].Id))
                    _worldCanvases[i].Canvas.enabled = true;

            _culledByModVlbSd.Clear();
            _culledByModVlbHd.Clear();
            _culledByModParticles.Clear();
            _culledByModCanvases.Clear();
        }

        public static void RestoreAll()
        {
            try
            {
                if (PlayerCamera.InstanceExists && UnitySafe.IsAlive(PlayerCamera.Instance))
                {
                    var pcam = PlayerCamera.Instance;
                    if (UnitySafe.IsAlive(pcam.Camera))
                    {
                        int id = pcam.Camera.GetInstanceID();
                        if (EngineStateBackup.OriginalCameraFarClips.TryGetValue(id, out float origFar))
                            pcam.Camera.farClipPlane = origFar;
                    }
                    pcam.ApplyLayerCullDistances();
                }

                var lights = UnityEngine.Object.FindObjectsByType<OptimizedLight>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (lights != null)
                {
                    for (int i = 0; i < lights.Length; i++)
                    {
                        var ol = lights[i];
                        if (!UnitySafe.IsAlive(ol)) continue;
                        if (EngineStateBackup.OriginalOptimizedLightDistances.TryGetValue(ol.GetInstanceID(), out float orig))
                        {
                            ol.MaxDistance = orig;
                            ol.RecalculateRanges();
                        }
                    }
                }

                var avatars = UnityEngine.Object.FindObjectsByType<Il2CppScheduleOne.AvatarFramework.Avatar>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (avatars != null)
                {
                    for (int i = 0; i < avatars.Length; i++)
                    {
                        var av = avatars[i];
                        if (!UnitySafe.IsAlive(av)) continue;
                        if (EngineStateBackup.OriginalAvatarCullRanges.TryGetValue(av.GetInstanceID(), out float origRange))
                        {
                            av._cullingRange = origRange;
                            av.RecalculateVisibilityRangeSqr(0, 0);
                        }
                    }
                }

                var anims = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                if (anims != null)
                {
                    for (int i = 0; i < anims.Length; i++)
                    {
                        var a = anims[i];
                        if (!UnitySafe.IsAlive(a)) continue;
                        if (EngineStateBackup.OriginalAnimatorCulling.TryGetValue(a.GetInstanceID(), out var origMode))
                            a.cullingMode = origMode;
                    }
                }

                ShowDistanceCulled();

                VolumetricBeamsCulled = 0;
                VolumetricDustCulled = 0;
                ParticlesCulled = 0;
                WorldCanvasesCulled = 0;
            }
            catch { }
        }
    }
}
