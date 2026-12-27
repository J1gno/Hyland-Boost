using System;
using Unity.Profiling;
using UnityEngine;

namespace HylandBoost.Profiling
{
    /// <summary>
    /// Live hardware & Unity ProfilerRecorder telemetry engine.
    /// Captures real FPS, 1% Low FPS, Frame Time, Main/Render Thread ms, Draw Calls,
    /// SetPass Calls, Batches, Triangles, Shadow Casters, and Memory with near-zero overhead.
    /// </summary>
    public static class PerformanceMonitor
    {
        private const int HistorySize = 120;
        private static readonly float[] _frameMsHistory = new float[HistorySize];
        private static readonly float[] _sortedScratch = new float[HistorySize];
        private static int _historyIndex;
        private static int _historyFilled;
        private static float _nextStatsComputeTime;

        // Public live metrics
        public static float CurrentFps { get; private set; }
        public static float AverageFps { get; private set; }
        public static float OnePercentLowFps { get; private set; }
        public static float FrameTimeMs { get; private set; }
        public static float MainThreadMs { get; private set; }
        public static float RenderThreadMs { get; private set; }
        public static long DrawCalls { get; private set; }
        public static long SetPassCalls { get; private set; }
        public static long Batches { get; private set; }
        public static long Triangles { get; private set; }
        public static long ShadowCasters { get; private set; }
        public static float TotalMemoryMb { get; private set; }
        public static float ManagedHeapMb { get; private set; }
        public static int GcGen0Count { get; private set; }
        public static int GcGen1Count { get; private set; }
        public static int GcGen2Count { get; private set; }
        public static float WindowMaxFrameMs { get; private set; }
        public static float ModTickMs { get; set; }
        public static string BottleneckHint { get; private set; } = "MEASURING";
        public static bool RecordersSupported { get; private set; }

        public static void ResetWindowSpike() => WindowMaxFrameMs = 0f;

        public static string GetRecorderValiditySummary() =>
            $"Main={_mainThreadRec.Valid}, Render={_renderThreadRec.Valid}, Draws={_drawCallsRec.Valid}, SetPass={_setPassRec.Valid}, Batches={_batchesRec.Valid}, Tris={_trianglesRec.Valid}, ShadCast={_shadowCastersRec.Valid}, TotalMem={_totalMemRec.Valid}, GcMem={_gcMemRec.Valid}";

        private static ProfilerRecorder _mainThreadRec;
        private static ProfilerRecorder _renderThreadRec;
        private static ProfilerRecorder _drawCallsRec;
        private static ProfilerRecorder _setPassRec;
        private static ProfilerRecorder _batchesRec;
        private static ProfilerRecorder _trianglesRec;
        private static ProfilerRecorder _shadowCastersRec;
        private static ProfilerRecorder _totalMemRec;
        private static ProfilerRecorder _gcMemRec;

        public static void Initialize()
        {
            TryStartRecorder(ref _mainThreadRec, ProfilerCategory.Internal, "Main Thread");
            TryStartRecorder(ref _renderThreadRec, ProfilerCategory.Render, "Render Thread");
            TryStartRecorder(ref _drawCallsRec, ProfilerCategory.Render, "Draw Calls Count");
            TryStartRecorder(ref _setPassRec, ProfilerCategory.Render, "SetPass Calls Count");
            TryStartRecorder(ref _batchesRec, ProfilerCategory.Render, "Batches Count");
            TryStartRecorder(ref _trianglesRec, ProfilerCategory.Render, "Triangles Count");
            TryStartRecorder(ref _shadowCastersRec, ProfilerCategory.Render, "Shadow Casters Count");
            TryStartRecorder(ref _totalMemRec, ProfilerCategory.Memory, "Total Used Memory");
            TryStartRecorder(ref _gcMemRec, ProfilerCategory.Memory, "GC Used Memory");

            RecordersSupported = _drawCallsRec.Valid || _mainThreadRec.Valid || _totalMemRec.Valid;
        }

        private static void TryStartRecorder(ref ProfilerRecorder rec, ProfilerCategory cat, string name)
        {
            try
            {
                rec = ProfilerRecorder.StartNew(cat, name, 15, ProfilerRecorderOptions.Default);
            }
            catch
            {
                rec = default;
            }
        }

        public static void Shutdown()
        {
            DisposeSafe(ref _mainThreadRec);
            DisposeSafe(ref _renderThreadRec);
            DisposeSafe(ref _drawCallsRec);
            DisposeSafe(ref _setPassRec);
            DisposeSafe(ref _batchesRec);
            DisposeSafe(ref _trianglesRec);
            DisposeSafe(ref _shadowCastersRec);
            DisposeSafe(ref _totalMemRec);
            DisposeSafe(ref _gcMemRec);
        }

        private static void DisposeSafe(ref ProfilerRecorder rec)
        {
            try
            {
                if (rec.Valid) rec.Dispose();
            }
            catch { }
            rec = default;
        }

        public static void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0.0001f || dt > 1.0f) return;

            float ms = dt * 1000f;
            if (ms > WindowMaxFrameMs) WindowMaxFrameMs = ms;
            _frameMsHistory[_historyIndex] = ms;
            _historyIndex = (_historyIndex + 1) % HistorySize;
            if (_historyFilled < HistorySize) _historyFilled++;

            float now = Time.realtimeSinceStartup;
            if (now < _nextStatsComputeTime) return;
            _nextStatsComputeTime = now + 0.25f;

            // Compute average & 1% low without heap allocations
            float sum = 0f;
            for (int i = 0; i < _historyFilled; i++)
            {
                float v = _frameMsHistory[i];
                sum += v;
                _sortedScratch[i] = v;
            }

            float avgMs = sum / Math.Max(1, _historyFilled);
            FrameTimeMs = avgMs;
            AverageFps = avgMs > 0.01f ? 1000f / avgMs : 0f;
            CurrentFps = 1000f / ms;

            Array.Sort(_sortedScratch, 0, _historyFilled);
            int p99Idx = Math.Clamp((int)(_historyFilled * 0.99f), 0, Math.Max(0, _historyFilled - 1));
            float p99Ms = _sortedScratch[p99Idx];
            OnePercentLowFps = p99Ms > 0.01f ? 1000f / p99Ms : 0f;

            MainThreadMs = ReadAverageNsToMs(_mainThreadRec);
            RenderThreadMs = ReadAverageNsToMs(_renderThreadRec);
            DrawCalls = _drawCallsRec.Valid ? _drawCallsRec.LastValue : 0;
            SetPassCalls = _setPassRec.Valid ? _setPassRec.LastValue : 0;
            Batches = _batchesRec.Valid ? _batchesRec.LastValue : 0;
            Triangles = _trianglesRec.Valid ? _trianglesRec.LastValue : 0;
            ShadowCasters = _shadowCastersRec.Valid ? _shadowCastersRec.LastValue : 0;
            TotalMemoryMb = _totalMemRec.Valid ? _totalMemRec.LastValue / (1024f * 1024f) : 0f;
            ManagedHeapMb = _gcMemRec.Valid
                ? _gcMemRec.LastValue / (1024f * 1024f)
                : GC.GetTotalMemory(false) / (1024f * 1024f);
            GcGen0Count = GC.CollectionCount(0);
            GcGen1Count = GC.CollectionCount(1);
            GcGen2Count = GC.CollectionCount(2);

            // Diagnose bottleneck
            if (MainThreadMs > 0.1f && FrameTimeMs > 0.1f)
            {
                float mainRatio = MainThreadMs / FrameTimeMs;
                float renderRatio = RenderThreadMs / FrameTimeMs;
                if (mainRatio > 0.82f && mainRatio > renderRatio + 0.12f)
                    BottleneckHint = "CPU-BOUND (Try Culling / Shadows / Physics)";
                else if (renderRatio > 0.78f || mainRatio < 0.65f)
                    BottleneckHint = "GPU-BOUND (Try FSR Scale / SSAO / VLB / Shadows)";
                else
                    BottleneckHint = "BALANCED";
            }
            else
            {
                BottleneckHint = AverageFps >= 90f ? "SMOOTH" : "ACTIVE";
            }
        }

        private static float ReadAverageNsToMs(ProfilerRecorder rec)
        {
            if (!rec.Valid || rec.Count == 0) return 0f;
            long total = 0;
            int count = rec.Count;
            for (int i = 0; i < count; i++)
                total += rec.GetSample(i).Value;
            return (float)(total / (double)count * 1e-6);
        }

        public static void CopyFrameHistory(float[] dest)
        {
            int n = Math.Min(dest.Length, _historyFilled);
            int start = (_historyIndex - n + HistorySize) % HistorySize;
            for (int i = 0; i < n; i++)
                dest[i] = _frameMsHistory[(start + i) % HistorySize];
        }
    }
}
