using CapriKit.AssetLibrary.Shaders;
using CapriKit.AssetPipeline;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.Resources.Shaders;
using CapriKit.Tests.Tool.Console;
using CapriKit.Tests.Tool.Performance;
using CapriKit.Tests.Tool.Tests.Framework;
using CapriKit.Win32;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StbImageWriteSharp;
using System.Diagnostics;

namespace CapriKit.Tests.Tool;

internal sealed record RobotBundle(IPixelShader DepthVisualizationShader);

internal sealed partial class Robot
{
    public static Func<AssetManager, AssetBundle<RobotBundle>> CreateBundleFactory()
    {
        return assetManager =>
        {
            var builder = new AssetBundleBuilder<RobotBundle>(assetManager);
            var depth = builder.Request<IPixelShader>(new AssetId(DepthVisualizationShader.Path, DepthVisualizationShader.Ps));
            return builder.Build(r => new RobotBundle(r.Get(depth)));
        };
    }

    private readonly IServiceProvider Provider;
    private readonly ILogger<Robot> Logger;

    private readonly AssetManager AssetManager;
    private readonly Device Device;
    private readonly SwapChain SwapChain;
    private readonly FrameRenderer FrameRenderer;

    public Robot(ILoggerFactory logger, IServiceProvider provider, AssetManager assetManager,
        Device device, SwapChain swapChain, FrameRenderer frameRenderer)
    {
        Logger = logger.CreateLogger<Robot>();
        Provider = provider;

        AssetManager = assetManager;
        Device = device;
        SwapChain = swapChain;
        FrameRenderer = frameRenderer;
    }


    public void Run(AutomatedSettings settings)
    {
        WaitForBundle(nameof(Robot));
        WaitForBundle(settings.TestClass);

        var robotBundle = Provider.GetRequiredKeyedService<RobotBundle>(nameof(Robot));
        var test = Provider.GetRequiredKeyedService<ITestScreen>(settings.TestClass);
        var start = Stopwatch.GetTimestamp();

        var context = Device.ImmediateDeviceContext;
        using var depthVisualization = new DepthVisualization(Device, robotBundle.DepthVisualizationShader, near: 0.01f, maxDistance: 10.0f);

        var collector = new PerformanceDataCollector();
        using var gpuProfiler = new GpuProfiler(Device, "Setup", "Scene", "PostProcess", "Display");
        var cpuProfiler = new CpuProfiler("Setup", "Scene", "PostProcess", "Display");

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

            FrameRenderer.BeginScene(context);
            gpuProfiler.EndSection(context, 0); // Setup
            cpuProfiler.EndSection(0);

            test.Render(context, 1.0f / 60.0f);
            gpuProfiler.EndSection(context, 1); // Scene
            cpuProfiler.EndSection(1);

            FrameRenderer.EndScene(context, test.PostProcess);
            gpuProfiler.EndSection(context, 2); // PostProcess
            cpuProfiler.EndSection(2);

            // The robot never updates the DisplaySettings, so the swap chain stays SDR and the back buffer can be read
            FrameRenderer.Display(context);
            context.OM.UnsetRenderTargets();

            cpuProfiler.EndFrame(); // Display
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

                // The scene targets still hold the measured frame, so the depth image shows the same frame as the back buffer
                FrameRenderer.EndScene(context, depthVisualization);
                FrameRenderer.Display(context);
                context.OM.UnsetRenderTargets();
                Device.LogMessages();
                var depthData = SwapChain.ReadBackBuffer(context);
                WriteColor(Path.Join(settings.ResultsDirectory, "DepthBuffer.png"), depthData, SwapChain.Width, SwapChain.Height);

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

    private void WaitForBundle(string key)
    {
        // Tests without assets have no bundle
        if (Provider.GetKeyedService<AssetBundle>(key) is { } bundle)
        {
            while (!bundle.LoadingComplete)
            {
                LogLoadingAssets(Logger, key, bundle.Loaded, bundle.Total);
                AssetManager.Update();
                Thread.Sleep(100);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Loading asset bundle for {className} {completed}/{total}")]
    private static partial void LogLoadingAssets(ILogger logger, string className, int completed, int total);
}
