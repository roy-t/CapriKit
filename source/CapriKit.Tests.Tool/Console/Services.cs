using CapriKit.Tests.Tool.Performance;
using CapriKit.Tests.Tool.Tests;
using CapriKit.Win32;
using Microsoft.Extensions.DependencyInjection;
using CapriKit.AssetPipeline;
using CapriKit.AssetPipeline.DirectX11;
using CapriKit.DirectX11;
using CapriKit.DirectX11.Debug;
using CapriKit.IO;
using CapriKit.Tests.Tool.Tests.Framework;
using Microsoft.Extensions.Logging;
using AssetLibraryAssets = CapriKit.AssetHandles.AssetHandlesConfiguration;
using PbrAssets = CapriKit.DirectX11.Pbr.AssetHandles.AssetHandlesConfiguration;

namespace CapriKit.Tests.Tool.Console;

internal static class Services
{
    public static ServiceProvider Build(ToolSettings settings, int windowWidth, int windowHeight)
    {
        Win32Application.Initialize("CapriKit.Tests.Tool", new WindowCreationOptions(0, 0, windowWidth, windowHeight, WindowOrigin.CenterOffset, WindowMeasure.ClientArea));

        var services = new ServiceCollection();
        if (settings.RenderDoc)
        {
            LoadRenderDoc(services);
        }

        services.AddLogging(b => b.AddDebug());
        services.AddLogging(b => b.AddConsole());
        services.AddSingleton(Win32Application.Window);
        services.AddSingleton(Win32Application.Keyboard);
        services.AddSingleton(Win32Application.Mouse);
        services.AddDirectX11();
        services.AddAssetPipeline(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<PhysicalFileSource>>();
            return new VirtualFileSystem.Builder()
                .Mount(AssetLibraryAssets.MountPoint, new PhysicalFileSource(FindAssetSource(AssetLibraryAssets.SourceDirectory, AssetLibraryAssets.MountPoint), logger))
                .Mount(PbrAssets.MountPoint, new PhysicalFileSource(FindAssetSource(PbrAssets.SourceDirectory, PbrAssets.MountPoint), logger))
                .Build();
        },
        sp =>
        {
            var logger = sp.GetRequiredService<ILogger<PhysicalFileSource>>();
            return new VirtualFileSystem.Builder()
                .Mount(VirtualDirectoryPath.Root, new PhysicalFileSource(settings.ContentOutput, logger))
                .Build();
        }, settings.RebuildAssets);
        services.AddDirectX11ShaderTranscoders();
        services.AddDirectX11TextureTranscoders();
        services.AddDirectX11ModelTranscoders();

        services.AddSingleton<DisplaySettings>();
        services.AddSingleton<FrameRenderer>();
        services.AddSingleton<GameLoop>();
        services.AddSingleton<LoadingScene>();
        services.AddSingleton<MainScene>();
        services.AddSingleton<TurnTableCamera>();
        services.AddSingleton<PerformanceDataCollector>();
        services.AddSingleton<Robot>();
        services.AddBundle(nameof(Robot), Robot.CreateBundleFactory());

        services.AddTest<RenderInstancedModelTest, GenericModelTestBundle>(RenderInstancedModelTest.CreateBundleFactory());
        services.AddTest<RenderModelTest, GenericModelTestBundle>(RenderModelTest.CreateBundleFactory());
        services.AddTest<ShaderTest, ShaderTestBundle>(ShaderTest.CreateBundleFactory());
        services.AddTest<TextureTest, TextureTestBundle>(TextureTest.CreateBundleFactory());
        services.AddTest<ToneMappingTest, ToneMappingTestBundle>(ToneMappingTest.CreateBundleFactory());
        services.AddTest<WindowStatesTest>();

        var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });



        return provider;
    }

    private static DirectoryPath FindAssetSource(string sourceDirectory, string mountPoint)
    {
        if (Directory.Exists(sourceDirectory))
        {
            return sourceDirectory;
        }

        return Path.Combine(AppContext.BaseDirectory, "Assets", mountPoint.TrimStart('/'));
    }

    private static void LoadRenderDoc(ServiceCollection services)
    {
        var renderDoc = RenderDoc.TryLoad();
        if (renderDoc != null)
        {
            renderDoc.DisableOverlay();
            services.AddSingleton(renderDoc);
        }
    }
}
