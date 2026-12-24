using CapriKit.Generators.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Text;
using static CapriKit.Generators.Shared.SourceCodeUtils;

namespace CapriKit.Generators.AssetHandles;

/// <inheritdoc cref="ConfigTypeGenerator{T}"/>
[Generator]
internal sealed class ConfigTypeGenerator()
    : ConfigTypeGenerator<GeneratorConfiguration>(GeneratorConfigurationFile)
{
    public const string GeneratorConfigurationFile = "CapriKit.Generators.AssetHandles.json";

    protected override SourceText GenerateConfigType(GeneratorConfiguration config, AssetMetadata metadata)
    {
        var builder = new SourceCodeBuilder();
        builder.WriteNamespace(CreateValidNamespace(config.TargetNamespace));
        builder.OpenClass(Modifiers.Public | Modifiers.Static, "AssetHandlesConfiguration");
        builder.WriteField(Modifiers.Public | Modifiers.Const, "string", "TargetNamespace", ToLiteral(config.TargetNamespace));
        builder.WriteField(Modifiers.Public | Modifiers.Const, "string", "SourceDirectory", ToLiteral(metadata.SourceDirectory!));
        if (metadata.MountPoint is { } mountPoint)
        {
            builder.WriteField(Modifiers.Public | Modifiers.Const, "string", "MountPoint", ToLiteral(mountPoint));
        }
        builder.WriteField(Modifiers.Public | Modifiers.Static | Modifiers.ReadOnly, "IReadOnlyList<string>", "IncludedExtensions", ToLiteralCollection(config.IncludedExtensions));
        builder.CloseBlock();
        return SourceText.From(builder.Build(), Encoding.UTF8);
    }
}
