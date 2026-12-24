using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using static CapriKit.Generators.Shared.ConfigUtils;

namespace CapriKit.Generators.Shared;

/// <summary>
/// Base class for a generator that converts the configuration used for the generator, and the project's
/// <see cref="AssetMetadata"/>, to a type so that users can read back the configuration without serialization.
/// Generates nothing when the metadata is invalid, the main generator reports those errors.
/// Do not forget to mark the implementation with <code>[Generator]</code>.
/// </summary>
public abstract class ConfigTypeGenerator<T>(string ConfigurationFile) : IIncrementalGenerator
    where T : class
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var configurationProvider = CreateConfigurationProvider<T>(context, ConfigurationFile);
        var provider = configurationProvider.Combine(AssetMetadata.CreateProvider(context));
        context.RegisterSourceOutput(provider, (context, input) =>
        {
            var (result, metadata) = input;
            if (result.Configuration is { } config)
            {
                if (metadata.IsValid)
                {
                    var type = GenerateConfigType(config, metadata);
                    context.AddSource($"{ConfigurationFile}.cs", type);
                }
            }
            else
            {
                Reporters.ReportConfigDiagnostic(context, result, ConfigurationFile);
            }
        });
    }

    protected abstract SourceText GenerateConfigType(T config, AssetMetadata metadata);
}
