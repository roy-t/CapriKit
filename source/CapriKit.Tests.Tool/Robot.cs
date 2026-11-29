using CapriKit.AssetPipeline;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Debug;
using CapriKit.Tests.Tool.Console;
using CapriKit.Tests.Tool.Performance;
using CapriKit.Tests.Tool.Tests.Framework;
using CapriKit.Win32;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StbImageWriteSharp;
using System.Diagnostics;

namespace CapriKit.Tests.Tool;

internal sealed partial class Robot
{
    private readonly IServiceProvider Provider;
    private readonly ILogger<Robot> Logger;

    private readonly AssetManager AssetManager;
    private readonly Device Device;
    private readonly SwapChain SwapChain;

    public Robot(ILoggerFactory logger, IServiceProvider provider, AssetManager assetManager,
        Device device, SwapChain swapChain)
    {
        Logger = logger.CreateLogger<Robot>();
        Provider = provider;

        AssetManager = assetManager;
        Device = device;
        SwapChain = swapChain;
    }


    public void Run(AutomatedSettings settings)
    {
        // Tests without assets have no bundle
        if (Provider.GetKeyedService<AssetBundle>(settings.TestClass) is { } bundle)
        {
            while (!bundle.LoadingComplete)
            {
                LogLoadingAssets(Logger, settings.TestClass, bundle.Loaded, bundle.Total);
                AssetManager.Update();
                Thread.Sleep(100);
            }
        }

        var test = Provider.GetRequiredKeyedService<ITestScreen>(settings.TestClass);
        var start = Stopwatch.GetTimestamp();

        var context = Device.ImmediateDeviceContext;
        using var depth = new DepthStencilBuffer(Device, SwapChain.Width, SwapChain.Height);

        var collector = new PerformanceDataCollector();
        using var gpuProfiler = new GpuProfiler(Device, "Scene");
        var cpuProfiler = new CpuProfiler("Scene");

        var isMeasuring = false;
        var allocatedAtStart = 0L;
        Directory.CreateDirectory(settings.ResultsDirectory);
        while (Win32Application.PumpMessages())
        {
            if (!isMeasuring && Stopwatch.GetElapsedTime(start) > settings.WarmUp)
            {
                isMeasuring = true;
                collector.Reset();
                allocatedAtStart = GC.GetTotalAllocatedBytes(precise: true);
            }

            cpuProfiler.BeginFrame();
            gpuProfiler.BeginFrame(context);

            SwapChain.Clear(context, depth);
            context.OM.SetRenderTargetToBackBuffer(SwapChain, depth);
            context.RS.SetViewport(SwapChain.Viewport);
            context.RS.SetScissorRect(SwapChain.Viewport);

            test.Render(context, 1.0f / 60.0f);

            context.OM.UnsetRenderTargets();

            cpuProfiler.EndFrame();
            var hasGpuResults = gpuProfiler.EndFrame(context);

            // Also collect during warm-up, so the lazy initialization in the collector (and the BCL code it uses)
            // happens before allocations are measured. The samples are discarded when the measurement starts.
            collector.Collect(cpuProfiler);
            if (hasGpuResults) { collector.Collect(gpuProfiler); }

            if (isMeasuring && collector.IsFull)
            {
                var allocatedBytes = GC.GetTotalAllocatedBytes(precise: true) - allocatedAtStart;

                collector.Refresh(force: true);
                BenchmarkReport.Create(settings.TestClass, settings.WarmUp, allocatedBytes, collector)
                    .Write(Path.Join(settings.ResultsDirectory, "Results.json"));

                var backBufferData = SwapChain.ReadBackBuffer(context);
                WriteColor(Path.Join(settings.ResultsDirectory, "BackBuffer.png"), backBufferData, SwapChain.Width, SwapChain.Height);

                var depthData = depth.ReadDepth(context);
                WriteDepth(Path.Join(settings.ResultsDirectory, "DepthBuffer.png"), depthData, SwapChain.Width, SwapChain.Height);

                return;
            }

            SwapChain.Present();
        }
    }

    private static void WriteColor(string path, byte[] rgba, int width, int height)
    {
        using var stream = File.Create(path);
        new ImageWriter().WritePng(rgba, width, height, ColorComponents.RedGreenBlueAlpha, stream);
    }

    private static void WriteDepth(string path, float[] depth, int width, int height)
    {
        // Reverse-Z: 0 = far/cleared, 1 = near. Raw values bunch up near 0, so stretch the occupied range.
        float min = float.MaxValue, max = float.MinValue;
        foreach (var d in depth) { if (d > 0) { min = Math.Min(min, d); max = Math.Max(max, d); } }
        var range = Math.Max(max - min, float.Epsilon);

        var gray = new byte[depth.Length];
        for (var i = 0; i < depth.Length; i++)
        {
            gray[i] = depth[i] > 0 ? (byte)(32 + 223 * (depth[i] - min) / range) : (byte)0; // background black, geometry 32..255
        }

        using var stream = File.Create(path);
        new ImageWriter().WritePng(gray, width, height, ColorComponents.Grey, stream);
    }


    [LoggerMessage(Level = LogLevel.Information, Message = "Loading asset bundle for {className} {completed}/{total}")]
    private static partial void LogLoadingAssets(ILogger logger, string className, int completed, int total);
}
