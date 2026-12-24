using CapriKit.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CapriKit.AssetPipeline;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAssetPipeline(this IServiceCollection services, Func<IServiceProvider, IReadOnlyVirtualFileSystem> inputFileSystemFactory, Func<IServiceProvider, IVirtualFileSystem> outputFileSystemFactory, bool forceRebuild = false)
    {
        services.TryAddSingleton<AssetManager>(sp =>
        {
            var logFactory = sp.GetRequiredService<ILoggerFactory>();
            var transcoders = sp.GetServices<IAssetTranscoder>();
            return new AssetManager(logFactory, inputFileSystemFactory(sp), outputFileSystemFactory(sp), transcoders, forceRebuild);
        });
        return services;
    }
}
