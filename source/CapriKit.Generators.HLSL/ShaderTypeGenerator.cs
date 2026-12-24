using CapriKit.Generators.HLSL.Builder;
using CapriKit.Generators.HLSL.Parser;
using CapriKit.Generators.HLSL.Tokenizer;
using CapriKit.Generators.Shared;
using Microsoft.CodeAnalysis;
using static CapriKit.Generators.Shared.ConfigUtils;

namespace CapriKit.Generators.HLSL;

/// <summary>
/// Generates metadata that describe the shader, its entry points and slots and generates struct for types used.
/// </summary>
[Generator]
internal sealed class ShaderTypeGenerator : IIncrementalGenerator
{

    private static (string path, ShaderMetadata? shader) BuildMetaData(AdditionalText text, CancellationToken cancellationToken)
    {
        var shaderText = text.GetText(cancellationToken);
        if (shaderText == null)
        {
            return (text.Path, null);
        }
        var tokens = HLSLTokenizer.Parse(shaderText.ToString());
        var metadata = HLSLParser.Parse(tokens);
        return (text.Path, metadata);
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var configurationProvider = CreateConfigurationProvider<GeneratorConfiguration>(context, ConfigTypeGenerator.GeneratorConfigurationFile);

        var shadersProvider = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase))
            .Select(static (text, cancellationToken) => BuildMetaData(text, cancellationToken))
            .Collect();

        var provider = shadersProvider.Combine(configurationProvider).Combine(AssetMetadata.CreateProvider(context));
        context.RegisterSourceOutput(provider, static (context, input) =>
        {
            var ((shaders, result), assetMetadata) = input;
            if (result.Configuration is not { } config || result.Error != ConfigError.None)
            {
                Reporters.ReportConfigDiagnostic(context, result, ConfigTypeGenerator.GeneratorConfigurationFile);
                return;
            }

            if (!Reporters.ReportMetadataDiagnostics(context, assetMetadata))
            {
                return;
            }

            if (shaders.Length == 0)
            {
                Reporters.ReportNoOp(context, "Please double check that your .hlsl files are added to your project: `<ItemGroup><AdditionalFiles Include=\"shader.hlsl\"/></ItemGroup>`");
                return;
            }

            var includeResolver = new IncludeResolver(shaders);

            foreach (var (path, shader) in shaders)
            {
                if (!assetMetadata.Contains(path))
                {
                    Reporters.ReportFileOutsideSourceDirectory(context, assetMetadata, path);
                    continue;
                }

                if (shader != null)
                {
                    foreach (var include in includeResolver.GetMissingIncludes(path, shader))
                    {
                        Reporters.ReportFailure(context, "STG404",
                                    "Included file not found",
                                    $"File '{include.Path}' included in {path} is not listed in this project's AdditionalFiles section and thus unavailable to the shader type generator",
                                    path);
                    }
                }

                try
                {
                    if (ShaderClassBuilder.TryGenerateShader(path, shader, includeResolver, config, assetMetadata, out var classText))
                    {
                        var relativePath = SourceCodeUtils.GetRelativePath(assetMetadata.SourceDirectory!, path);
                        var hintName = $"{SourceCodeUtils.CreateValidNamespace(relativePath)}.g.cs";
                        context.AddSource(hintName, classText);
                    }
                    else
                    {
                        Reporters.ReportFailure(context, "STG500",
                                    $"Failed to Generate Shader Type",
                                    $"Could not generate shader type for: {path}");
                    }
                }
                catch (NotSupportedException exception)
                {
                    Reporters.ReportFailure(context, "STG501",
                                "Unsupported type in shader",
                                exception.Message,
                                path);
                }
            }
        });
    }
}
