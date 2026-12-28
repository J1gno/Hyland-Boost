using System;
using System.Collections.Generic;
using MelonLoader;
using HylandBoost.Config;
using HylandBoost.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HylandBoost.Modules
{
    // Contributors: Tune RenderersPerFrameBudget or add static mesh batching passes here.
    public static class BatchingAndInstancingOptimizer
    {
        public static int InstancedMaterialsBoosted { get; private set; }
        public static int SmallPropShadowsStripped { get; private set; }
        public static int ScannedRendererCount { get; private set; }

        private static readonly HashSet<int> _processedMaterials = new();
        private static MeshRenderer[] _pendingRenderers = Array.Empty<MeshRenderer>();
        private static int _cursor;
        private static bool _initialScanPending;
        private static float _initialScanTime;
        private const int RenderersPerFrameBudget = 48;

        public static void OnSceneLoaded()
        {
            _pendingRenderers = Array.Empty<MeshRenderer>();
            _cursor = 0;
            InstancedMaterialsBoosted = 0;
            SmallPropShadowsStripped = 0;
            ScannedRendererCount = 0;
            _initialScanPending = true;
            _initialScanTime = Time.realtimeSinceStartup + 2.5f;
        }

        public static void TriggerRescan()
        {
            try
            {
                _initialScanPending = false;
                var found = UnityEngine.Object.FindObjectsByType<MeshRenderer>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);

                _pendingRenderers = found != null ? (MeshRenderer[])found : Array.Empty<MeshRenderer>();
                _cursor = 0;
                ScannedRendererCount = _pendingRenderers.Length;
                SmallPropShadowsStripped = 0;
                InstancedMaterialsBoosted = 0;
                _processedMaterials.Clear();
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"[HylandBoost:Batching] Rescan failed: {ex.Message}");
                _pendingRenderers = Array.Empty<MeshRenderer>();
            }
        }

        public static void RestoreAll()
        {
            try
            {
                var found = UnityEngine.Object.FindObjectsByType<MeshRenderer>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

                if (found != null)
                {
                    for (int i = 0; i < found.Length; i++)
                    {
                        var mr = found[i];
                        if (!UnitySafe.IsAlive(mr)) continue;
                        int id = mr.GetInstanceID();
                        if (EngineStateBackup.OriginalShadowCastingModes.TryGetValue(id, out var origMode))
                            mr.shadowCastingMode = origMode;

                        var mats = mr.sharedMaterials;
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var mat = mats[m];
                            if (!UnitySafe.IsAlive(mat)) continue;
                            if (EngineStateBackup.OriginalMaterialInstancing.TryGetValue(mat.GetInstanceID(), out bool origInst))
                                mat.enableInstancing = origInst;
                        }
                    }
                }

                InstancedMaterialsBoosted = 0;
                SmallPropShadowsStripped = 0;
                _processedMaterials.Clear();
                _pendingRenderers = Array.Empty<MeshRenderer>();
            }
            catch { }
        }

        public static void Tick()
        {
            if (!ModCompat.IsModActive) return;

            if (_initialScanPending)
            {
                if (Time.realtimeSinceStartup >= _initialScanTime)
                    TriggerRescan();
                return;
            }

            if (_cursor >= _pendingRenderers.Length)
            {
                if (_pendingRenderers.Length > 0)
                    _pendingRenderers = Array.Empty<MeshRenderer>();
                return;
            }

            bool doInstancing = HylandBoostConfig.EnableGpuInstancingBoost.Value;
            bool strictShaders = HylandBoostConfig.StrictSafeShaderInstancing.Value;
            bool doSmallShadows = HylandBoostConfig.StripSmallPropShadows.Value;
            float cutoffRadius = Mathf.Clamp(HylandBoostConfig.SmallPropShadowRadius.Value, 0.1f, 2.0f);

            int end = Math.Min(_cursor + RenderersPerFrameBudget, _pendingRenderers.Length);
            for (int i = _cursor; i < end; i++)
            {
                var mr = _pendingRenderers[i];
                if (!UnitySafe.IsAlive(mr) || ModCompat.IsExcluded(mr)) continue;

                var mats = mr.sharedMaterials;
                if (mats != null)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (!UnitySafe.IsAlive(mat)) continue;
                        int matId = mat.GetInstanceID();
                        if (!_processedMaterials.Add(matId)) continue;

                        bool current = mat.enableInstancing;
                        if (!EngineStateBackup.OriginalMaterialInstancing.TryGetValue(matId, out bool original))
                            EngineStateBackup.OriginalMaterialInstancing[matId] = original = current;

                        bool boost = !original && doInstancing && ModCompat.IsShaderSafeForGpuInstancing(mat, strictShaders);
                        if (current != (original || boost)) mat.enableInstancing = original || boost;
                        if (boost) InstancedMaterialsBoosted++;
                    }
                }

                int mrId = mr.GetInstanceID();
                if (doSmallShadows)
                {
                    var currentMode = mr.shadowCastingMode;
                    if (currentMode == ShadowCastingMode.On || currentMode == ShadowCastingMode.TwoSided)
                    {
                        var ext = mr.bounds.extents;
                        float radius = ext.magnitude;
                        if (radius > 0.001f && radius <= cutoffRadius)
                        {
                            if (!EngineStateBackup.OriginalShadowCastingModes.ContainsKey(mrId))
                                EngineStateBackup.OriginalShadowCastingModes[mrId] = currentMode;

                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            SmallPropShadowsStripped++;
                        }
                    }
                    else if (currentMode == ShadowCastingMode.Off &&
                             EngineStateBackup.OriginalShadowCastingModes.TryGetValue(mrId, out var origMode))
                    {
                        if (mr.bounds.extents.magnitude > cutoffRadius)
                            mr.shadowCastingMode = origMode;
                        else
                            SmallPropShadowsStripped++;
                    }
                }
                else if (EngineStateBackup.OriginalShadowCastingModes.TryGetValue(mrId, out var orig))
                {
                    mr.shadowCastingMode = orig;
                }
            }

            _cursor = end;
            if (_cursor >= _pendingRenderers.Length)
                ModManagerPlusIntegration.UpdateStatus();
        }
    }
}
