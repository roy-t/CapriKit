using CapriKit.DirectX11;
using CapriKit.DirectX11.Contexts;
using CapriKit.DirectX11.Debug;
using CapriKit.DirectX11.PostProcessing;
using CapriKit.Strings;
using CapriKit.Tests.Tool.Performance;
using CapriKit.Tests.Tool.Tests.Framework;
using CapriKit.Win32.Input;
using ImGuiNET;
using System.Numerics;
using System.Runtime.CompilerServices;
using static CapriKit.Strings.FormatBuffer;

namespace CapriKit.Tests.Tool;

internal sealed class MainScene : IScene, IDisposable
{
    private readonly IReadOnlyList<ITestScreen> Tests;
    private readonly FormatBuffer FormatBuffer;
    private readonly Keyboard Keyboard;
    private readonly SwapChain SwapChain;
    private readonly PerformanceDataCollector Performance;
    private readonly DisplaySettings DisplaySettings;
    private int currentTestIndex;

    private bool showPerformancePanel;
    private bool showDisplayPanel;

    public MainScene(Keyboard keyboard, SwapChain swapChain, PerformanceDataCollector performance, DisplaySettings displaySettings, IEnumerable<ITestScreen> tests)
    {
        Tests = [.. tests.OrderBy(t => t.Title)];
        currentTestIndex = 0;
        Keyboard = keyboard;
        SwapChain = swapChain;
        Performance = performance;
        DisplaySettings = displaySettings;
        FormatBuffer = new FormatBuffer();
    }

    public IPostProcess? PostProcess => currentTestIndex >= 0 && currentTestIndex < Tests.Count
        ? Tests[currentTestIndex].PostProcess
        : null;

    public void Update(DeviceContext context, float elapsed)
    {
        UpdateMenu();
        UpdatePanels();
        HandleInput();
        if (currentTestIndex >= 0 && currentTestIndex < Tests.Count)
        {
            var test = Tests[currentTestIndex];
            test.Render(context, elapsed);
            test.DrawGui();
        }
    }
    private void HandleInput()
    {
        if (Keyboard.Pressed(VirtualKeyCode.VK_OEM_4)) // [
        {
            currentTestIndex = (currentTestIndex - 1 + Tests.Count) % Tests.Count;
        }
        if (Keyboard.Pressed(VirtualKeyCode.VK_OEM_6)) // ]
        {
            currentTestIndex = (currentTestIndex + 1) % Tests.Count;

        }
    }

    private void UpdateMenu()
    {
        ImGui.DockSpaceOverViewport(0, ImGui.GetMainViewport(), ImGuiDockNodeFlags.PassthruCentralNode);
        if (ImGui.BeginMainMenuBar())
        {
            if (ImGui.BeginMenu("@"))
            {
                ImGui.Checkbox("Show Performance Panel", ref showPerformancePanel);
                ImGui.Checkbox("Show Display Panel", ref showDisplayPanel);
                ImGui.EndMenu();
            }
            if (ImGui.BeginMenu("Tests"))
            {
                for (var i = 0; i < Tests.Count; i++)
                {
                    var test = Tests[i];
                    if (ImGui.MenuItem(test.Title, string.Empty, i == currentTestIndex))
                    {
                        currentTestIndex = i;
                    }
                }

                ImGui.EndMenu();
            }

            ImGui.EndMainMenuBar();
        }
    }

    private void UpdatePanels()
    {
        if (showDisplayPanel)
        {
            UpdateDisplayPanel();
        }

        if (showPerformancePanel)
        {
            if (ImGui.Begin("Performance"))
            {
                ImGui.SeparatorText("Settings");
                var vSync = SwapChain.VSync;
                if (ImGui.Checkbox("VSync", ref vSync))
                {
                    SwapChain.VSync = vSync;
                }

                ImGui.SameLine();
                if (ImGui.Button("Reset"))
                {
                    Performance.Reset();
                }

                ImGui.Spacing();
                ImGui.SeparatorText("CPU Timings");
                ImGui.TextUnformatted(FormatBuffer.Format($"CPU samples: {Performance.Cpu.SampleCount}/{Performance.Capacity}"));
                UpdateTimingTable("CpuTimings", "CPU (ms)", Performance.Cpu);
                ImGui.Spacing();
                ImGui.SeparatorText("CPU Memory");
                UpdateCpuMemoryTable(Performance);
                ImGui.Spacing();
                ImGui.SeparatorText("GPU Timings");
                ImGui.TextUnformatted(FormatBuffer.Format($"GPU samples: {Performance.Gpu.SampleCount}/{Performance.Capacity}"));
                UpdateTimingTable("GpuTimings", "GPU (ms)", Performance.Gpu);
                ImGui.Spacing();
                ImGui.SeparatorText("GPU Statistics");
                UpdatePipelineTable();
                ImGui.Spacing();
                ImGui.SeparatorText("GPU Memory");
                UpdateGpuMemoryUsageTable(Performance);

            }
            ImGui.End();
        }
    }

    private void UpdateDisplayPanel()
    {
        if (ImGui.Begin("Display"))
        {
            var output = SwapChain.Output;

            ImGui.BeginDisabled(!output.SupportsHdr);
            var hdr = DisplaySettings.HdrRequested;
            if (ImGui.Checkbox("HDR", ref hdr))
            {
                DisplaySettings.HdrRequested = hdr;
            }
            ImGui.EndDisabled();
            if (!output.SupportsHdr)
            {
                ImGui.SameLine();
                ImGui.TextUnformatted("(turn on HDR in Windows)");
            }

            var sdrWhite = DisplaySettings.SdrWhiteNits;
            if (ImGui.SliderFloat("SDR white (nits)", ref sdrWhite, 80.0f, 480.0f, "%.0f"))
            {
                DisplaySettings.SdrWhiteNits = sdrWhite;
            }

            var peak = DisplaySettings.PeakNits;
            if (ImGui.SliderFloat("Peak (nits)", ref peak, DisplaySettings.SdrWhiteNits, 10000.0f, "%.0f", ImGuiSliderFlags.Logarithmic))
            {
                DisplaySettings.PeakNits = peak;
            }

            ImGui.TextUnformatted(FormatBuffer.Format($"Reported: SDR white {output.SdrWhiteLevel:F0} nits, peak {output.MaxLuminance:F0} nits"));
            ImGui.TextUnformatted(FormatBuffer.Format($"Output: {(SwapChain.IsHdr ? "HDR" : "SDR")}, headroom {DisplaySettings.Headroom:F2}"));
        }
        ImGui.End();
    }

    private void UpdateGpuMemoryUsageTable(PerformanceDataCollector performance)
    {
        var fraction = performance.GpuMemory.MemoryBudget > 0
            ? performance.GpuMemory.MemoryUsage / (float)performance.GpuMemory.MemoryBudget
            : 0.0f;
        var used = performance.GpuMemory.MemoryUsage / (1024.0f * 1024.0f);
        var budget = performance.GpuMemory.MemoryBudget / (1024.0f * 1024.0f);
        ImGui.ProgressBar(fraction, Vector2.Zero, FormatBuffer.Format($"Used: {used:F2} MiB / Budget: {budget:F2} MiB"));
    }

    private void UpdateCpuMemoryTable(PerformanceDataCollector performance)
    {
        if (ImGui.BeginTable("CpuMemory", 2, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn("Memory");
            ImGui.TableSetupColumn("Value");
            ImGui.TableHeadersRow();

            var memory = performance.CpuMemory;
            MemoryRow("Private memory", FormatBuffer, $"{ToMiB(memory.PrivateMemorySize):F2} MiB");
            MemoryRow("Allocated total", FormatBuffer, $"{ToMiB(memory.AllocatedBytes):F2} MiB");
            MemoryRow("On main thread per frame", FormatBuffer, $"{performance.CpuMemory.MainThreadAllocatedBytes} Bytes");
            MemoryRow("Approx. total per frame", FormatBuffer, $"{performance.BytesAllocatedPerFrame:F2} Bytes");
            MemoryRow("GC collections", FormatBuffer, $"{memory.Collections}");
            MemoryRow("GC pause total", FormatBuffer, $"{memory.TotalPauseDuration:F3} ms");
            MemoryRow("GC pause last", FormatBuffer, $"{memory.LastPauseDuration:F3} ms");
            MemoryRow("Gen0", FormatBuffer, $"{ToMiB(memory.Gen0Size):F2} MiB");
            MemoryRow("Gen1", FormatBuffer, $"{ToMiB(memory.Gen1Size):F2} MiB");
            MemoryRow("Gen2", FormatBuffer, $"{ToMiB(memory.Gen2Size):F2} MiB");
            MemoryRow("Large object heap", FormatBuffer, $"{ToMiB(memory.LargeObjectHeapSize):F2} MiB");
            MemoryRow("Pinned object heap", FormatBuffer, $"{ToMiB(memory.PinnedObjectHeapSize):F2} MiB");

            ImGui.EndTable();
        }
    }

    private static void MemoryRow(string label, FormatBuffer buffer, [InterpolatedStringHandlerArgument("buffer")] ref StringBufferHandler value)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(label);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(buffer.Format(ref value));
    }

    private static float ToMiB(long bytes) => bytes / (1024.0f * 1024.0f);

    private void UpdateTimingTable(string id, string header, TimingGroup group)
    {
        if (ImGui.BeginTable(id, 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn(header);
            ImGui.TableSetupColumn("Median");
            ImGui.TableSetupColumn("p99");
            ImGui.TableSetupColumn("Noise");
            ImGui.TableHeadersRow();

            var statistics = group.Statistics;
            for (var i = 0; i < statistics.Length; i++)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(group.Names[i]);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(FormatBuffer.Format($"{statistics[i].Median:F3}"));
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(FormatBuffer.Format($"{statistics[i].P99:F3}"));
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(FormatBuffer.Format($"{statistics[i].Noise:F3}"));
            }

            ImGui.EndTable();
        }
    }

    private void UpdatePipelineTable()
    {
        var pipeline = Performance.Pipeline;
        if (ImGui.BeginTable("PipelineStatistics", pipeline.Length + 1, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg))
        {
            ImGui.TableSetupColumn("Pipeline");
            var names = Performance.Gpu.Names;
            for (var i = 0; i < names.Count; i++)
            {
                ImGui.TableSetupColumn(names[i]);
            }
            ImGui.TableHeadersRow();

            PipelineRow("IA vertices", pipeline, static s => s.InputAssemblerVertices);
            PipelineRow("IA primitives", pipeline, static s => s.InputAssemblerPrimitives);
            PipelineRow("VS invocations", pipeline, static s => s.VertexShaderInvocations);
            PipelineRow("GS invocations", pipeline, static s => s.GeometryShaderInvocations);
            PipelineRow("GS primitives", pipeline, static s => s.GeometryShaderPrimitives);
            PipelineRow("HS invocations", pipeline, static s => s.HullShaderInvocations);
            PipelineRow("DS invocations", pipeline, static s => s.DomainShaderInvocations);
            PipelineRow("Rasterizer in", pipeline, static s => s.RasterizerInvocations);
            PipelineRow("Rasterized", pipeline, static s => s.RasterizerPrimitives);
            PipelineRow("PS invocations", pipeline, static s => s.PixelShaderInvocations);
            PipelineRow("CS invocations", pipeline, static s => s.ComputeShaderInvocations);

            ImGui.EndTable();
        }
    }

    private void PipelineRow(string label, ReadOnlySpan<PipelineStatistics> pipeline, Func<PipelineStatistics, ulong> selector)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(label);
        for (var i = 0; i < pipeline.Length; i++)
        {
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(FormatBuffer.Format($"{selector(pipeline[i]):N0}"));
        }
    }

    public void Dispose()
    {
        foreach (var test in Tests)
        {
            test.Dispose();
        }
    }
}
