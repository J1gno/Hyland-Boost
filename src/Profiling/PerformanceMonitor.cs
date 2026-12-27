using System;
using UnityEngine;

namespace HylandBoost.Profiling
{
    /// <summary>
    /// Ultra-lightweight frame-time and FPS monitor.
    /// Does NOT register Unity ProfilerRecorders (unsupported in Schedule I Release IL2CPP builds)
    /// and performs zero work or GC queries when HUD, Menu, and Debug Log are all disabled.
    /// </summary>
    public static class PerformanceMonitor
    {
        private const int HistorySize = 120;
        private static readonly float[] _frameMsHistory = new float[HistorySize];
        private static readonly float[] _sortedScratch = new float[HistorySize];
        private static int _historyIndex;
        private static int _historyFilled;
        private static float _nextStatsComputeTime;

        public static float CurrentFps { get; private set; }
        public static float AverageFps { get; private set; }
        public static float OnePercentLowFps { get; private set; }
        public static float FrameTimeMs { get; private set; }
        public static float WindowMaxFrameMs { get; private set; }
        public static float ModTickMs { get; set; }
        public static float ManagedHeapMb { get; private set; }
        public static int GcGen0Count { get; private set; }
        public static int GcGen1Count { get; private set; }
        public static int GcGen2Count { get; private set; }

        public static void ResetWindowSpike() => WindowMaxFrameMs = 0f;

        public static void Tick(bool computeMetrics)
        {
            if (!computeMetrics) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0.0001f || dt > 1.0f) return;

            float ms = dt * 1000f;
            if (ms > WindowMaxFrameMs) WindowMaxFrameMs = ms;

            _frameMsHistory[_historyIndex] = ms;
            _historyIndex = (_historyIndex + 1) % HistorySize;
            if (_historyFilled < HistorySize) _historyFilled++;

            float now = Time.realtimeSinceStartup;
            if (now < _nextStatsComputeTime) return;
            _nextStatsComputeTime = now + 0.35f;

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

            ManagedHeapMb = GC.GetTotalMemory(false) / (1024f * 1024f);
            GcGen0Count = GC.CollectionCount(0);
            GcGen1Count = GC.CollectionCount(1);
            GcGen2Count = GC.CollectionCount(2);
        }
    }
}
