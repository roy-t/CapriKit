using CapriKit.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CapriKit.AssetPipeline;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAssetPipeline(this IServiceCollection services, IReadOnlyVirtualFileSystem inputFileSystem, IVirtualFileSystem outputFileSystem, bool forceRebuild = false)
    {
        services.TryAddSingleton<AssetManager>(sp =>
        {
            var logFactory = sp.GetRequiredService<ILoggerFactory>();
            var transcoders = sp.GetServices<IAssetTranscoder>();
            return new AssetManager(logFactory, inputFileSystem, outputFileSystem, transcoders, forceRebuild);
        });
        return services;
    }
}
