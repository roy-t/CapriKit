using CapriKit.DirectX11.Debug;
using System.Text.Json;

namespace CapriKit.Tests.Tool.Performance;

/// <summary>
/// Snapshot of the performance data of a benchmark run, keyed by section name so the JSON output
/// is easy to read for both people and tools.
/// </summary>
/// <param name="TestClass">Simple name of the test class that was benchmarked</param>
/// <param name="Timestamp">Moment the report was created</param>
/// <param name="WarmUp">Time the test ran before measurements started</param>
/// <param name="Frames">Number of frames the timing statistics are based on</param>
/// <param name="CpuMilliseconds">CPU timing statistics per section, the first section is the total of the frame</param>
/// <param name="GpuMilliseconds">GPU timing statistics per section, the first section is the total of the frame</param>
/// <param name="Pipeline">GPU work done per section in the last measured frame, the first section is the total of the frame</param>
/// <param name="CpuMemory">Process memory use as of the last measured frame</param>
/// <param name="GpuMemory">GPU memory use as of the last measured frame</param>
/// <param name="BytesAllocatedPerFrame">Average managed allocations per frame since the last refresh</param>
/// <param name="AllocatedBytes">Exact managed allocations by all threads during the measurement. Can span a few frames
/// more than <paramref name="Frames"/> since the CPU timings keep rolling until the GPU timings have caught up.</param>
internal sealed record BenchmarkReport(
    string TestClass,
    DateTimeOffset Timestamp,
    TimeSpan WarmUp,
    int Frames,
    Dictionary<string, TimingStatistics> CpuMilliseconds,
    Dictionary<string, TimingStatistics> GpuMilliseconds,
    Dictionary<string, PipelineStatistics> Pipeline,
    CpuMemoryStatistics CpuMemory,
    GpuMemoryStatistics GpuMemory,
    float BytesAllocatedPerFrame,
    long AllocatedBytes)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// Creates a report from the current statistics of the collector, call
    /// <see cref="PerformanceDataCollector.Refresh(bool)"/> with force first to include the latest samples.
    /// </summary>
    public static BenchmarkReport Create(string testClass, TimeSpan warmUp, long allocatedBytes, PerformanceDataCollector collector)
    {
        return new BenchmarkReport(
            testClass,
            DateTimeOffset.Now,
            warmUp,
            collector.Cpu.SampleCount,
            BySection(collector.Cpu.Names, collector.Cpu.Statistics),
            BySection(collector.Gpu.Names, collector.Gpu.Statistics),
            BySection(collector.Gpu.Names, collector.Pipeline), // Pipeline[0] is the total, like Gpu.Names[0]
            collector.CpuMemory,
            collector.GpuMemory,
            collector.BytesAllocatedPerFrame,
            allocatedBytes);
    }

    /// <summary>
    /// Writes the report as indented JSON, overwrites the file if it already exists.
    /// </summary>
    public void Write(string path)
    {
        using var stream = File.Create(path);
        JsonSerializer.Serialize(stream, this, Options);
    }

    private static Dictionary<string, T> BySection<T>(IReadOnlyList<string> names, ReadOnlySpan<T> values)
    {
        var result = new Dictionary<string, T>(names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            result[names[i]] = values[i];
        }

        return result;
    }
}
