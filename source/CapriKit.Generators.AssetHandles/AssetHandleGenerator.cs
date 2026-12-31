using CapriKit.Generators.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using static CapriKit.Generators.Shared.ConfigUtils;
namespace CapriKit.Generators.AssetHandles;

[Generator]
internal sealed class AssetHandleGenerator : IIncrementalGenerator
{
    private record AssetHandle(string Path, string Directory, string FileName, string Extension, string Comment);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var configurationProvider = CreateConfigurationProvider<GeneratorConfiguration>(context, ConfigTypeGenerator.GeneratorConfigurationFile);
        var filesProvider = context.AdditionalTextsProvider
            .Collect();

        var provider = filesProvider.Combine(configurationProvider).Combine(AssetMetadata.CreateProvider(context));
        context.RegisterSourceOutput(provider, static (context, input) =>
        {
            var ((files, result), metadata) = input;
            if (result.Configuration is not { } config || result.Error != ConfigError.None)
            {
                Reporters.ReportConfigDiagnostic(context, result, ConfigTypeGenerator.GeneratorConfigurationFile);
                return;
            }

            if (!Reporters.ReportMetadataDiagnostics(context, metadata))
            {
                return;
            }

            if (files.Length == 0)
            {
                Reporters.ReportNoOp(context, "Please double check that your asset files are added to your project: `<ItemGroup><AdditionalFiles Include=\"asset.xyz\"/></ItemGroup>`");
                return;
            }

            var extensions = new HashSet<string>(config.IncludedExtensions, StringComparer.OrdinalIgnoreCase);

            var handles = new List<AssetHandle>(files.Length);
            foreach (var file in files)
            {
                var path = file.Path;
                var extension = Path.GetExtension(path);
                if (extensions.Contains(extension))
                {
                    if (!metadata.Contains(path))
                    {
                        Reporters.ReportFileOutsideSourceDirectory(context, metadata, path);
                        continue;
                    }

                    var relativePath = SourceCodeUtils.GetRelativePath(metadata.SourceDirectory!, path);
                    var directory = Path.GetDirectoryName(relativePath);
                    var fileName = Path.GetFileNameWithoutExtension(relativePath);
                    var comment = $"Path to {relativePath}";

                    handles.Add(new AssetHandle(metadata.ToVirtualPath(path), directory, fileName, extension, comment));
                }
            }

            var groups = handles.GroupBy(h => h.Directory);
            foreach (var group in groups)
            {
                var example = group.First();
                var builder = new SourceCodeBuilder();
                var ns = SourceCodeUtils.CreateValidNamespace($"{config.TargetNamespace}.{example.Directory}");
                builder.WriteNamespace(ns);

                foreach (var item in group)
                {
                    builder.OpenClass(Modifiers.Public | Modifiers.Static, SourceCodeUtils.CreateValidTypeIdentifier(item.FileName));
                    builder.WriteSummaryComment(item.Comment);
                    builder.WriteField(Modifiers.Public | Modifiers.Static | Modifiers.ReadOnly, "global::CapriKit.IO.VirtualFilePath", SourceCodeUtils.CreateValidVariableIdentifier(item.Extension), $"new({SourceCodeUtils.ToLiteral(item.Path)})");
                    builder.CloseBlock();
                }

                var hintName = $"{SourceCodeUtils.CreateValidNamespace(ns)}.g.cs";
                var source = SourceText.From(builder.Build(), Encoding.UTF8);
                context.AddSource(hintName, source);
            }
        });
    }
}
