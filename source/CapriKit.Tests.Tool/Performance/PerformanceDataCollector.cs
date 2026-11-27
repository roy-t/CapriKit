using CapriKit.DirectX11.Debug;
using System.Diagnostics;

namespace CapriKit.Tests.Tool.Performance;

/// <summary>
/// Collects GPU and CPU performance data. Memory and pipeline statistics are updated every frame, while
/// timing information uses a rolling window and is summarized every second. 
/// </summary>
internal sealed class PerformanceDataCollector
{
    private const int WindowSize = 512;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);

    private long lastRefresh;
    private int framesSinceLastRefresh;
    private long bytesAllocatedSinceLastRefresh;
    private PipelineStatistics[] pipeline = [];

    public TimingGroup Cpu { get; } = new(WindowSize);

    public TimingGroup Gpu { get; } = new(WindowSize);

    public ReadOnlySpan<PipelineStatistics> Pipeline => pipeline;

    public GpuMemoryStatistics GpuMemory { get; private set; }
    public CpuMemoryStatistics CpuMemory { get; private set; }

    public float BytesAllocatedPerFrame { get; private set; }

    public int Capacity => WindowSize;

    /// <summary>
    /// True once both the CPU and GPU rolling windows contain <see cref="Capacity"/> samples.
    /// </summary>
    public bool IsFull => Cpu.SampleCount >= Capacity && Gpu.SampleCount >= Capacity;

    public void Collect(GpuProfiler source)
    {
        Gpu.Add(source.Sections, source.Total, source.Durations);
        GpuMemory = new GpuMemoryStatistics(source.MemoryUsage, source.MemoryBudget);

        if (pipeline.Length == 0)
        {
            pipeline = new PipelineStatistics[source.Sections.Count + 1];
        }

        pipeline[0] = default;
        for (var i = 0; i < source.Statistics.Length; i++)
        {
            pipeline[i + 1] = source.Statistics[i];
            pipeline[0] += source.Statistics[i];
        }

        Refresh();
    }

    public void Collect(CpuProfiler source)
    {
        Cpu.Add(source.Sections, source.TotalDuration, source.Durations);
        CpuMemory = source.Memory;
        bytesAllocatedSinceLastRefresh += source.Memory.AllocatedBytesPerFrame;
        framesSinceLastRefresh++;

        Refresh();
    }

    /// <summary>
    /// Recalculates the statistics if the refresh interval has passed, use <paramref name="force"/>
    /// to recalculate immediately, for example before exporting the results.
    /// </summary>
    public void Refresh(bool force = false)
    {
        var elapsed = Stopwatch.GetElapsedTime(lastRefresh);
        if (force || elapsed >= RefreshInterval)
        {
            Cpu.Refresh();
            Gpu.Refresh();
            if (framesSinceLastRefresh > 0) // Avoid NaN when forcing a refresh right after a regular one
            {
                BytesAllocatedPerFrame = bytesAllocatedSinceLastRefresh / (float)framesSinceLastRefresh;
            }

            bytesAllocatedSinceLastRefresh = 0;
            framesSinceLastRefresh = 0;
            lastRefresh = Stopwatch.GetTimestamp();
        }
    }

    public void Reset()
    {
        Cpu.Reset();
        Gpu.Reset();
        Array.Clear(pipeline);
        GpuMemory = default;
        CpuMemory = default;
        bytesAllocatedSinceLastRefresh = 0;
        BytesAllocatedPerFrame = 0;
        framesSinceLastRefresh = 0;
        lastRefresh = Stopwatch.GetTimestamp();
    }
}
